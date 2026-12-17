using LF.Application.Common.Interfaces;
using LF.Application.Services.Course;
using LF.Application.Services.Enrollment;
using LF.Application.Services.Payment;
using LF.Application.Services.OAuth;
using LF.Application.Services.Promo;
using LF.Application.Services.Scorm;
using LF.Application.Services.Storage;
using LF.Application.Services.User;
using LF.Infrastructure.Services.Documents;
using LF.Infrastructure.Services.Email;
using LF.Infrastructure.Services.FeatureFlags;
using LF.Infrastructure.Services.Payment;
using LF.IdentityService;
using LF.Infrastructure.Persistence;
using LF.Infrastructure.Persistence.Repositories;
using LF.Infrastructure.Persistence.Seed;
using LF.Infrastructure.Services.Identity;
using LF.Infrastructure.Services.Storage;
using Mapster;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minio;
using Unleash;

namespace LF.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("leanforge")
            ?? throw new InvalidOperationException("Connection string 'leanforge' not found.");

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.Configure<List<DefaultAdminEntry>>(configuration.GetSection("DefaultAdmins"));
        services.AddScoped<IStorageRepository, StorageRepository>();

        return services;
    }

    // OpenIddict core + EF Core stores (clients, authorizations, tokens) on AppDbContext. Requires
    // AddInfrastructureDatabase; the host chains its own AddServer(...) configuration onto the result.
    public static OpenIddictBuilder AddInfrastructureOpenIddictStores(this IServiceCollection services)
    {
        var builder = services.AddOpenIddict();
        builder.AddCore(options => options.UseEntityFrameworkCore().UseDbContext<AppDbContext>());

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IOAuthClientRegistry, Services.OAuth.OpenIddictClientRegistry>();
        services.AddScoped<IOAuthConsentStore, Services.OAuth.OpenIddictConsentStore>();

        return builder;
    }

    public static IServiceCollection AddInfrastructureGrpcClient(this IServiceCollection services, string identityServiceAddress)
    {
        TypeAdapterConfig.GlobalSettings.Scan(typeof(DependencyInjection).Assembly);

        services.AddGrpcClient<UserServiceRpc.UserServiceRpcClient>(options =>
        {
            options.Address = new Uri(identityServiceAddress);
        });
        services.AddScoped<IGrpcIdentityService, GrpcIdentityService>();

        return services;
    }

    public static IServiceCollection AddInfrastructureCourseGrpcClient(this IServiceCollection services, string courseServiceAddress)
    {
        TypeAdapterConfig.GlobalSettings.Scan(typeof(DependencyInjection).Assembly);

        services.AddGrpcClient<global::LF.CourseService.CourseServiceRpc.CourseServiceRpcClient>(options =>
        {
            options.Address = new Uri(courseServiceAddress);
        })
        .ConfigureChannel(options =>
        {
            options.MaxReceiveMessageSize = ScormPackageLimits.GrpcMaxMessageBytes;
        });
        services.AddScoped<IGrpcCourseService, Services.Course.GrpcCourseService>();
        services.AddScoped<IGrpcEnrollmentService, Services.Enrollment.GrpcEnrollmentService>();
        services.AddScoped<IGrpcPromoCodeService, Services.Promo.GrpcPromoCodeService>();

        return services;
    }

    public static IServiceCollection AddInfrastructurePaymentGrpcClient(this IServiceCollection services, string paymentServiceAddress)
    {
        TypeAdapterConfig.GlobalSettings.Scan(typeof(DependencyInjection).Assembly);

        services.AddGrpcClient<global::LF.PaymentService.PaymentServiceRpc.PaymentServiceRpcClient>(options =>
        {
            options.Address = new Uri(paymentServiceAddress);
        });
        services.AddScoped<IGrpcPaymentService, Services.Payment.GrpcPaymentService>();

        return services;
    }

    // Robokassa hosted-checkout gateway (IPaymentGateway) for LF.PaymentService.
    public static IServiceCollection AddInfrastructureRobokassa(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RobokassaOptions>(configuration.GetSection(RobokassaOptions.SectionName));
        services.AddScoped<IPaymentGateway, RobokassaPaymentGateway>();

        return services;
    }

    // Unleash-backed IFeatureFlagService for LF.WebApi and LF.NotificationService — both sit on
    // the public-egress network. LF.IdentityService/LF.CourseService/LF.PaymentService deliberately
    // do not call this: they run on an egress-less internal network and cannot reach the Unleash server.
    public static IServiceCollection AddInfrastructureFeatureFlags(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(UnleashOptions.SectionName);
        services.Configure<UnleashOptions>(section);

        var options = section.Get<UnleashOptions>();
        if (options?.IsConfigured != true)
        {
            // No server configured — every flag reads as off rather than the app failing to start.
            services.AddSingleton<IFeatureFlagService, DisabledFeatureFlagService>();
            return services;
        }

        services.AddSingleton<IUnleash>(sp => UnleashClientBuilder.Build(
            options,
            sp.GetRequiredService<IHostEnvironment>().ApplicationName,
            sp.GetRequiredService<ILogger<IUnleash>>()));

        services.AddSingleton<IFeatureFlagService, UnleashFeatureFlagService>();
        services.AddHostedService<UnleashInitializer>();

        return services;
    }

    // MailKit-backed IEmailSender for LF.NotificationService. isConfigured is false when the Smtp section
    // is missing or still holds CHANGE_ME, so the host can skip scheduling delivery instead of burning retries.
    public static IServiceCollection AddInfrastructureEmail(this IServiceCollection services, IConfiguration configuration, out bool isConfigured)
    {
        var section = configuration.GetSection(SmtpOptions.SectionName);
        services.Configure<SmtpOptions>(section);
        services.AddScoped<IEmailSender, MailKitEmailSender>();

        isConfigured = section.Get<SmtpOptions>()?.IsConfigured == true;

        return services;
    }

    // QuestPDF-backed ICoursePdfRenderer for LF.WebApi (course PDF export). Fonts are embedded, so the
    // runtime image needs no font packages.
    public static IServiceCollection AddInfrastructurePdf(this IServiceCollection services)
    {
        QuestPdfSetup.EnsureConfigured();
        services.AddSingleton<ICoursePdfRenderer, QuestPdfCourseRenderer>();

        return services;
    }

    // IMinioClient for LF.WebApi, built from the "minio" connection string (Endpoint=...;AccessKey=...;
    // SecretKey=...) that the AppHost or docker-compose injects. Parsed eagerly so a missing or
    // malformed connection string fails startup instead of the first storage call.
    public static IServiceCollection AddInfrastructureMinioClient(this IServiceCollection services, string? connectionString)
    {
        var settings = MinioConnectionSettings.Parse(connectionString);

        services.TryAddSingleton(_ => new MinioClientFactory(client =>
        {
            client.WithEndpoint(settings.Endpoint).WithSSL(settings.UseSsl);

            if (settings.AccessKey is not null && settings.SecretKey is not null)
                client.WithCredentials(settings.AccessKey, settings.SecretKey);

            client.SetTraceOff();
        }).CreateClient());

        return services;
    }

    public static IServiceCollection AddInfrastructureFileStorage(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<MinioStorageOptions>(configuration.GetSection("Minio"));

        services.AddScoped<IFileStorageService>(sp =>
        {
            var bucketName = sp.GetRequiredService<IOptions<MinioStorageOptions>>().Value.AvatarsBucketName;
            return new MinioFileStorageService(sp.GetRequiredService<ILogger<MinioFileStorageService>>(), sp.GetRequiredService<IMinioClient>(), bucketName);
        });

        services.AddKeyedScoped<IFileStorageService>("storage", (sp, _) =>
        {
            var bucketName = sp.GetRequiredService<IOptions<MinioStorageOptions>>().Value.StorageBucketName;
            return new MinioFileStorageService(sp.GetRequiredService<ILogger<MinioFileStorageService>>(), sp.GetRequiredService<IMinioClient>(), bucketName);
        });

        services.AddHostedService<MinioBucketInitializer>();

        return services;
    }
}
