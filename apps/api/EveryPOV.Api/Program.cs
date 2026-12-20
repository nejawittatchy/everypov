using System.Threading.RateLimiting;
using EveryPOV.Api.Endpoints;
using EveryPOV.Application.Abstractions;
using EveryPOV.Application.Common;
using EveryPOV.Application.Options;
using EveryPOV.Infrastructure;
using EveryPOV.Infrastructure.Persistence;
using EveryPOV.Infrastructure.Storage;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEveryPovInfrastructure(builder.Configuration);

builder.Services
    .AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddRoles<IdentityRole<Guid>>()
    .AddEntityFrameworkStores<EveryPovDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies(cookies =>
    {
        cookies.ApplicationCookie?.Configure(options =>
        {
            options.Cookie.Name = "everypov.auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;
            options.SlidingExpiration = true;
            options.ExpireTimeSpan = TimeSpan.FromDays(7);
            options.Events.OnRedirectToLogin = ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });
    });

builder.Services.AddAuthorization();

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "everypov.csrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:3000"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("EveryPovWeb", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("auth", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 20;
        opt.QueueLimit = 0;
    });
    options.AddFixedWindowLimiter("guest-join", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 30;
        opt.QueueLimit = 0;
    });
    options.AddFixedWindowLimiter("uploads", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 60;
        opt.QueueLimit = 0;
    });
});

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
});

builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var feature = context.Features.Get<IExceptionHandlerFeature>();
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("GlobalExceptionHandler");
        if (feature?.Error is not null)
        {
            logger.LogError(feature.Error, "Unhandled API exception on {Path}", context.Request.Path);
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(
            ApiResponse<object>.Fail("INTERNAL_ERROR", "An unexpected error occurred.", traceId: context.TraceIdentifier));
    });
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("EveryPovWeb");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");

var apiV1 = app.MapGroup("/api/v1");

apiV1.MapGet("/system/config", (
    IOptions<UploadLimitsOptions> limits,
    IOptions<GoogleDriveOptions> driveOptions,
    IOptions<ThumbnailStorageOptions> thumbOptions) =>
{
    var payload = new
    {
        product = "EveryPOV",
        version = "v1",
        storage = new
        {
            originalsProvider = "GoogleDrive",
            googleDriveRequired = true,
            googleDriveMode = driveOptions.Value.UseMock ? "mock" : "live",
            thumbnailsMode = thumbOptions.Value.UseMock ? "mock" : "s3"
        },
        uploadLimits = new
        {
            maxFileSizeBytes = limits.Value.MaxFileSizeBytes,
            maxPhotosPerBatch = limits.Value.MaxPhotosPerBatch,
            maxConcurrentUploads = limits.Value.MaxConcurrentUploadsPerClient,
            allowedContentTypes = limits.Value.AllowedContentTypes
        }
    };
    return Results.Ok(ApiResponse<object>.Ok(payload));
});

apiV1.MapGet("/auth/csrf-token", (HttpContext httpContext, IAntiforgery antiforgery) =>
{
    var tokens = antiforgery.GetAndStoreTokens(httpContext);
    return Results.Ok(ApiResponse<object>.Ok(new { token = tokens.RequestToken }));
});

apiV1.MapAuthEndpoints();
apiV1.MapGoogleDriveEndpoints();
apiV1.MapEventEndpoints();
apiV1.MapParticipantEndpoints();
apiV1.MapInvitationAndQrEndpoints();
apiV1.MapPhotoEndpoints();
apiV1.MapGalleryEndpoints();
apiV1.MapModerationAndAdminEndpoints();

if (app.Environment.IsDevelopment())
{
    var useMockDrive = app.Configuration.GetValue<bool>("Storage:GoogleDrive:UseMock", true);
    if (useMockDrive)
    {
        apiV1.MapPut("/dev/mock-gdrive/upload/{fileId}", async (
            string fileId,
            HttpRequest request,
            LocalMockGoogleDriveStorageService mockDrive,
            CancellationToken ct) =>
        {
            await mockDrive.SaveMockUploadedBytesAsync(fileId, request.Body, ct);
            return Results.Ok(new { id = fileId, status = "uploaded" });
        });
    }

    var useMockThumbs = app.Configuration.GetValue<bool>("Storage:Thumbnails:UseMock", true);
    if (useMockThumbs)
    {
        apiV1.MapGet("/dev/mock-thumbnails/{*key}", async (
            string key,
            IFileStorageService storage,
            CancellationToken ct) =>
        {
            var decodedKey = Uri.UnescapeDataString(key);
            if (!await storage.ExistsAsync(decodedKey, ct))
            {
                return Results.NotFound();
            }

            var stream = await storage.GetObjectAsync(decodedKey, ct);
            return Results.Stream(stream, "image/webp");
        });
    }
}

app.Run();
