using System.Xml.Serialization;

namespace ProductPrototype.DbAccess.Interfaces
{
    public interface IImportStep
    {
        Task RunAsync(ImportContext ctx, CancellationToken ct);
    }

}
