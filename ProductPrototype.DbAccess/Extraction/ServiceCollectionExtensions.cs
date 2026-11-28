using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Extraction.Steps;
using ProductPrototype.DbAccess.Interfaces;

namespace ProductPrototype.DbAccess.Extraction;

public static class ServiceCollectionExtensions
{
    /// <summary>One call from the host registers everything the extraction needs.</summary>
    public static IServiceCollection AddProductExtraction(this IServiceCollection services, string connectionString, string configPath)
    {
        services.AddSingleton(ExtractionConfig.Load(configPath));
        services.AddSingleton<HtmlPageParser>();
        services.AddDbContext<ProductDbContext>(o => o.UseSqlServer(connectionString));
        services.AddScoped<ProductImporter>();
        services.AddScoped<IImportStep, ParentStep>();
        // services.AddScoped<IImportStep, VariantStep>();   // next step; registration order is run order
        return services;
    }
}
