using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Extraction;

/// <summary>Carries one page through the import steps. Each step reads what the earlier steps set.</summary>
public sealed class ImportContext(ProductInfo info, bool update)
{
    public ProductInfo Info { get; } = info;
    public bool Update { get; } = update;
    public Product Parent { get; set; } = null!;   // set by ParentStep; later steps read Parent.Id
    public bool IsNew { get; set; }                // the parent was created by this run
    public bool Changed { get; set; }              // some step wrote something
    public ImportStatus? Result { get; set; }      // a step sets this to end the run early
}
