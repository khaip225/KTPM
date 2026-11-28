using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Identity.Application;
using TutorMatch.Modules.Identity.Domain;

namespace TutorMatch.Modules.Identity.Infrastructure;

internal sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options)
    : ModuleDbContext(options), IIdentityUnitOfWork
{
    protected override string Schema => IdentityModule.SchemaName;

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<OtpCode> OtpCodes => Set<OtpCode>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
}

internal sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("accounts");
        builder.Property(a => a.Email).HasMaxLength(255).IsRequired();
        builder.Property(a => a.Phone).HasMaxLength(20).IsRequired();
        builder.Property(a => a.PasswordHash).HasMaxLength(255).IsRequired();
        builder.HasIndex(a => a.Email).IsUnique().HasFilter("[deleted_at] IS NULL");
        builder.HasIndex(a => a.Phone).IsUnique().HasFilter("[deleted_at] IS NULL");
    }
}

internal sealed class OtpCodeConfiguration : IEntityTypeConfiguration<OtpCode>
{
    public void Configure(EntityTypeBuilder<OtpCode> builder)
    {
        builder.ToTable("otp_codes");
        builder.Property(o => o.CodeHash).HasMaxLength(128).IsRequired();
        builder.HasIndex(o => new { o.AccountId, o.Purpose, o.CreatedAt });
        builder.HasOne<Account>().WithMany().HasForeignKey(o => o.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_tokens");
        builder.Property(r => r.TokenHash).HasMaxLength(128).IsRequired();
        builder.Property(r => r.ReplacedByTokenHash).HasMaxLength(128);
        builder.HasIndex(r => r.TokenHash).IsUnique();
        builder.HasIndex(r => new { r.AccountId, r.RevokedAt });
        builder.HasOne<Account>().WithMany().HasForeignKey(r => r.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}

// ---------------- Repositories ----------------
internal sealed class AccountRepository(IdentityDbContext context)
    : EfRepository<Account, IdentityDbContext>(context), IAccountRepository
{
    public Task<Account?> GetByEmailAsync(string email, CancellationToken cancellationToken) =>
        Set.FirstOrDefaultAsync(a => a.Email == email, cancellationToken);

    public Task<Account?> GetByIdentifierAsync(string identifier, CancellationToken cancellationToken)
    {
        var email = Account.NormalizeEmail(identifier);
        return Set.FirstOrDefaultAsync(a => a.Email == email || a.Phone == identifier, cancellationToken);
    }

    public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken) =>
        Set.AnyAsync(a => a.Email == email, cancellationToken);

    public Task<bool> PhoneExistsAsync(string phone, CancellationToken cancellationToken) =>
        Set.AnyAsync(a => a.Phone == phone, cancellationToken);
}

internal sealed class OtpCodeRepository(IdentityDbContext context)
    : EfRepository<OtpCode, IdentityDbContext>(context), IOtpCodeRepository
{
    public Task<OtpCode?> GetLatestAsync(long accountId, OtpPurpose purpose, CancellationToken cancellationToken) =>
        Set.Where(o => o.AccountId == accountId && o.Purpose == purpose)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<OtpCode>> GetUsableAsync(
        long accountId, OtpPurpose purpose, DateTime now, CancellationToken cancellationToken) =>
        await Set.Where(o => o.AccountId == accountId && o.Purpose == purpose && o.ConsumedAt == null && o.ExpiresAt > now)
            .ToListAsync(cancellationToken);
}

internal sealed class RefreshTokenRepository(IdentityDbContext context)
    : EfRepository<RefreshToken, IdentityDbContext>(context), IRefreshTokenRepository
{
    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        Set.FirstOrDefaultAsync(r => r.TokenHash == tokenHash, cancellationToken);

    public async Task<IReadOnlyList<RefreshToken>> GetActiveForAccountAsync(
        long accountId, DateTime now, CancellationToken cancellationToken) =>
        await Set.Where(r => r.AccountId == accountId && r.RevokedAt == null && r.ExpiresAt > now)
            .ToListAsync(cancellationToken);
}
