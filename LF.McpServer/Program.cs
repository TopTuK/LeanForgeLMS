using LF.Application;
using LF.Application.Common.OAuth;
using LF.Infrastructure;
using LF.McpServer.Auth;
using LF.McpServer.Tools;
using ModelContextProtocol.AspNetCore.Authentication;
using ModelContextProtocol.Authentication;
using OpenIddict.Validation.AspNetCore;
using Sentry;
using Serilog;

Microsoft.Extensions.Hosting.Extensions.CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.AddServiceDefaults();

    builder.Services.AddOptions<McpHostOptions>()
        .BindConfiguration(McpHostOptions.SectionName)
        .ValidateDataAnnotations()
        .ValidateOnStart();
    var mcpOptions = builder.Configuration.GetSection(McpHostOptions.SectionName).Get<McpHostOptions>()
        ?? throw new InvalidOperationException("Mcp configuration is missing.");

    // Access tokens are JWTs signed by LF.WebApi's OpenIddict server; the signing keys come from its
    // discovery document, so validation needs no database or shared secret.
    builder.Services.AddOpenIddict()
        .AddValidation(validation =>
        {
            validation.SetIssuer(mcpOptions.Issuer);
            validation.AddAudiences(mcpOptions.ResourceUrl);
            validation.UseSystemNetHttp();
            validation.UseAspNetCore();
        });

    if (!string.IsNullOrWhiteSpace(mcpOptions.IssuerBackchannelUrl))
    {
        var issuer = new Uri(mcpOptions.Issuer);
        var backchannel = new Uri(mcpOptions.IssuerBackchannelUrl);
        builder.Services.ConfigureHttpClientDefaults(http =>
            http.AddHttpMessageHandler(() => new IssuerBackchannelHandler(issuer, backchannel)));
    }

    // Challenges go to the MCP handler, which answers 401 with a WWW-Authenticate header pointing at
    // /.well-known/oauth-protected-resource so clients can discover the authorization server.
    builder.Services
        .AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = McpAuthenticationDefaults.AuthenticationScheme;
        })
        .AddMcp(options =>
        {
            options.ResourceMetadata = new ProtectedResourceMetadata
            {
                Resource = mcpOptions.ResourceUrl,
                AuthorizationServers = { mcpOptions.Issuer },
                ScopesSupported = [.. OAuthScopes.All],
                ResourceName = "LeanForge LMS course authoring",
            };
        });

    builder.Services.AddAuthorizationBuilder().AddMcpPolicies();

    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<IMcpCurrentUser, McpCurrentUser>();

    // GrpcChannel rejects Aspire's https+http scheme; http:// works with service discovery.
    builder.Services.AddInfrastructureCourseGrpcClient("http://lf-courseservice");
    builder.Services.AddCourseAuthoringApplication();

    builder.Services
        .AddMcpServer()
        .WithHttpTransport(options => options.Stateless = true)
        .AddAuthorizationFilters()
        .WithRequestFilters(filters => filters.AddCallToolFilter(ToolErrorFilter.Create))
        .WithTools<CourseReadTools>()
        .WithTools<CourseWriteTools>();

    var app = builder.Build();
    app.UseDefaultRequestLogging();

    app.MapDefaultEndpoints();

    app.UseAuthentication();
    app.UseAuthorization();

    app.MapMcp("/mcp").RequireAuthorization(McpPolicies.CourseAuthor);

    app.Run();
}
catch (Exception ex)
{
    SentrySdk.CaptureException(ex);
    Log.Fatal(ex, "LF.McpServer application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
