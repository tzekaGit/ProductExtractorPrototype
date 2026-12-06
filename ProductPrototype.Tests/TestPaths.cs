using ProductPrototype.DbAccess.Extraction;

namespace ProductPrototype.Tests;

/// <summary>Where the test inputs are: both folders are copied next to the test assembly by the build.</summary>
internal static class TestPaths
{
    /// <summary>The real extraction.json of the app, so the tests fail when a config key is renamed or removed.</summary>
    public static ExtractionConfig LoadConfig() =>
        ExtractionConfig.Load(Path.Combine(AppContext.BaseDirectory, "Config", "extraction.json"));

    /// <summary>The text of a saved page from the TestData folder, e.g. "Classic-Style-Park-Bench-with-Perforated-Pattern-Steel.htm".</summary>
    public static string ReadPage(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", fileName));
}
