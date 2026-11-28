\xef\xbb\xbfusing ProductPrototype.DbAccess.Extraction;

namespace ProductPrototype.DbAccess.Interfaces;

/// <summary>One entity (or one group of rows) written for a page. Steps run in registration order, inside one transaction.</summary>
public interface IImportStep
{
    Task RunAsync(ImportContext ctx, CancellationToken ct);
}
