namespace ProductPrototype.Tests.Integration;

/// <summary>
/// A test that needs a real SQL Server database. It is skipped (not failed) unless the environment variable
/// PRODUCT_TEST_CONNECTION holds the connection string of a TEST copy of the store database.
/// </summary>
public sealed class IntegrationFactAttribute : FactAttribute
{
    public const string ConnectionVariable = "PRODUCT_TEST_CONNECTION";

    public IntegrationFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
            Skip = $"Set {ConnectionVariable} to the connection string of a test database (its name must contain 'Test').";
    }
}
