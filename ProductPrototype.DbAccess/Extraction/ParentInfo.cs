namespace ProductPrototype.DbAccess.Extraction;

/// <summary>What the parser found on one page. Plain values only, no database types. ImagePath is the src of the main product image, if the page has one.</summary>
public sealed record ParentInfo(string Source, string Name, string Sku, string? ShortDescription, string FullDescription, string? ImagePath = null);
/// <summary>
/// A variant (or an associated product) of the page. Index and ParentIndex are temporary keys:
/// the position on the page. After the save they are replaced by the real database Ids.
/// </summary>
public sealed record VariantInfo(
    string Source,
    int Index,             // position among all variant rows of the page
    string? Group,         // text of its group header, e.g. "Flat Park Bench | 6' Length" (the ProductGrouping1 option); null for associated products
    int? ParentIndex,      // for an associated product: Index of the variant it follows
    string Name,
    string Sku,
    decimal Weight,
    decimal Price,
    decimal OldPrice,
    bool IsAssociated,
    string? Specification = null,
    IReadOnlyList<AttributeInfo>? Attributes = null);  // second column of the row (e.g. "Wall Mount"); the option of the TableColumn1 attribute
