using Fluid;

namespace Notification.Infrastructure.Messaging;

public interface ILiquidMailTemplateRenderer
{
    ValueTask<string> RenderAsync(string templateName, object model);
}

public sealed class LiquidMailTemplateRenderer : ILiquidMailTemplateRenderer
{
    private const string ResourcePrefix = "Notification.Infrastructure.Templates.";
    private readonly Dictionary<string, IFluidTemplate> templates = new(StringComparer.OrdinalIgnoreCase);
    private readonly FluidParser parser = new();
    private readonly TemplateOptions templateOptions = new()
    {
        MemberAccessStrategy = new UnsafeMemberAccessStrategy()
    };
    private readonly Lock syncRoot = new();

    public ValueTask<string> RenderAsync(string templateName, object model)
    {
        var template = GetTemplate(templateName);
        var context = new TemplateContext(model, templateOptions, allowModelMembers: true);

        return template.RenderAsync(context);
    }

    private IFluidTemplate GetTemplate(string templateName)
    {
        lock (syncRoot)
        {
            if (templates.TryGetValue(templateName, out var cachedTemplate))
                return cachedTemplate;

            var assembly = typeof(LiquidMailTemplateRenderer).Assembly;
            var resourceName = $"{ResourcePrefix}{templateName}.liquid";
            using var stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Liquid template '{templateName}' was not found.");
            using var reader = new StreamReader(stream);
            var source = reader.ReadToEnd();

            if (!parser.TryParse(source, out var template, out var error))
                throw new InvalidOperationException($"Liquid template '{templateName}' is invalid: {error}");

            templates[templateName] = template;
            return template;
        }
    }
}
