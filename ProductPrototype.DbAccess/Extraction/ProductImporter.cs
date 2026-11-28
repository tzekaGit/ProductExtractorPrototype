using Microsoft.EntityFrameworkCore;
using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Interfaces;
using System.Text.Json.Serialization;

namespace ProductPrototype.DbAccess.Extraction;

[JsonConverter(typeof(JsonStringEnumConverter))]   // shows "Created" in the JSON instead of 0
public enum ImportStatus { Created, Updated, Unchanged, AlreadyExists, Failed }

public sealed record ImportResult(string File, string? Name, string? Sku, ImportStatus Status, string? Error = null);

/// <summary>Imports one saved HTML page: parse it, then run the import steps in one transaction.</summary>
public sealed class ProductImporter(HtmlPageParser parser, ProductDbContext db, IEnumerable<IImportStep> steps)
{
    public async Task<ImportResult> ImportAsync(string folder, string page, bool update = false, CancellationToken ct = default)
    {
        var name = Path.GetFileName(page);   // drops any folder part, so the query string can't leave the folder
        try
        {
            var candidates = name.EndsWith(".htm", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
                ? new[] { name }
                : new[] { name + ".htm", name + ".html" };

            var file = candidates.Select(c => Path.Combine(folder, c)).FirstOrDefault(File.Exists)
                ?? throw new FileNotFoundException($"{name} not found in {folder}");

            return await ImportFileAsync(file, update, ct);
        }
        catch (Exception ex)
        {
            db.ChangeTracker.Clear();
            return new ImportResult(name, null, null, ImportStatus.Failed, ex.Message);
        }
    }

    private async Task<ImportResult> ImportFileAsync(string file, bool update, CancellationToken ct)
    {
        // Phase 1: read and parse the whole page in memory. A parse error ends here, before the database is touched.
        var info = parser.Parse(await File.ReadAllTextAsync(file, ct), Path.GetFileName(file));
        var ctx = new ImportContext(info, update);

        // Phase 2: run the steps in one transaction. Leaving without CommitAsync rolls everything back.
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        foreach (var step in steps)   // registration order is run order
        {
            await step.RunAsync(ctx, ct);
            if (ctx.Result is { } stop) return Result(info, stop);
        }

        await tx.CommitAsync(ct);
        return Result(info, ctx.IsNew ? ImportStatus.Created : ctx.Changed ? ImportStatus.Updated : ImportStatus.Unchanged);
    }

    private static ImportResult Result(ProductInfo info, ImportStatus status) => new(info.Source, info.Name, info.Sku, status);
}
