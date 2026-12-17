var builder = DistributedApplication.CreateBuilder(args);

// Set by the "payment-check" launch profile. Starts an ngrok tunnel to lf-webapi so Robokassa's
// ResultURL webhook and Success/Fail redirects can reach the local machine.
var tunnelEnabled = string.Equals(builder.Configuration["LF_TUNNEL"], "true", StringComparison.OrdinalIgnoreCase);

var pgUser = builder.AddParameter("postgres-user", "leanforge");
var pgPassword = builder.AddParameter("postgres-password", "leanforge", secret: true);
var postgres = builder
    .AddPostgres("postgres", port: 5432)
    .WithEnvironment("POSTGRES_USER", "leanforge") // for scripts
    .WithEnvironment("POSTGRES_PASSWORD", "leanforge") // for scripts
    .WithEnvironment("POSTGRES_DB", "leanforge") // for scripts
    .WithUserName(pgUser)
    .WithPassword(pgPassword)
    .WithDataVolume("leanforge-db")
    .AddDatabase("leanforge");

var minioUser = builder.AddParameter("minio-user", "minioadmin");
var minioPassword = builder.AddParameter("minio-password", "minioadmin", secret: true);

// Sentry DSN forwarded to every service as SENTRY_DSN (the Sentry SDK reads that env var
// natively). Resolves from AppHost configuration/user-secrets; empty when unset, which
// leaves Sentry disabled for that session.
// Aspire 17 rejects empty values for required parameters, so every parameter below that is
// legitimately unset (an optional integration) is marked AsOptional.
var sentryDsn = builder
    .AddParameter(
        "sentry-dsn",
        () => builder.Configuration["SENTRY_DSN"] ?? string.Empty,
        secret: true)
    .AsOptional();

// Unleash client API token for the feature flag server. lf-webapi and lf-notificationservice
// need it; the egress-less gRPC services never evaluate flags. Empty when unset, which leaves
// every flag off.
var unleashApiKey = builder
    .AddParameter(
        "unleash-api-key",
        () => builder.Configuration["UNLEASH_API_KEY"] ?? string.Empty,
        secret: true)
    .AsOptional();

// SMTP settings for lf-notificationservice. Empty when unset, which leaves email dispatch
// disabled (queued emails stay Pending) rather than failing every delivery attempt.
var smtpHost = builder
    .AddParameter("smtp-host", () => builder.Configuration["SMTP_HOST"] ?? string.Empty)
    .AsOptional();
var smtpUserName = builder
    .AddParameter("smtp-username", () => builder.Configuration["SMTP_USERNAME"] ?? string.Empty)
    .AsOptional();
var smtpPassword = builder
    .AddParameter(
        "smtp-password",
        () => builder.Configuration["SMTP_PASSWORD"] ?? string.Empty,
        secret: true)
    .AsOptional();
var smtpFromAddress = builder
    .AddParameter(
        "smtp-from-address",
        () => builder.Configuration["SMTP_FROM_ADDRESS"] ?? builder.Configuration["SMTP_USERNAME"] ?? string.Empty)
    .AsOptional();

// The toolkit defaults to docker.io/minio/minio, which MinIO withdrew from Docker Hub
// (2026-09-11); quay.io/minio/minio now requires auth too. pgsty/minio is a maintained
// community build of the same server — keep the tag in sync with docker-compose*.yml.
// Declared as a plain container: the Community Toolkit removed its MinIO hosting integration
// in 13.6 (upstream archived) and its last release is bound to Aspire.Hosting 13.5.
var minio = builder
    .AddContainer("minio", "pgsty/minio", "RELEASE.2026-08-04T00-00-00Z")
    .WithImageRegistry("docker.io")
    .WithHttpEndpoint(port: 9000, targetPort: 9000, name: "http")
    .WithHttpEndpoint(targetPort: 9001, name: "console")
    .WithEnvironment("MINIO_ROOT_USER", minioUser)
    .WithEnvironment("MINIO_ROOT_PASSWORD", minioPassword)
    .WithArgs("server", "/data", "--console-address", ":9001")
    .WithVolume("leanforge-minio-data", "/data")
    .WithHttpHealthCheck("/minio/health/live", 200, "http");
var minioEndpoint = minio.GetEndpoint("http");

var identityService = builder
    .AddDotnetProject("lf-identityservice", "../LF.IdentityService/Lf.IdentityService.csproj")
    .WithEnvironment("SENTRY_DSN", sentryDsn)
    .WithReference(postgres)
    .WaitFor(postgres);

var courseService = builder
    .AddDotnetProject("lf-courseservice", "../LF.CourseService/LF.CourseService.csproj")
    .WithEnvironment("SENTRY_DSN", sentryDsn)
    .WithReference(postgres)
    .WaitFor(postgres);

var paymentService = builder
    .AddDotnetProject("lf-paymentservice", "../LF.PaymentService/LF.PaymentService.csproj")
    .WithEnvironment("SENTRY_DSN", sentryDsn)
    .WithReference(postgres)
    .WaitFor(postgres);

// Delivers the LFEmailMessages outbox. Plain HTTP/1.1 (no gRPC), so its /health works with
// Aspire's probe. WaitForStart on identityService: that host applies migrations but its
// Http2-only /health endpoint would make WaitFor hang.
builder
    .AddDotnetProject("lf-notificationservice", "../LF.NotificationService/LF.NotificationService.csproj")
    .WithEnvironment("SENTRY_DSN", sentryDsn)
    .WithEnvironment("Smtp__Host", smtpHost)
    .WithEnvironment("Smtp__UserName", smtpUserName)
    .WithEnvironment("Smtp__Password", smtpPassword)
    .WithEnvironment("Smtp__FromAddress", smtpFromAddress)
    .WithEnvironment("Unleash__ApiKey", unleashApiKey)
    .WithReference(postgres)
    .WaitFor(postgres)
    .WaitForStart(identityService);

var webApp = builder
    .AddViteApp("lf-webapp", "../lf.webapp")
    .WithNpm()
    .WithHttpEndpoint(port: 5173, env: "PORT");

var webApi = builder
    // Pin the launch profile explicitly: LF.WebApi/Properties/launchSettings.json declares "http"
    // before "https", and Aspire defaults a project resource to the first "Project" profile in the
    // file. Without this, lf-webapi never gets an HTTPS endpoint under Aspire, every request (including
    // the PMI/Google/Yandex OIDC/OAuth challenge redirect_uri) is plaintext, and those providers
    // reject the http:// redirect_uri ("External authentication does not support http").
    .AddDotnetProject("lf-webapi", "../LF.WebApi/LF.WebApi.csproj", options => options.LaunchProfileName = "https")
    .WithEnvironment("SENTRY_DSN", sentryDsn)
    .WithEnvironment("Unleash__ApiKey", unleashApiKey)
    .WithReference(identityService)
    .WithReference(courseService)
    .WithReference(paymentService)
    .WithReference(webApp)
    .WaitFor(webApp)
    .WithReference(minioEndpoint)
    .WaitFor(minio)
    // Same connection string the removed toolkit integration produced, and the same shape
    // docker-compose passes as ConnectionStrings__minio, so the client sees one format everywhere.
    .WithEnvironment(
        "ConnectionStrings__minio",
        $"Endpoint=http://{minioEndpoint.Property(EndpointProperty.Host)}:{minioEndpoint.Property(EndpointProperty.Port)};AccessKey={minioUser};SecretKey={minioPassword}")
    .WithReference(postgres)
    .WaitFor(postgres);

// MCP server for course authoring. lf-webapi is its OAuth authorization server: tokens carry
// lf-webapi's http URL as "iss" (MCP clients such as Node-based ones don't trust the dev HTTPS
// certificate) and this server's /mcp URL as audience, so both sides get the same two values.
var webApiHttp = webApi.GetEndpoint("http");
var mcpServer = builder
    .AddDotnetProject("lf-mcpserver", "../LF.McpServer/LF.McpServer.csproj")
    .WithEnvironment("SENTRY_DSN", sentryDsn)
    .WithReference(courseService)
    .WaitForStart(courseService)
    .WaitForStart(webApi);
var mcpResourceUrl = ReferenceExpression.Create($"{mcpServer.GetEndpoint("http").Property(EndpointProperty.Url)}/mcp");
var oauthIssuer = ReferenceExpression.Create($"{webApiHttp.Property(EndpointProperty.Url)}/");

mcpServer
    .WithEnvironment("Mcp__Issuer", oauthIssuer)
    .WithEnvironment("Mcp__ResourceUrl", mcpResourceUrl);
webApi
    .WithEnvironment("OAuthServer__Issuer", oauthIssuer)
    .WithEnvironment("OAuthServer__McpResourceUrl", mcpResourceUrl);

if (tunnelEnabled)
{
    // The gRPC hosts are Http2-only, so their /health endpoint rejects Aspire's HTTP/1.1 readiness
    // probe and WaitFor(...) would hang lf-webapi forever. Wait for Running instead of Healthy.
    webApi
        .WaitForStart(identityService)
        .WaitForStart(courseService)
        .WaitForStart(paymentService);

    var ngrokAuthToken = builder.AddParameter(
        "ngrok-auth-token",
        () => builder.Configuration["NGROK_AUTHTOKEN"]
              ?? throw new InvalidOperationException(
                  "The payment-check launch profile needs an ngrok auth token: "
                  + "dotnet user-secrets set NGROK_AUTHTOKEN <token> --project LeanForgeLMS.AppHost"),
        secret: true);

    builder
        .AddNgrok("ngrok", endpointPort: 4040) // fixed inspector port: http://localhost:4040
        .WithAuthToken(ngrokAuthToken)
        .WithTunnelEndpoint(webApi, "http"); // ephemeral public domain -> lf-webapi http endpoint
}
else
{
    webApi
        .WaitFor(identityService)
        .WaitFor(courseService)
        .WaitFor(paymentService);
}

builder
    .Build()
    .Run();
