using Microsoft.EntityFrameworkCore;
using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Data.Models;
using System.Text.Json.Serialization;

namespace ProductPrototype.DbAccess.Extraction;

[JsonConverter(typeof(JsonStringEnumConverter))]   // shows "Created" in the JSON instead of 0
public enum ImportStatus { Created, AlreadyExists, Failed }
public sealed record ImportResult(string File, string? Name, string? Sku, ImportStatus Status, string? Error = null);

/// <summary>Reads every .htm/.html file in a folder and creates one parent product per file.</summary>
public sealed class ProductImporter(HtmlPageParser parser, ProductDbContext db, ExtractionConfig config)
{
    public async Task<List<ImportResult>> ImportFolderAsync(string folder, CancellationToken ct = default)
    {
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException($"Folder not found: {folder}");

        // The ProductPages list decides what is imported; if it is empty, every .htm/.html file in the folder is used.
        var pages = config.ProductPages.Count > 0
            ? config.ProductPages
            : Directory.EnumerateFiles(folder, "*.htm*").Select(f => Path.GetFileNameWithoutExtension(f)!).Order().ToList();

        var results = new List<ImportResult>();
        foreach (var page in pages)
        {
            try
            {
                results.Add(await ImportFileAsync(FindFile(folder, page), ct));
            }
            catch (Exception ex)   // one bad page must not stop the run
            {
                db.ChangeTracker.Clear();
                results.Add(new ImportResult(page, null, null, ImportStatus.Failed, ex.Message));
            }
        }
        return results;
    }

    private static string FindFile(string folder, string page) =>
        new[] { ".htm", ".html" }.Select(ext => Path.Combine(folder, page + ext)).FirstOrDefault(File.Exists)
        ?? throw new FileNotFoundException($"No {page}.htm or {page}.html in {folder}");

    private async Task<ImportResult> ImportFileAsync(string file, CancellationToken ct)
    {
        var page = parser.Parse(await File.ReadAllTextAsync(file, ct), Path.GetFileName(file));

        if (await db.Products.AnyAsync(p => p.Sku == page.Sku, ct))
            return new ImportResult(page.Source, page.Name, page.Sku, ImportStatus.AlreadyExists);

        var now = DateTime.UtcNow;
        db.Products.Add(new Product
        {
            Name = page.Name,
            Sku = page.Sku,
            ProductTypeId = config.GetNumber("ParentProductTypeId"),
            ProductTemplateId = config.GetNumber("ProductTemplateId"),
            ParentGroupedProductId = 0,
            VisibleIndividually = true,
            Published = true,
            Deleted = false,
            ShowOnHomepage = true,
            OrderMinimumQuantity = config.GetNumber("OrderMinimumQuantity"),
            OrderMaximumQuantity = config.GetNumber("OrderMaximumQuantity"),
            AvailableStartDateTimeUtc = now,
            CreatedOnUtc = now,
            UpdatedOnUtc = now
        });
        await db.SaveChangesAsync(ct);

        return new ImportResult(page.Source, page.Name, page.Sku, ImportStatus.Created);
    }



    public async Task<ImportResult> ImportAsync(string folder, string page, CancellationToken ct = default)
    {
        var name = Path.GetFileName(page);   // drops any folder part, so the query string can't leave the folder
        try
        {
            var candidates = name.EndsWith(".htm", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
                ? new[] { name }
                : new[] { name + ".htm", name + ".html" };

            var file = candidates.Select(c => Path.Combine(folder, c)).FirstOrDefault(File.Exists)
                ?? throw new FileNotFoundException($"{name} not found in {folder}");

            return await ImportFileAsync(file, ct);
        }
        catch (Exception ex)
        {
            db.ChangeTracker.Clear();
            return new ImportResult(name, null, null, ImportStatus.Failed, ex.Message);
        }
    }

}

