using EveryPOV.Application.Abstractions;
using EveryPOV.Application.Options;
using EveryPOV.Domain.Entities;
using EveryPOV.Domain.Enums;
using EveryPOV.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EveryPOV.Worker;

public sealed class PhotoProcessingWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<UploadLimitsOptions> limitsOptions,
    ILogger<PhotoProcessingWorker> logger) : BackgroundService
{
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ErrorBackoff = TimeSpan.FromSeconds(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("EveryPOV PhotoProcessingWorker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var processedAny = await ProcessNextJobAsync(stoppingToken);
                if (!processedAny)
                {
                    await Task.Delay(IdleDelay, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Worker poll cycle failed (is PostgreSQL running?). Backing off for {Delay}s.", ErrorBackoff.TotalSeconds);
                await Task.Delay(ErrorBackoff, stoppingToken);
            }
        }
    }

    private async Task<bool> ProcessNextJobAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EveryPovDbContext>();
        var drive = scope.ServiceProvider.GetRequiredService<IGoogleDriveStorageService>();
        var thumbnails = scope.ServiceProvider.GetRequiredService<IFileStorageService>();
        var imageProcessor = scope.ServiceProvider.GetRequiredService<IImageProcessingService>();
        var protector = scope.ServiceProvider.GetRequiredService<ITokenProtector>();

        var now = DateTimeOffset.UtcNow;
        var job = await db.PhotoProcessingJobs
            .Include(j => j.Photo)
                .ThenInclude(p => p.Event)
                    .ThenInclude(e => e.StorageConnection)
            .Where(j => (j.Status == JobStatus.Queued || j.Status == JobStatus.Failed)
                        && j.Attempts < j.MaxAttempts
                        && j.NextAttemptAt <= now)
            .OrderBy(j => j.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (job is null)
        {
            return false;
        }

        job.Status = JobStatus.Processing;
        job.Attempts += 1;
        job.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        try
        {
            if (job.JobType == PhotoJobType.ValidateAndThumbnail)
            {
                await HandleValidateAndThumbnailAsync(job, db, drive, thumbnails, imageProcessor, protector, ct);
            }
            else if (job.JobType == PhotoJobType.DeleteStorageObjects)
            {
                await HandleDeleteObjectsAsync(job, db, drive, thumbnails, protector, ct);
            }

            job.Status = JobStatus.Succeeded;
            job.LastError = null;
            job.UpdatedAt = DateTimeOffset.UtcNow;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Job {JobId} ({JobType}) failed on attempt {Attempt}/{MaxAttempts}.",
                job.Id, job.JobType, job.Attempts, job.MaxAttempts);

            job.LastError = ex.Message.Length > 950 ? ex.Message[..950] : ex.Message;
            job.Status = job.Attempts >= job.MaxAttempts ? JobStatus.DeadLetter : JobStatus.Failed;
            job.NextAttemptAt = DateTimeOffset.UtcNow.AddSeconds(Math.Pow(2, job.Attempts) * 10);
            job.UpdatedAt = DateTimeOffset.UtcNow;

            if (job.JobType == PhotoJobType.ValidateAndThumbnail && job.Status == JobStatus.DeadLetter)
            {
                job.Photo.Status = PhotoStatus.Failed;
                job.Photo.StatusReason = "Processing failed after maximum retries.";
            }
        }

        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task HandleValidateAndThumbnailAsync(
        PhotoProcessingJob job,
        EveryPovDbContext db,
        IGoogleDriveStorageService drive,
        IFileStorageService thumbnails,
        IImageProcessingService imageProcessor,
        ITokenProtector protector,
        CancellationToken ct)
    {
        var photo = job.Photo;
        var connection = photo.Event.StorageConnection
            ?? throw new InvalidOperationException("Event has no connected Google Drive storage.");

        if (string.IsNullOrWhiteSpace(photo.DriveFileId))
        {
            throw new InvalidOperationException("Photo is missing DriveFileId.");
        }

        photo.Status = PhotoStatus.Processing;
        await db.SaveChangesAsync(ct);

        var refreshToken = protector.Unprotect(connection.EncryptedRefreshToken);
        var accessToken = await drive.RefreshAccessTokenAsync(refreshToken, ct);

        await using var originalStream = await drive.DownloadFileAsync(accessToken, photo.DriveFileId, ct);
        var limits = limitsOptions.Value;
        var result = await imageProcessor.ValidateAndCreateThumbnailAsync(
            originalStream,
            limits.ThumbnailMaxWidthPx,
            limits.ThumbnailQuality,
            ct);

        if (!result.IsValid || result.ThumbnailWebpBytes is null)
        {
            // Remove untrusted/malformed file from organiser's Drive and quarantine record.
            await drive.DeleteFileAsync(accessToken, photo.DriveFileId, ct);
            photo.Status = PhotoStatus.Quarantined;
            photo.StatusReason = result.FailureReason ?? "Invalid image file.";
            photo.ProcessedAt = DateTimeOffset.UtcNow;
            logger.LogWarning("Quarantined photo {PhotoId}: {Reason}", photo.Id, photo.StatusReason);
            return;
        }

        var thumbnailKey = $"everypov/events/{photo.EventId}/thumbnails/{photo.Id}.webp";
        await using var thumbStream = new MemoryStream(result.ThumbnailWebpBytes);
        await thumbnails.PutObjectAsync(thumbnailKey, thumbStream, "image/webp", ct);

        photo.ContentType = result.DetectedMimeType ?? photo.ContentType;
        photo.Width = result.Width;
        photo.Height = result.Height;
        photo.ThumbnailKey = thumbnailKey;
        photo.Status = photo.Event.Permissions?.RequireApproval == true
            ? PhotoStatus.Uploaded
            : PhotoStatus.Ready;
        photo.ProcessedAt = DateTimeOffset.UtcNow;
    }

    private static async Task HandleDeleteObjectsAsync(
        PhotoProcessingJob job,
        EveryPovDbContext db,
        IGoogleDriveStorageService drive,
        IFileStorageService thumbnails,
        ITokenProtector protector,
        CancellationToken ct)
    {
        var photo = job.Photo;

        if (!string.IsNullOrWhiteSpace(photo.ThumbnailKey))
        {
            await thumbnails.DeleteAsync(photo.ThumbnailKey, ct);
        }

        if (!string.IsNullOrWhiteSpace(photo.DriveFileId) && photo.Event.StorageConnection is { } connection)
        {
            var refreshToken = protector.Unprotect(connection.EncryptedRefreshToken);
            var accessToken = await drive.RefreshAccessTokenAsync(refreshToken, ct);
            await drive.DeleteFileAsync(accessToken, photo.DriveFileId, ct);
        }

        photo.Status = PhotoStatus.Deleted;
        photo.DeletedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}
