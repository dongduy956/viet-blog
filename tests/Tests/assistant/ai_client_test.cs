using Assistant.Application.Ai;

namespace Tests;

public class ai_client_test
{
    [Theory]
    [InlineData("gemini", "", "", false)]
    [InlineData("gemini", "key", "", true)]
    [InlineData("openai-compatible", "", "http://localhost:11434/v1", true)]
    [InlineData("openai-compatible", "key", "", false)]
    public void is_configured_depends_on_provider(string provider, string key, string url, bool expected)
    {
        var options = new AiOptions { Provider = provider, Model = "model", ApiKey = key, BaseUrl = url };

        Assert.Equal(expected, options.IsConfigured);
    }

    [Fact]
    public void unknown_provider_is_rejected() =>
        Assert.Throws<InvalidOperationException>(() =>
            AiClientFactory.Create(new AiOptions { Provider = "x", ApiKey = "k" }));

    [Theory]
    [InlineData("gemini", "")]
    [InlineData("openai-compatible", "http://localhost:11434/v1")]
    public void supported_providers_create_a_client(string provider, string url)
    {
        using var client = AiClientFactory.Create(new AiOptions
        {
            Provider = provider,
            Model = "model",
            ApiKey = "key",
            BaseUrl = url
        });

        Assert.NotNull(client);
    }

    [Fact]
    public void quota_errors_are_recognised_even_when_wrapped()
    {
        var quota = new HttpRequestException("quota", null, System.Net.HttpStatusCode.TooManyRequests);

        Assert.True(AiErrors.IsQuotaExceeded(new InvalidOperationException("outer", quota)));
        Assert.False(AiErrors.IsQuotaExceeded(
            new HttpRequestException("down", null, System.Net.HttpStatusCode.BadGateway)));
    }
}
