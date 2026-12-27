namespace Contracts.Configurations;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public string PublicKey { get; set; } = string.Empty;
    public string PrivateKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "app-auth";
    public string Audience { get; set; } = "app-services";
}
