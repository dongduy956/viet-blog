using System.Text.Json;
using System.Text.Json.Serialization;
using Jobs.Domain.Entities;
using Fluid;

namespace Jobs.Application.Broadcasts;

public sealed record CreateBroadcastJob(
    BroadcastChannel Channel,
    string SubjectTemplate,
    string ContentTemplate,
    IReadOnlyList<BroadcastJobRecipient> Recipients,
    DateTime CreatedAtUtc);

public sealed record BroadcastJobRecipient(
    long SubscriberId,
    string Address,
    string? DisplayName);

public sealed record BroadcastJobResult(
    int Total,
    int Succeeded,
    int Failed,
    IReadOnlyList<BroadcastFailure> Failures);

public sealed record BroadcastFailure(string Address, string Error);

public sealed record RenderedBroadcast(string Subject, string Content);

public static class BroadcastJobSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Serialize(CreateBroadcastJob request) =>
        JsonSerializer.Serialize(request, JsonOptions);

    public static CreateBroadcastJob Parse(JobEntity job) =>
        job.JobType == JobType.Broadcast
            ? JsonSerializer.Deserialize<CreateBroadcastJob>(job.RequestJson, JsonOptions)
                ?? throw new InvalidOperationException("Missing broadcast job request.")
            : throw new InvalidOperationException("Job is not a broadcast job.");

    public static string SerializeResult(BroadcastJobResult result) =>
        JsonSerializer.Serialize(result, JsonSerializerOptions.Web);

    public static BroadcastJobResult? ParseResult(string? resultJson) =>
        string.IsNullOrWhiteSpace(resultJson)
            ? null
            : JsonSerializer.Deserialize<BroadcastJobResult>(
                resultJson,
                JsonSerializerOptions.Web);
}

public sealed class BroadcastTemplateEngine
{
    private readonly FluidParser parser = new();
    private readonly TemplateOptions templateOptions = new()
    {
        MemberAccessStrategy = new UnsafeMemberAccessStrategy()
    };

    public bool TryCompile(
        string subjectTemplate,
        string contentTemplate,
        out CompiledBroadcastTemplate compiled,
        out string error)
    {
        if (!parser.TryParse(subjectTemplate, out var subject, out var subjectError))
        {
            compiled = null!;
            error = $"Invalid Liquid subject: {subjectError}";
            return false;
        }

        if (!parser.TryParse(contentTemplate, out var content, out var contentError))
        {
            compiled = null!;
            error = $"Invalid Liquid content: {contentError}";
            return false;
        }

        compiled = new CompiledBroadcastTemplate(subject, content, templateOptions);
        error = string.Empty;
        return true;
    }
}

public sealed class CompiledBroadcastTemplate(
    IFluidTemplate subjectTemplate,
    IFluidTemplate contentTemplate,
    TemplateOptions templateOptions)
{
    public async ValueTask<RenderedBroadcast> RenderAsync(
        CreateBroadcastJob broadcast,
        BroadcastJobRecipient recipient)
    {
        var subjectModel = CreateModel(broadcast, recipient, broadcast.SubjectTemplate);
        var subject = await subjectTemplate.RenderAsync(
            new TemplateContext(subjectModel, templateOptions, allowModelMembers: true));
        var contentModel = CreateModel(broadcast, recipient, subject);
        var content = await contentTemplate.RenderAsync(
            new TemplateContext(contentModel, templateOptions, allowModelMembers: true));
        return new RenderedBroadcast(subject.Trim(), content);
    }

    private static object CreateModel(
        CreateBroadcastJob broadcast,
        BroadcastJobRecipient recipient,
        string subject) => new
    {
        recipient = new
        {
            id = recipient.SubscriberId,
            email = recipient.Address,
            address = recipient.Address,
            displayName = recipient.DisplayName ?? string.Empty
        },
        broadcast = new
        {
            channel = broadcast.Channel.ToString().ToLowerInvariant(),
            subject,
            createdAtUtc = broadcast.CreatedAtUtc.ToString("O")
        }
    };
}
