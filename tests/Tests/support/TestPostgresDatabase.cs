using Npgsql;

namespace Tests;

internal static class TestPostgresDatabase
{
    private const string AdminConnectionString =
        "Host=postgres.internal;Port=5432;Database=postgres;Username=postgres;Password=postgres;Pooling=false";

    private static readonly string[] AllowedPrefixes =
        ["auth", "post", "media", "notification", "jobs", "reporting"];

    public static void Drop(string databaseName)
    {
        ValidateName(databaseName);

        using var connection = new NpgsqlConnection(AdminConnectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = $"DROP DATABASE IF EXISTS \"{databaseName}\" WITH (FORCE);";
        command.ExecuteNonQuery();
    }

    private static void ValidateName(string databaseName)
    {
        var markerIndex = databaseName.LastIndexOf("_test_", StringComparison.Ordinal);
        var prefix = markerIndex < 0 ? string.Empty : databaseName[..markerIndex];
        var suffix = markerIndex < 0 ? string.Empty : databaseName[(markerIndex + 6)..];

        if (!AllowedPrefixes.Contains(prefix, StringComparer.Ordinal) ||
            !Guid.TryParseExact(suffix, "N", out _))
        {
            throw new ArgumentException(
                $"Refusing to drop non-test database '{databaseName}'.",
                nameof(databaseName));
        }
    }
}
