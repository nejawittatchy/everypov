using Amazon.Runtime;
using Amazon.S3;
using EveryPOV.Application.Abstractions;
using EveryPOV.Application.Options;
using EveryPOV.Infrastructure.Persistence;
using EveryPOV.Infrastructure.Services;
using EveryPOV.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EveryPOV.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddEveryPovInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<AppOptions>(configuration.GetSection(AppOptions.SectionName));
        services.Configure<UploadLimitsOptions>(configuration.GetSection(UploadLimitsOptions.SectionName));
        services.Configure<ThumbnailStorageOptions>(configuration.GetSection(ThumbnailStorageOptions.SectionName));
        services.Configure<GoogleDriveOptions>(configuration.GetSection(GoogleDriveOptions.SectionName));

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=everypov;Username=everypov;Password=everypov_dev_password";

        services.AddDbContext<EveryPovDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsAssembly(typeof(EveryPovDbContext).Assembly.FullName)));

        services.AddDataProtection();
        services.AddScoped<ITokenProtector, DataProtectionTokenProtector>();
        services.AddSingleton<IPlanEntitlementService, DefaultPlanEntitlementService>();
        services.AddSingleton<IImageProcessingService, SkiaSharpImageProcessingService>();
        services.AddSingleton<IQrCodeService, QrCodeService>();
        services.AddSingleton<IEmailSender, LoggingEmailSender>();

        var useMockGoogleDrive = configuration.GetValue<bool>("Storage:GoogleDrive:UseMock", true);
        if (useMockGoogleDrive)
        {
            services.AddSingleton<LocalMockGoogleDriveStorageService>();
            services.AddSingleton<IGoogleDriveStorageService>(sp => sp.GetRequiredService<LocalMockGoogleDriveStorageService>());
        }
        else
        {
            services.AddHttpClient<IGoogleDriveStorageService, GoogleDriveStorageService>();
        }

        var useMockThumbnails = configuration.GetValue<bool>("Storage:Thumbnails:UseMock", true);
        if (useMockThumbnails)
        {
            services.AddSingleton<LocalMockFileStorageService>();
            services.AddSingleton<IFileStorageService>(sp => sp.GetRequiredService<LocalMockFileStorageService>());
        }
        else
        {
            services.AddSingleton<IAmazonS3>(sp =>
            {
                var opts = sp.GetRequiredService<IOptions<ThumbnailStorageOptions>>().Value;
                var config = new AmazonS3Config
                {
                    ServiceURL = opts.Endpoint,
                    ForcePathStyle = opts.ForcePathStyle
                };
                return new AmazonS3Client(new BasicAWSCredentials(opts.AccessKey, opts.SecretKey), config);
            });
            services.AddSingleton<IFileStorageService, S3CompatibleStorageService>();
        }

        return services;
    }
}
