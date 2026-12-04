namespace ProductPrototype.DbAccess.Extraction;

/// <summary>A product attribute of a variant row, e.g. "Seat Color" with its options. A text cell ("Black Frame") has one option.</summary>
public sealed record AttributeInfo(string Name, IReadOnlyList<string> Options);
