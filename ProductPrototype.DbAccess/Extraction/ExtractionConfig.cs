using System.Text.Json;

namespace ProductPrototype.DbAccess.Extraction;

/// <summary>Plain name -> value settings loaded once from Config/extraction.json.</summary>
public sealed class ExtractionConfig
{
    public Dictionary<string, string> XPath { get; set; } = new();
    public Dictionary<string, int> Number { get; set; } = new();
    public Dictionary<string, string> String { get; set; } = new();
    public Dictionary<string, bool> Boolean { get; set; } = new();
    public List<string> ProductPages { get; set; } = [];
    public static ExtractionConfig Load(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException($"Extraction config not found: {path}", path);

        var cfg = JsonSerializer.Deserialize<ExtractionConfig>(File.ReadAllText(path), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? throw new InvalidDataException($"Extraction config is empty: {path}");

        cfg.XPath = new(cfg.XPath, StringComparer.OrdinalIgnoreCase);
        cfg.Number = new(cfg.Number, StringComparer.OrdinalIgnoreCase);
        cfg.String = new(cfg.String, StringComparer.OrdinalIgnoreCase);
        cfg.Boolean = new(cfg.Boolean, StringComparer.OrdinalIgnoreCase);
        return cfg;
    }

    public string GetXPath(string name) => XPath.TryGetValue(name, out var v)
        ? v : throw new KeyNotFoundException($"XPath '{name}' is not defined in extraction.json.");

    public int GetNumber(string name) => Number.TryGetValue(name, out var v)
        ? v : throw new KeyNotFoundException($"Number '{name}' is not defined in extraction.json.");
    public string GetString(string name) => String.TryGetValue(name, out var v)
    ? v : throw new KeyNotFoundException($"String '{name}' is not defined in extraction.json.");

    public bool GetBool(string name) => Boolean.TryGetValue(name, out var v)
    ? v : throw new KeyNotFoundException($"Boolean '{name}' is not defined in extraction.json.");
}
