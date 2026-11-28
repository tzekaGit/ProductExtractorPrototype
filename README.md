# ProductPrototype

Two projects:

- **ProductPrototype.Web** is the startup project: a small page where you choose a folder of saved HTML pages and run the import.
- **ProductPrototype.DbAccess** is the running code: config, parser, importer and the database access.

## What it does today

For every `.htm` / `.html` file in the folder it creates one **parent product** in the nopCommerce `Product` table:

- **Name** = the product title (`//div[@class='productHeaderTitle']/h1`), HTML entities decoded, whitespace collapsed.
- **SKU** = the name with spaces replaced by `_`.
- A SKU that already exists is skipped (`AlreadyExists`), so re-running is safe.
- A bad file is reported with its message and does not stop the run.

Nothing else is extracted yet: no variants, associated products, attributes, specifications or images.

## Set up (3 values)

1. `ProductPrototype.Web/appsettings.json`: connection string `Belson4.91`, and `Extraction:HtmlFolder` (the folder with the pages).
2. `ProductPrototype.DbAccess/Config/extraction.json`: `ProductTemplateId` must be the id of your grouped-product template (2 is the nopCommerce default).
3. Save pages with **Save as > Webpage, HTML only** from the real site. A "view-source" save is detected and rejected with a clear message.

Run `ProductPrototype.Web`, open the page, press **Import**.

## Where things go

| To change... | Edit |
|---|---|
| An XPath, or a number such as the product type | `Config/extraction.json` (copied to the output on build) |
| What a page is turned into | `Extraction/HtmlPageParser.cs` (pure, no database) |
| What is written to the database | `Extraction/ProductImporter.cs` |
| Tables available to write | `Data/ProductDbContext.cs`, `Data/Models/` |

`Data/Models/Product.cs` is your scaffolded entity with the navigation properties removed (columns only). To use another config file without rebuilding, set `Extraction:ConfigPath` in `appsettings.Development.json`.

## Not verified

This was written without a .NET SDK or NuGet access, so it has not been compiled or run. `VisibleIndividually = true` is set on the parent because a grouped parent must be visible in nopCommerce.
