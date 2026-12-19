using EveryPOV.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EveryPOV.Infrastructure.Persistence;

public sealed class EveryPovDbContext(DbContextOptions<EveryPovDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<GoogleDriveConnection> GoogleDriveConnections => Set<GoogleDriveConnection>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<EventPermissions> EventPermissions => Set<EventPermissions>();
    public DbSet<GuestSession> GuestSessions => Set<GuestSession>();
    public DbSet<Participant> Participants => Set<Participant>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<Photo> Photos => Set<Photo>();
    public DbSet<PhotoProcessingJob> PhotoProcessingJobs => Set<PhotoProcessingJob>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<EventAccessLog> EventAccessLogs => Set<EventAccessLog>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(e =>
        {
            e.Property(x => x.DisplayName).HasMaxLength(120);
            e.Property(x => x.AccountStatus).HasConversion<string>().HasMaxLength(32);
        });

        builder.Entity<GoogleDriveConnection>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.GoogleAccountEmail).HasMaxLength(320).IsRequired();
            e.Property(x => x.GoogleSubjectId).HasMaxLength(128);
            e.Property(x => x.EncryptedRefreshToken).IsRequired();
            e.Property(x => x.RootFolderId).HasMaxLength(256);
            e.Property(x => x.Scopes).HasMaxLength(512);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.HasIndex(x => x.UserId);
            e.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Event>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.TimeZoneId).HasMaxLength(64).IsRequired();
            e.Property(x => x.Location).HasMaxLength(300);
            e.Property(x => x.AccessCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.DriveFolderId).HasMaxLength(256);
            e.Property(x => x.StorageProvider).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Visibility).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.HasIndex(x => x.AccessCode).IsUnique();
            e.HasIndex(x => new { x.OwnerId, x.Status });
            e.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => x.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.StorageConnection)
                .WithMany(c => c.Events)
                .HasForeignKey(x => x.StorageConnectionId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<EventPermissions>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.EventId).IsUnique();
            e.HasOne(x => x.Event)
                .WithOne(ev => ev.Permissions)
                .HasForeignKey<EventPermissions>(x => x.EventId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<GuestSession>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(120);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.EventId, x.ExpiresAt });
            e.HasOne(x => x.Event)
                .WithMany(ev => ev.GuestSessions)
                .HasForeignKey(x => x.EventId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Participant>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.DisplayName).HasMaxLength(120);
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.HasIndex(x => x.EventId);
            e.HasIndex(x => x.UserId);
            e.HasOne(x => x.Event)
                .WithMany(ev => ev.Participants)
                .HasForeignKey(x => x.EventId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.GuestSession)
                .WithOne(gs => gs.Participant)
                .HasForeignKey<Participant>(x => x.GuestSessionId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Invitation>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.EventId, x.Status });
            e.HasOne(x => x.Event)
                .WithMany(ev => ev.Invitations)
                .HasForeignKey(x => x.EventId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Photo>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.IdempotencyKey).HasMaxLength(128);
            e.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
            e.Property(x => x.StorageProvider).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.DriveFileId).HasMaxLength(256);
            e.Property(x => x.StorageKey).HasMaxLength(512);
            e.Property(x => x.ThumbnailKey).HasMaxLength(512);
            e.Property(x => x.ContentType).HasMaxLength(128).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.StatusReason).HasMaxLength(500);
            e.HasIndex(x => new { x.EventId, x.Status, x.UploadedAt, x.Id });
            e.HasIndex(x => x.ParticipantId);
            e.HasIndex(x => new { x.EventId, x.IdempotencyKey })
                .IsUnique()
                .HasFilter("\"IdempotencyKey\" IS NOT NULL");
            e.HasOne(x => x.Event)
                .WithMany(ev => ev.Photos)
                .HasForeignKey(x => x.EventId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Participant)
                .WithMany(p => p.Photos)
                .HasForeignKey(x => x.ParticipantId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<PhotoProcessingJob>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.JobType).HasConversion<string>().HasMaxLength(48);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.LastError).HasMaxLength(1000);
            e.HasIndex(x => new { x.Status, x.NextAttemptAt });
            e.HasOne(x => x.Photo)
                .WithMany(p => p.ProcessingJobs)
                .HasForeignKey(x => x.PhotoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Report>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Reason).HasMaxLength(120).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.ResolutionNote).HasMaxLength(1000);
            e.HasIndex(x => new { x.EventId, x.Status });
            e.HasOne(x => x.Event)
                .WithMany(ev => ev.Reports)
                .HasForeignKey(x => x.EventId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Photo)
                .WithMany(p => p.Reports)
                .HasForeignKey(x => x.PhotoId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<AuditLog>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Action).HasMaxLength(120).IsRequired();
            e.Property(x => x.TargetType).HasMaxLength(80).IsRequired();
            e.Property(x => x.TargetId).HasMaxLength(128);
            e.HasIndex(x => new { x.EventId, x.Timestamp });
        });

        builder.Entity<EventAccessLog>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Action).HasMaxLength(120).IsRequired();
            e.HasIndex(x => new { x.EventId, x.Timestamp });
        });

        builder.Entity<Notification>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Type).HasMaxLength(80).IsRequired();
            e.Property(x => x.PayloadReference).HasMaxLength(500).IsRequired();
            e.HasIndex(x => new { x.UserId, x.ReadAt });
        });
    }
}
