namespace ProductPrototype.DbAccess.Extraction;

/// <summary>What the parser found on one page. Plain values only, no database types.</summary>
public sealed record ParsedPage(string Source, string Name, string Sku);
