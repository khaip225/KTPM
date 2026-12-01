using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Profiles.Contracts;
using TutorMatch.Modules.Support.Contracts;
using TutorMatch.Modules.Support.Domain;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Modules.Support.Infrastructure;

internal sealed class SupportDbContext(DbContextOptions<SupportDbContext> options) : ModuleDbContext(options)
{
    protected override string Schema => SupportModule.SchemaName;

    public DbSet<SupportTicket> Tickets => Set<SupportTicket>();
}

internal sealed class SupportTicketConfiguration : IEntityTypeConfiguration<SupportTicket>
{
    public void Configure(EntityTypeBuilder<SupportTicket> builder)
    {
        builder.ToTable("tickets");
        builder.Property(t => t.Title).HasMaxLength(255).IsRequired();
        builder.Property(t => t.Category).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Priority).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(t => new { t.Status, t.LastActivityAt });
        builder.HasIndex(t => t.OwnerUserId);
        builder.HasMany(t => t.Messages).WithOne().HasForeignKey(m => m.TicketId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(t => t.Messages).AutoInclude();
    }
}

internal sealed class TicketMessageConfiguration : IEntityTypeConfiguration<TicketMessage>
{
    public void Configure(EntityTypeBuilder<TicketMessage> builder)
    {
        builder.ToTable("ticket_messages");
        builder.Property(m => m.Content).HasMaxLength(4000);
        builder.Property(m => m.AttachmentUrl).HasMaxLength(500);
        builder.Property(m => m.AttachmentName).HasMaxLength(255);
    }
}

internal sealed class SupportModuleApi(SupportDbContext db) : ISupportModuleApi
{
    public Task<int> CountOpenTicketsAsync(CancellationToken cancellationToken = default) =>
        db.Tickets.CountAsync(t => t.Status == TicketStatus.Open || t.Status == TicketStatus.InProgress, cancellationToken);
}

// ================================ DTO ================================
internal sealed record TicketMessageDto(
    long Id, long SenderUserId, string SenderName, bool FromAdmin, string? Content, string? AttachmentUrl, string? AttachmentName, DateTime CreatedAt);

internal sealed record TicketDto(
    long Id, long OwnerUserId, string OwnerName, string OwnerRole, string Title, string Category, string Priority, string Status,
    DateTime CreatedAt, DateTime LastActivityAt, int MessageCount, string? LastMessage, IReadOnlyList<TicketMessageDto>? Messages);

internal sealed class TicketMapper(IProfilesModuleApi profiles)
{
    public async Task<IReadOnlyList<TicketDto>> MapAsync(IReadOnlyList<SupportTicket> tickets, bool withMessages, CancellationToken ct)
    {
        var ids = tickets.SelectMany(t => t.Messages.Select(m => m.SenderUserId).Append(t.OwnerUserId)).Distinct().ToList();
        var users = await profiles.GetUsersAsync(ids, ct);
        string Name(long id) => users.TryGetValue(id, out var u) ? u.FullName : $"#{id}";

        return tickets.Select(t =>
        {
            var ordered = t.Messages.OrderBy(m => m.CreatedAt).ToList();
            return new TicketDto(
                t.Id, t.OwnerUserId, Name(t.OwnerUserId), users.GetValueOrDefault(t.OwnerUserId)?.Role ?? "", t.Title, t.Category.ToString(),
                t.Priority.ToString(), t.Status.ToString(), t.CreatedAt, t.LastActivityAt, ordered.Count, ordered.LastOrDefault()?.Content,
                withMessages
                    ? ordered.Select(m => new TicketMessageDto(m.Id, m.SenderUserId, m.FromAdmin ? "Quản trị viên" : Name(m.SenderUserId), m.FromAdmin,
                        m.Content, m.AttachmentUrl, m.AttachmentName, m.CreatedAt)).ToList()
                    : null);
        }).ToList();
    }
}

// ================================ Người dùng ================================
internal sealed record GetMyTicketsQuery : IQuery<IReadOnlyList<TicketDto>>;

internal sealed class GetMyTicketsHandler(SupportDbContext db, ICurrentUser currentUser, TicketMapper mapper)
    : IQueryHandler<GetMyTicketsQuery, IReadOnlyList<TicketDto>>
{
    public async Task<Result<IReadOnlyList<TicketDto>>> Handle(GetMyTicketsQuery q, CancellationToken cancellationToken)
    {
        var me = currentUser.UserId!.Value;
        var tickets = await db.Tickets.AsNoTracking().Where(t => t.OwnerUserId == me).OrderByDescending(t => t.LastActivityAt)
            .ToListAsync(cancellationToken);
        return Result.Success(await mapper.MapAsync(tickets, false, cancellationToken));
    }
}

internal sealed record GetTicketQuery(long TicketId) : IQuery<TicketDto>;

internal sealed class GetTicketHandler(SupportDbContext db, ICurrentUser currentUser, TicketMapper mapper) : IQueryHandler<GetTicketQuery, TicketDto>
{
    public async Task<Result<TicketDto>> Handle(GetTicketQuery q, CancellationToken cancellationToken)
    {
        var ticket = await db.Tickets.AsNoTracking().FirstOrDefaultAsync(t => t.Id == q.TicketId, cancellationToken);
        if (ticket is null || (!currentUser.IsInRole(Roles.Admin) && ticket.OwnerUserId != currentUser.UserId)) return TicketErrors.NotFound;
        return (await mapper.MapAsync([ticket], true, cancellationToken))[0];
    }
}

internal sealed record CreateTicketCommand(string Title, string Category, string Content, FileUpload? File) : ICommand<TicketDto>;

internal sealed class CreateTicketValidator : AbstractValidator<CreateTicketCommand>
{
    public CreateTicketValidator()
    {
        RuleFor(c => c.Title).NotEmpty().WithMessage("Nhập tiêu đề.").MaximumLength(255);
        RuleFor(c => c.Content).NotEmpty().WithMessage("Mô tả vấn đề bạn gặp phải.").MaximumLength(4000);
        RuleFor(c => c.Category).IsEnumName(typeof(TicketCategory), caseSensitive: false)
            .WithMessage("Loại yêu cầu: Account, Class, Payment, Report, Technical hoặc Other.");
    }
}

internal sealed class CreateTicketHandler(
    SupportDbContext db, ICurrentUser currentUser, IFileStorage storage, TicketMapper mapper, IDateTimeProvider clock)
    : ICommandHandler<CreateTicketCommand, TicketDto>
{
    public async Task<Result<TicketDto>> Handle(CreateTicketCommand c, CancellationToken cancellationToken)
    {
        var attachment = await TicketFiles.SaveAsync(storage, c.File, cancellationToken);
        if (attachment.IsFailure) return attachment.Error;

        var ticket = SupportTicket.Open(currentUser.UserId!.Value, c.Title, Enum.Parse<TicketCategory>(c.Category, true), c.Content,
            attachment.Value, clock.UtcNow);
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync(cancellationToken);
        return (await mapper.MapAsync([ticket], true, cancellationToken))[0];
    }
}

internal static class TicketFiles
{
    public static async Task<Result<TicketAttachment?>> SaveAsync(IFileStorage storage, FileUpload? file, CancellationToken ct)
    {
        if (file is null) return Result.Success<TicketAttachment?>(null);
        if (!FileRules.DocumentContentTypes.Contains(file.ContentType) || file.Length > FileRules.MaxDocumentBytes)
            return Error.Validation("Ticket.BadFile", "Chỉ đính kèm ảnh (jpg/png/webp) hoặc PDF, tối đa 10MB.");
        var stored = await storage.SaveAsync(file, "support", ct);
        return Result.Success<TicketAttachment?>(new TicketAttachment(stored.Url, stored.FileName));
    }
}

internal sealed record ReplyTicketCommand(long TicketId, string? Content, FileUpload? File) : ICommand<TicketDto>;

internal sealed class ReplyTicketValidator : AbstractValidator<ReplyTicketCommand>
{
    public ReplyTicketValidator()
    {
        RuleFor(c => c.Content).MaximumLength(4000);
        RuleFor(c => c).Must(c => !string.IsNullOrWhiteSpace(c.Content) || c.File is not null).WithMessage("Nhập nội dung hoặc đính kèm tệp.");
    }
}

/// <summary>Người gửi hoặc admin trả lời trong ticket. Admin trả lời → báo người gửi (FR-TICKET-04).</summary>
internal sealed class ReplyTicketHandler(
    SupportDbContext db, ICurrentUser currentUser, IFileStorage storage, TicketMapper mapper, IEventBus eventBus, IDateTimeProvider clock)
    : ICommandHandler<ReplyTicketCommand, TicketDto>
{
    public async Task<Result<TicketDto>> Handle(ReplyTicketCommand c, CancellationToken cancellationToken)
    {
        var isAdmin = currentUser.IsInRole(Roles.Admin);
        var ticket = await db.Tickets.FirstOrDefaultAsync(t => t.Id == c.TicketId, cancellationToken);
        if (ticket is null || (!isAdmin && ticket.OwnerUserId != currentUser.UserId)) return TicketErrors.NotFound;

        var attachment = await TicketFiles.SaveAsync(storage, c.File, cancellationToken);
        if (attachment.IsFailure) return attachment.Error;

        var added = ticket.AddMessage(currentUser.UserId!.Value, isAdmin, c.Content, attachment.Value, clock.UtcNow);
        if (added.IsFailure) return added.Error;
        await db.SaveChangesAsync(cancellationToken);

        if (isAdmin)
            await eventBus.PublishAsync(new TicketUpdatedIntegrationEvent(ticket.Id, ticket.OwnerUserId, ticket.Title, ticket.Status.ToString(),
                c.Content ?? "[Tệp đính kèm]"), cancellationToken);
        return (await mapper.MapAsync([ticket], true, cancellationToken))[0];
    }
}

internal sealed record CloseTicketCommand(long TicketId) : ICommand;

internal sealed class CloseTicketHandler(SupportDbContext db, ICurrentUser currentUser, IDateTimeProvider clock) : ICommandHandler<CloseTicketCommand>
{
    public async Task<Result> Handle(CloseTicketCommand c, CancellationToken cancellationToken)
    {
        var ticket = await db.Tickets.FirstOrDefaultAsync(t => t.Id == c.TicketId && t.OwnerUserId == currentUser.UserId, cancellationToken);
        if (ticket is null) return TicketErrors.NotFound;
        ticket.CloseByOwner(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ================================ Admin ================================
internal sealed record AdminListTicketsQuery(string? Status, string? Priority, string? Category) : IQuery<IReadOnlyList<TicketDto>>;

internal sealed class AdminListTicketsHandler(SupportDbContext db, TicketMapper mapper) : IQueryHandler<AdminListTicketsQuery, IReadOnlyList<TicketDto>>
{
    public async Task<Result<IReadOnlyList<TicketDto>>> Handle(AdminListTicketsQuery q, CancellationToken cancellationToken)
    {
        var query = db.Tickets.AsNoTracking();
        if (Enum.TryParse<TicketStatus>(q.Status, true, out var status)) query = query.Where(t => t.Status == status);
        if (Enum.TryParse<TicketPriority>(q.Priority, true, out var priority)) query = query.Where(t => t.Priority == priority);
        if (Enum.TryParse<TicketCategory>(q.Category, true, out var category)) query = query.Where(t => t.Category == category);

        var tickets = await query.OrderByDescending(t => t.LastActivityAt).Take(300).ToListAsync(cancellationToken);
        // Ưu tiên khẩn cấp lên đầu, sau đó mới theo hoạt động gần nhất.
        tickets = tickets.OrderByDescending(t => t.Status is TicketStatus.Open or TicketStatus.InProgress)
            .ThenByDescending(t => t.Priority).ThenByDescending(t => t.LastActivityAt).ToList();
        return Result.Success(await mapper.MapAsync(tickets, false, cancellationToken));
    }
}

internal sealed record UpdateTicketCommand(long TicketId, string? Status, string? Priority) : ICommand;

internal sealed class UpdateTicketValidator : AbstractValidator<UpdateTicketCommand>
{
    public UpdateTicketValidator()
    {
        RuleFor(c => c.Status).IsEnumName(typeof(TicketStatus), caseSensitive: false).When(c => c.Status is not null)
            .WithMessage("Trạng thái: Open, InProgress, Resolved, Closed.");
        RuleFor(c => c.Priority).IsEnumName(typeof(TicketPriority), caseSensitive: false).When(c => c.Priority is not null)
            .WithMessage("Mức ưu tiên: Low, Normal, High, Urgent.");
    }
}

internal sealed class UpdateTicketHandler(SupportDbContext db, ICurrentUser currentUser, IEventBus eventBus, IDateTimeProvider clock)
    : ICommandHandler<UpdateTicketCommand>
{
    public async Task<Result> Handle(UpdateTicketCommand c, CancellationToken cancellationToken)
    {
        var ticket = await db.Tickets.FirstOrDefaultAsync(t => t.Id == c.TicketId, cancellationToken);
        if (ticket is null) return TicketErrors.NotFound;

        var oldStatus = ticket.Status;
        ticket.Update(
            c.Status is null ? null : Enum.Parse<TicketStatus>(c.Status, true),
            c.Priority is null ? null : Enum.Parse<TicketPriority>(c.Priority, true),
            currentUser.UserId!.Value, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        if (ticket.Status != oldStatus)
            await eventBus.PublishAsync(new TicketUpdatedIntegrationEvent(ticket.Id, ticket.OwnerUserId, ticket.Title, ticket.Status.ToString(), null),
                cancellationToken);
        return Result.Success();
    }
}
