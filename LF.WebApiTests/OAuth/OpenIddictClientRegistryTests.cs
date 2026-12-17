using System.Reflection;
using LF.Application.ModelDto.OAuth;
using LF.Infrastructure.Services.OAuth;
using OpenIddict.Abstractions;

namespace LF.WebApiTests.OAuth;

public class OpenIddictClientRegistryTests
{
    public class CreateOnlyManager : DispatchProxy
    {
        public OpenIddictApplicationDescriptor? Created { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(IOpenIddictApplicationManager.CreateAsync) && args?[0] is OpenIddictApplicationDescriptor descriptor)
            {
                Created = descriptor;
                return new ValueTask<object>(new object());
            }

            throw new NotSupportedException(targetMethod?.Name);
        }
    }

    [Fact]
    public async Task RegisterPublicClientAsync_EchoesRedirectUrisExactlyAsRegistered()
    {
        var manager = DispatchProxy.Create<IOpenIddictApplicationManager, CreateOnlyManager>();
        var registry = new OpenIddictClientRegistry(manager, TimeProvider.System);
        const string loopback = "http://LOCALHOST:6274/oauth/callback";
        const string appScheme = "cursor://anysphere.cursor-retrieval/oauth/callback";

        var client = await registry.RegisterPublicClientAsync(new RegisterOAuthClientDto
        {
            ClientName = "Claude",
            RedirectUris = [new Uri(loopback), new Uri(appScheme)],
            Scopes = ["courses:read"],
            Resources = ["https://mcp.example/mcp"],
        }, TestContext.Current.CancellationToken);

        Assert.Equal([loopback, appScheme], client.RedirectUris);
        Assert.Equal(client.RedirectUris, ((CreateOnlyManager)(object)manager).Created!.RedirectUris.Select(u => u.OriginalString));
    }
}
