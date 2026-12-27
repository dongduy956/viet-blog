namespace Contracts.Configurations;

public class GrpcOptions
{
    public const string SectionName = "Grpc";
    public string Auth { get; set; } = string.Empty;
    public string Media { get; set; } = string.Empty;
}
