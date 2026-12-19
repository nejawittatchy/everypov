using EveryPOV.Application.Abstractions;
using EveryPOV.Application.Options;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QRCoder;

namespace EveryPOV.Infrastructure.Services;

public sealed class DataProtectionTokenProtector(IDataProtectionProvider provider) : ITokenProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("EveryPOV.GoogleDrive.Tokens.v1");

    public string Protect(string plaintext) => _protector.Protect(plaintext);
    public string Unprotect(string protectedText) => _protector.Unprotect(protectedText);
}

public sealed class DefaultPlanEntitlementService(IOptions<UploadLimitsOptions> options) : IPlanEntitlementService
{
    public Task<PlanEntitlements> GetEventEntitlementsAsync(Guid eventId, CancellationToken ct = default)
    {
        var opts = options.Value;
        return Task.FromResult(new PlanEntitlements(
            MaxFileSizeBytes: opts.MaxFileSizeBytes,
            MaxPhotosPerBatch: opts.MaxPhotosPerBatch,
            MaxConcurrentUploads: opts.MaxConcurrentUploadsPerClient,
            MaxEventStorageBytes: opts.DefaultMaxEventStorageBytes,
            AllowedContentTypes: opts.AllowedContentTypes
        ));
    }
}

public sealed class QrCodeService : IQrCodeService
{
    public byte[] GeneratePng(string url, int pixelsPerModule = 10)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data);
        return png.GetGraphic(pixelsPerModule);
    }

    public string GenerateSvg(string url, int pixelsPerModule = 10)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
        var svg = new SvgQRCode(data);
        return svg.GetGraphic(pixelsPerModule);
    }
}

public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        logger.LogInformation("DEV Email queued to {ToEmail} | Subject: {Subject}", toEmail, subject);
        return Task.CompletedTask;
    }
}
