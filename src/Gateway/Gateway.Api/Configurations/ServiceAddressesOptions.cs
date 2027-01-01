namespace Gateway.Api.Configurations;

public class ServiceAddressesOptions
{
    public const string SectionName = "ServiceAddresses";
    public string Auth { get; set; } = string.Empty;
    public string Post { get; set; } = string.Empty;
    public string Media { get; set; } = string.Empty;
    public string Notification { get; set; } = string.Empty;
    public string Jobs { get; set; } = "http://localhost:5005";
    public string Reporting { get; set; } = "http://localhost:5007";
    public string Assistant { get; set; } = "http://localhost:5008";
}
