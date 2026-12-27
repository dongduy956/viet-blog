using System.Text.RegularExpressions;
using System.Text.Encodings.Web;
using System.Net;

namespace Gateway.Api.Middleware;

public partial class XssProtectionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<XssProtectionMiddleware> _logger;

    private static readonly Regex XssPattern = XssDetectionRegex();

    [GeneratedRegex(
        @"<script[^>]*>.*?</script>|" +
        @"javascript\s*:|" +
        @"on\w+\s*=|" +
        @"<iframe[^>]*>|" +
        @"<embed[^>]*>|" +
        @"<object[^>]*>|" +
        @"<svg[^>]*>.*?<script|" +
        @"expression\s*\(|" +
        @"vbscript\s*:|" +
        @"data\s*:\s*text/html|" +
        @"document\.(cookie|write|location|domain)|" +
        @"eval\s*\(|" +
        @"String\.fromCharCode|" +
        @"<[^>]*on\w+\s*=",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex XssDetectionRegex();

    public XssProtectionMiddleware(RequestDelegate next, ILogger<XssProtectionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Check query string
        foreach (var (key, value) in context.Request.Query)
        {
            var text = value.ToString();
            if (!string.IsNullOrEmpty(text) && ContainsXss(text))
            {
                _logger.LogWarning("XSS detected in query parameter '{Key}': {Value}", key, Truncate(text));
                await WriteForbiddenResponse(context);
                return;
            }
        }

        // Check form data
        if (context.Request.HasFormContentType)
        {
            try
            {
                var form = await context.Request.ReadFormAsync();
                foreach (var (key, value) in form)
                {
                    var text = value.ToString();
                    if (!string.IsNullOrEmpty(text) && ContainsXss(text))
                    {
                        _logger.LogWarning("XSS detected in form field '{Key}': {Value}", key, Truncate(text));
                        await WriteForbiddenResponse(context);
                        return;
                    }
                }

                context.Request.EnableBuffering();
            }
            catch (InvalidOperationException)
            {
                // Form already read, continue
            }
        }

        // Set security headers on response (only for non-blocked requests)
        context.Response.OnStarting(() =>
        {
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["X-Frame-Options"] = "DENY";
            context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            return Task.CompletedTask;
        });

        await _next(context);
    }

    private static bool ContainsXss(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return false;
        return XssPattern.IsMatch(input);
    }

    private static async Task WriteForbiddenResponse(HttpContext context)
    {
        context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(
            """{"success":false,"message":"Request blocked: potential XSS detected"}""");
    }

    private static string Truncate(string value, int maxLength = 100)
        => value.Length <= maxLength ? value : value[..maxLength] + "...";
}
