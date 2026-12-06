using Microsoft.EntityFrameworkCore;
using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Data.Models;
using System.Text.RegularExpressions;

namespace ProductPrototype.DbAccess.Extraction.Steps;

/// <summary>
/// The picture records of a page: Picture (found by SeoFilename, the missing ones created) -> Product_Picture_Mapping.
/// Only the database is touched; the image files are copied and renamed by another part of the app.
/// </summary>
public sealed class PictureStep(ProductDbContext db)
{
    private static readonly Dictionary<string, string> MimeByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".gif"] = "image/gif",
        [".webp"] = "image/webp", [".svg"] = "image/svg+xml", [".bmp"] = "image/bmp", [".tif"] = "image/tiff", [".tiff"] = "image/tiff",
    };

    /// <summary>"Park Bench | 6' Length" -> "park-bench-6-length": lower case, letters and digits only, one dash between words.</summary>
    public static string Slug(string text) =>
        Regex.Replace(text.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');

    /// <summary>SEO filename of a product picture: the page's product name, plus the variant SKU for a variant.</summary>
    public static string SeoFilename(string productName, string? variantSku = null) =>
        variantSku == null ? Slug(productName) : $"{Slug(productName)}-{Slug(variantSku)}";

    /// <summary>
    /// One picture per target (product + SEO filename) and one Product_Picture_Mapping between them.
    /// The source image path from the page goes to VirtualPath. Returns false (and a warning) when the extension is not an image.
    /// </summary>
    public async Task<(bool Changed, string? Warning)> RunAsync(
        IReadOnlyList<(Product Product, string SeoFilename)> targets, string imagePath, CancellationToken ct)
    {
        if (targets.Count == 0) return (false, null);

        var extension = Path.GetExtension(imagePath.Split('?')[0]);
        if (!MimeByExtension.TryGetValue(extension, out var mimeType))
            return (false, $"Picture skipped: '{imagePath}' is not a known image type.");

        // 1. Pictures: found by SEO filename (one query), the missing ones created.
        var names = targets.Select(t => t.SeoFilename).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var pictures = new Dictionary<string, Picture>(StringComparer.OrdinalIgnoreCase);
        foreach (var picture in await db.Pictures.Where(p => p.SeoFilename != null && names.Contains(p.SeoFilename)).OrderBy(p => p.Id).ToListAsync(ct))
            pictures.TryAdd(picture.SeoFilename!, picture);   // the first one wins if the database holds duplicates

        var changed = false;
        foreach (var name in names.Where(n => !pictures.ContainsKey(n)))
        {
            var picture = new Picture { MimeType = mimeType, SeoFilename = name, IsNew = false, VirtualPath = imagePath };
            db.Pictures.Add(picture);
            pictures[name] = picture;
            changed = true;
        }
        if (changed) await db.SaveChangesAsync(ct);   // new pictures get their Ids here

        // 2. Mappings: a product gets a picture once.
        var productIds = targets.Select(t => t.Product.Id).Distinct().ToList();
        var existing = (await db.ProductPictures.Where(m => productIds.Contains(m.ProductId)).Select(m => new { m.ProductId, m.PictureId }).ToListAsync(ct))
            .Select(m => (m.ProductId, m.PictureId)).ToHashSet();

        var mappingsChanged = false;
        foreach (var (product, name) in targets)
        {
            var pictureId = pictures[name].Id;
            if (!existing.Add((product.Id, pictureId))) continue;
            db.ProductPictures.Add(new ProductPicture { ProductId = product.Id, PictureId = pictureId, DisplayOrder = 0 });
            mappingsChanged = true;
        }
        if (mappingsChanged) await db.SaveChangesAsync(ct);

        return (changed | mappingsChanged, null);
    }
}
