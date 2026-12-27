using System.Text.Json;

namespace Tests;

public class media_jwt_configuration_test
{
    [Fact]
    public void media_accepts_tokens_issued_by_auth_service()
    {
        var repositoryRoot = FindRepositoryRoot();
        var authIssuer = ReadJwtIssuer(Path.Combine(
            repositoryRoot,
            "src", "Services", "Auth", "Auth.Grpc", "appsettings.json"));
        var mediaIssuer = ReadJwtIssuer(Path.Combine(
            repositoryRoot,
            "src", "Services", "Media", "Media.Grpc", "appsettings.json"));

        Assert.Equal(authIssuer, mediaIssuer);
    }

    private static string ReadJwtIssuer(string appSettingsPath)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(appSettingsPath));
        return document.RootElement
            .GetProperty("Jwt")
            .GetProperty("Issuer")
            .GetString()!;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "App.slnx")))
            directory = directory.Parent;

        return directory?.FullName
            ?? throw new DirectoryNotFoundException("Could not locate the repository root.");
    }
}
