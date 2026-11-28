using Microsoft.EntityFrameworkCore.Infrastructure;
using ProductPrototype.DbAccess.Extraction;

namespace ProductPrototype.DbAccess.Data.Models
{
    public sealed class ImportContext(ProductInfo info, bool update)
    {
        public ProductInfo Info { get; } = info;
        public bool Update { get; } = update;
        public Product Parent { get; set; } = null!;          // set by ParentStep; later steps read parent.Id
        public ImportStatus? Result { get; set; }             // a step sets this to stop the run
    }
}
