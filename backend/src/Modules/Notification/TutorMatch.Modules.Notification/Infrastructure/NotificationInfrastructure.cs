using System.Net;
using System.Net.Mail;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Identity.Contracts;
using TutorMatch.Modules.Notification.Contracts;
using TutorMatch.Modules.Notification.Domain;

namespace TutorMatch.Modules.Notification.Infrastructure;

internal sealed class NotificationDbContext(DbContextOptions<NotificationDbContext> options) : ModuleDbContext(options)
{
    protected override string Schema => NotificationModule.SchemaName;

    public DbSet<UserNotification> Notifications => Set<UserNotification>();

    public DbSet<NotificationCampaign> Campaigns => Set<NotificationCampaign>();
}

internal sealed class UserNotificationConfiguration : IEntityTypeConfiguration<UserNotification>
{
    public void Configure(EntityTypeBuilder<UserNotification> builder)
    {
        builder.ToTable("notifications");
        builder.Property(n => n.Title).HasMaxLength(255).IsRequired();
        builder.Property(n => n.Content).HasMaxLength(2000).IsRequired();
        builder.Property(n => n.Type).HasMaxLength(20).IsRequired();
        builder.Property(n => n.Link).HasMaxLength(100);
        builder.HasIndex(n => new { n.ReceiverUserId, n.IsRead, n.CreatedAt });
        builder.HasIndex(n => n.CampaignId);
    }
}

internal sealed class NotificationCampaignConfiguration : IEntityTypeConfiguration<NotificationCampaign>
{
    public void Configure(EntityTypeBuilder<NotificationCampaign> builder)
    {
        builder.ToTable("notification_campaigns");
        builder.Property(c => c.Title).HasMaxLength(255).IsRequired();
        builder.Property(c => c.Content).HasMaxLength(2000).IsRequired();
    }
}

/// <summary>Hub realtime: FE kết nối tới /hubs/notifications để nhận thông báo tức thì (NFR &lt; 5 giây).</summary>
[Authorize]
internal sealed class NotificationHub : Hub;

internal sealed record NotificationDto(
    long Id, string Title, string Content, string Type, string? Link, bool IsRead, DateTime CreatedAt);

// ============================ Strategy: kênh gửi ============================
internal interface INotificationChannel
{
    string Name { get; }

    Task DeliverAsync(IReadOnlyList<UserNotification> notifications, CancellationToken cancellationToken);
}

/// <summary>Trong ứng dụng: đã lưu DB, chỉ cần đẩy realtime qua SignalR tới đúng người nhận.</summary>
internal sealed class InAppChannel(IHubContext<NotificationHub> hub) : INotificationChannel
{
    public string Name => "InApp";

    public async Task DeliverAsync(IReadOnlyList<UserNotification> notifications, CancellationToken cancellationToken)
    {
        foreach (var n in notifications)
        {
            await hub.Clients.User(n.ReceiverUserId.ToString()).SendAsync(
                "notification", new NotificationDto(n.Id, n.Title, n.Content, n.Type, n.Link, n.IsRead, n.CreatedAt), cancellationToken);
        }
    }
}

/// <summary>Email (FR-NOTI-01). Chỉ gửi khi cấu hình Smtp:Host; không thì ghi log (môi trường dev).</summary>
internal sealed class EmailChannel(IConfiguration configuration, IIdentityModuleApi identity, ILogger<EmailChannel> logger) : INotificationChannel
{
    public string Name => "Email";

    public async Task DeliverAsync(IReadOnlyList<UserNotification> notifications, CancellationToken cancellationToken)
    {
        var host = configuration["Smtp:Host"];
        foreach (var n in notifications)
        {
            var account = await identity.GetAccountAsync(n.ReceiverUserId, cancellationToken);
            if (account is null) continue;

            if (string.IsNullOrWhiteSpace(host))
            {
                logger.LogInformation("[Email giả lập] Tới {Email}: {Title}", account.Email, n.Title);
                continue;
            }

            try
            {
                using var client = new SmtpClient(host, configuration.GetValue("Smtp:Port", 587))
                {
                    EnableSsl = configuration.GetValue("Smtp:EnableSsl", true),
                    Credentials = new NetworkCredential(configuration["Smtp:UserName"], configuration["Smtp:Password"]),
                };
                using var mail = new MailMessage(configuration["Smtp:From"] ?? "no-reply@tutormatch.vn", account.Email, $"TutorMatch - {n.Title}", n.Content);
                await client.SendMailAsync(mail, cancellationToken);
            }
            catch (Exception ex) when (ex is SmtpException or InvalidOperationException or FormatException)
            {
                logger.LogWarning(ex, "Gửi email thông báo thất bại cho {Email}", account.Email);
            }
        }
    }
}

/// <summary>Factory: chọn tập kênh gửi theo loại thông báo.</summary>
internal sealed class NotificationChannelFactory(IEnumerable<INotificationChannel> channels)
{
    private static readonly HashSet<string> EmailTypes =
        [NotificationTypes.Payment, NotificationTypes.Commission, NotificationTypes.Kyc, NotificationTypes.Ticket];

    public IEnumerable<INotificationChannel> For(string type) =>
        channels.Where(c => c.Name == "InApp" || (c.Name == "Email" && EmailTypes.Contains(type)));
}

/// <summary>Điểm gửi thông báo duy nhất: lưu DB rồi phát qua các kênh phù hợp.</summary>
internal sealed class NotificationDispatcher(NotificationDbContext db, NotificationChannelFactory factory, IDateTimeProvider clock)
    : INotificationModuleApi
{
    public Task NotifyAsync(NotificationRequest request, CancellationToken cancellationToken = default) =>
        SendAsync(request, campaignId: null, cancellationToken);

    public async Task<int> SendAsync(NotificationRequest request, long? campaignId, CancellationToken cancellationToken)
    {
        var recipients = request.RecipientUserIds.Distinct().ToList();
        if (recipients.Count == 0) return 0;

        var now = clock.UtcNow;
        var notifications = recipients
            .Select(id => UserNotification.Create(id, request.Title, request.Content, request.Type, request.Link, request.SenderUserId, campaignId, now))
            .ToList();
        db.Notifications.AddRange(notifications);
        await db.SaveChangesAsync(cancellationToken);

        foreach (var channel in factory.For(request.Type))
            await channel.DeliverAsync(notifications, cancellationToken);

        return notifications.Count;
    }
}
