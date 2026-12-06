using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Extraction.Steps;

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
        services.AddScoped<SpecificationStep>();
        services.AddScoped<ProductStep>();
        services.AddScoped<AttributeStep>();
        services.AddScoped<PictureStep>();
        services.AddSingleton<PageStructureCheck>();
        services.AddSingleton(sp => new PageLoader(sp.GetRequiredService<ExtractionConfig>(),
            new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false })   // a redirect could leave the allowed host
            {
                Timeout = TimeSpan.FromSeconds(30),
                MaxResponseContentBufferSize = 5_000_000,
                DefaultRequestHeaders = { { "User-Agent", "ProductPrototype/1.0" } }
            }));

        // services.AddScoped<VariantStep>();   // next
        return services;
    }
}
