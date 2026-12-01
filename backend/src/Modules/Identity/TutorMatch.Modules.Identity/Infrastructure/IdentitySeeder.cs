using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TutorMatch.Modules.Identity.Application;
using TutorMatch.Modules.Identity.Domain;

namespace TutorMatch.Modules.Identity.Infrastructure;

/// <summary>
/// Tạo tài khoản demo (chỉ khi bật Seed:DemoAccounts). Đi qua domain (Account.CreateByAdmin) nên
/// event AccountRegistered vẫn được phát → module Profiles tự tạo hồ sơ tương ứng.
/// </summary>
internal sealed class IdentitySeeder(
    IdentityDbContext db, IPasswordHasher passwordHasher, IConfiguration configuration, ILogger<IdentitySeeder> logger)
{
    private static readonly (string Email, string Phone, AccountRole Role, string FullName, string Password)[] DemoAccounts =
    [
        ("admin@tutormatch.vn", "0900000001", AccountRole.Admin, "Hồ Anh Tuấn", "Admin@123"),
        ("tutor@tutormatch.vn", "0900000002", AccountRole.Tutor, "Trần Minh Khoa", "Tutor@123"),
        ("student@tutormatch.vn", "0900000003", AccountRole.Student, "Nguyễn Minh Anh", "Student@123"),
        // Gia sư mẫu cho trang tìm kiếm (hồ sơ chi tiết do ProfilesSeeder điền)
        ("tutor2@tutormatch.vn", "0900000012", AccountRole.Tutor, "Lê Thị Hồng Nhung", "Tutor@123"),
        ("tutor3@tutormatch.vn", "0900000013", AccountRole.Tutor, "Phạm Quốc Bảo", "Tutor@123"),
        ("tutor4@tutormatch.vn", "0900000014", AccountRole.Tutor, "Nguyễn Thanh Tâm", "Tutor@123"),
        ("tutor5@tutormatch.vn", "0900000015", AccountRole.Tutor, "Võ Minh Đức", "Tutor@123"),
        ("tutor6@tutormatch.vn", "0900000016", AccountRole.Tutor, "Trần Ngọc Ánh", "Tutor@123"),
        ("tutor7@tutormatch.vn", "0900000017", AccountRole.Tutor, "Hoàng Gia Huy", "Tutor@123"),
    ];

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (!configuration.GetValue("Seed:DemoAccounts", false)) return;

        foreach (var (email, phone, role, fullName, password) in DemoAccounts)
        {
            if (await db.Accounts.IgnoreQueryFilters().AnyAsync(a => a.Email == email, cancellationToken)) continue;

            db.Accounts.Add(Account.CreateByAdmin(email, phone, passwordHasher.Hash(password), role, fullName));
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Seed tài khoản demo {Email} ({Role})", email, role);
        }
    }
}
