namespace ProductPrototype.DbAccess.Extraction;

/// <summary>What the parser found on one page. Plain values only, no database types.</summary>
public sealed record ParentInfo(string Source, string Name, string Sku, string? ShortDescription, string FullDescription);
public sealed record VariantInfo(string Source, string Name, string Sku, decimal weight, decimal Price, decimal OldPrice, bool IsAssociated);

public sealed record SpecificationAttributeInfo(string Source, string Name, string Value, int DisplayOrder);
public sealed record SpecificationAttributeOptionsInfo(string Source, string Name, string Value, int DisplayOrder);
