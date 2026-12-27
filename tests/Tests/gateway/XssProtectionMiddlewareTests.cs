using System.Text;
using Gateway.Api.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging.Abstractions;

namespace Tests;

public class XssProtectionMiddlewareTests
{
    [Fact]
    public async Task query_xss_is_rejected_before_the_next_middleware()
    {
        var nextCalled = false;
        var middleware = new XssProtectionMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            NullLogger<XssProtectionMiddleware>.Instance);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.Request.QueryString = new QueryString("?query=%3Cscript%3Ealert(1)%3C%2Fscript%3E");

        await middleware.InvokeAsync(context);

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        Assert.Equal("application/json", context.Response.ContentType);
        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.Contains("potential XSS detected", body);
    }

    [Fact]
    public async Task form_xss_is_rejected_before_the_next_middleware()
    {
        var nextCalled = false;
        var middleware = new XssProtectionMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            NullLogger<XssProtectionMiddleware>.Instance);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var payload = Encoding.UTF8.GetBytes("content=javascript%3Aalert(1)");
        context.Request.Method = HttpMethods.Post;
        context.Request.ContentType = "application/x-www-form-urlencoded";
        context.Request.ContentLength = payload.Length;
        context.Request.Body = new MemoryStream(payload);

        await middleware.InvokeAsync(context);

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
    }

    [Fact]
    public async Task safe_form_runs_the_next_middleware()
    {
        var nextCalled = false;
        var middleware = new XssProtectionMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            NullLogger<XssProtectionMiddleware>.Instance);
        var context = new DefaultHttpContext();
        var payload = Encoding.UTF8.GetBytes("content=safe-value");
        context.Request.Method = HttpMethods.Post;
        context.Request.ContentType = "application/x-www-form-urlencoded";
        context.Request.ContentLength = payload.Length;
        context.Request.Body = new MemoryStream(payload);

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
    }

    [Fact]
    public async Task an_already_consumed_form_continues_to_the_next_middleware()
    {
        var nextCalled = false;
        var middleware = new XssProtectionMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            NullLogger<XssProtectionMiddleware>.Instance);
        var context = new DefaultHttpContext();
        context.Features.Set<IFormFeature>(new ThrowingFormFeature());

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
    }

    [Fact]
    public async Task safe_request_runs_the_next_middleware()
    {
        var nextCalled = false;
        var middleware = new XssProtectionMiddleware(
            async context =>
            {
                nextCalled = true;
                await context.Response.StartAsync();
            },
            NullLogger<XssProtectionMiddleware>.Instance);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.Request.QueryString = new QueryString("?query=safe-value");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
    }

    private sealed class ThrowingFormFeature : IFormFeature
    {
        public bool HasFormContentType => true;
        public IFormCollection? Form { get; set; }
        public IFormCollection ReadForm() => throw new InvalidOperationException();
        public Task<IFormCollection> ReadFormAsync(CancellationToken cancellationToken) =>
            throw new InvalidOperationException();
    }
}
