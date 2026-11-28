using ProductPrototype.DbAccess.Extraction;
using System.Net;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services.AddProductExtraction(
    connectionString: config.GetConnectionString("Belson4.91")
        ?? throw new InvalidOperationException("Connection string 'Belson4.91' is missing in appsettings.json."),
    configPath: config["Extraction:ConfigPath"]
        ?? Path.Combine(AppContext.BaseDirectory, "Config", "extraction.json"));

var app = builder.Build();

// Relative paths (e.g. "..\TestData") are resolved against the project folder, not the launch folder.
var htmlFolder = Path.GetFullPath(config["Extraction:HtmlFolder"] ?? "TestData", app.Environment.ContentRootPath);

// /?url=<file name>   with or without .htm/.html
app.MapGet("/", async (string? url, bool? update, ProductImporter importer, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(url))
        return Results.BadRequest("Add ?url=<file name>, e.g. /?url=Classic-Style-Park-Bench-with-Perforated-Pattern-Steel");

    var result = await importer.ImportAsync(htmlFolder, url, update ?? false, ct);
    return result.Status == ImportStatus.Failed ? Results.BadRequest(result) : Results.Ok(result);
});

app.Run();

// Development page: pick a folder, import it, see one row per file.
static IResult Page(string folder, List<ImportResult>? results = null, string? error = null)
{
    static string E(string? s) => WebUtility.HtmlEncode(s ?? "");

    var html = new StringBuilder();
    html.Append("<!doctype html><meta charset=\"utf-8\"><title>ProductPrototype</title>")
        .Append("<style>body{font-family:sans-serif;margin:2rem}td,th{padding:.25rem .75rem;text-align:left}")
        .Append(".Created{color:#080}.AlreadyExists{color:#a60}.Failed{color:#b00}</style>")
        .Append("<h1>ProductPrototype</h1><form method=\"post\" action=\"/import\">")
        .Append($"<input name=\"folder\" value=\"{E(folder)}\" size=\"70\"> <button>Import</button></form>");

    if (error != null) html.Append($"<p class=\"Failed\">{E(error)}</p>");

    if (results != null)
    {
        html.Append($"<p>{results.Count} file(s)</p><table><tr><th>File</th><th>Name</th><th>SKU</th><th>Status</th></tr>");
        foreach (var r in results)
            html.Append($"<tr><td>{E(r.File)}</td><td>{E(r.Name)}</td><td>{E(r.Sku)}</td>")
                .Append($"<td class=\"{r.Status}\">{r.Status}{(r.Error != null ? ": " + E(r.Error) : "")}</td></tr>");
        html.Append("</table>");
    }

    return Results.Content(html.ToString(), "text/html; charset=utf-8");
}
