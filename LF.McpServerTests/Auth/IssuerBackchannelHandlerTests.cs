using System.Net;
using LF.McpServer.Auth;

namespace LF.McpServerTests.Auth;

public class IssuerBackchannelHandlerTests
{
    private sealed class CapturingHandler : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }

    private static async Task<HttpRequestMessage> SendAsync(string url, string issuer = "https://lms.example.com/")
    {
        var inner = new CapturingHandler();
        var handler = new IssuerBackchannelHandler(new Uri(issuer), new Uri("http://lf-webapi:8080"))
        {
            InnerHandler = inner,
        };
        using var client = new HttpClient(handler);
        await client.GetAsync(url, TestContext.Current.CancellationToken);
        return inner.Request!;
    }

    [Fact]
    public async Task IssuerRequests_GoToTheBackchannelAsForwardedHttps()
    {
        var request = await SendAsync("https://lms.example.com/.well-known/jwks?x=1");

        Assert.Equal("http://lf-webapi:8080/.well-known/jwks?x=1", request.RequestUri!.AbsoluteUri);
        Assert.Equal("lms.example.com", request.Headers.Host);
        Assert.Equal(["https"], request.Headers.GetValues("X-Forwarded-Proto"));
    }

    [Fact]
    public async Task IssuerRequests_KeepANonDefaultIssuerPortOnHost()
    {
        var request = await SendAsync(
            "http://localhost:8081/.well-known/openid-configuration",
            issuer: "http://localhost:8081/");

        Assert.Equal("http://lf-webapi:8080/.well-known/openid-configuration", request.RequestUri!.AbsoluteUri);
        Assert.Equal("localhost:8081", request.Headers.Host);
        Assert.Equal(["http"], request.Headers.GetValues("X-Forwarded-Proto"));
    }

    [Theory]
    [InlineData("https://lf-webapi:8080/.well-known/jwks")]
    [InlineData("http://lf-webapi:8080/.well-known/jwks")]
    public async Task LeakedBackchannelRequests_AreRewrittenOntoThePublicIssuer(string url)
    {
        var request = await SendAsync(url);

        Assert.Equal("http://lf-webapi:8080/.well-known/jwks", request.RequestUri!.AbsoluteUri);
        Assert.Equal("lms.example.com", request.Headers.Host);
        Assert.Equal(["https"], request.Headers.GetValues("X-Forwarded-Proto"));
    }

    [Theory]
    [InlineData("https://other.example.com/.well-known/jwks")]
    [InlineData("http://lms.example.com/.well-known/jwks")]
    [InlineData("http://lf-courseservice/course.CourseServiceRpc/GetCourse")]
    public async Task OtherRequests_AreLeftAlone(string url)
    {
        var request = await SendAsync(url);

        Assert.Equal(url, request.RequestUri!.AbsoluteUri);
        Assert.NotEqual("lms.example.com", request.Headers.Host);
        Assert.False(request.Headers.Contains("X-Forwarded-Proto"));
    }
}
