namespace ProductPrototype.DbAccess.Extraction;

/// <summary>What the parser found on one page. Plain values only, no database types.</summary>
public sealed record ProductInfo(string Source, string Name, string Sku, string? ShortDescription, string FullDescription);
