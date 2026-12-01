using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.BackgroundJobs;
using TutorMatch.Infrastructure.Shared.Modules;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Classroom.Application;
using TutorMatch.Modules.Classroom.Contracts;
using TutorMatch.Modules.Classroom.Infrastructure;

namespace TutorMatch.Modules.Classroom;

/// <summary>
/// Module Classroom — Lớp học, học thử, lịch học, lịch bù (UC06, FR-TRIAL, FR-SCHEDULE).
/// Đây là type public DUY NHẤT của module; mọi class khác để internal.
/// </summary>
public sealed class ClassroomModule : IModule
{
    public const string ModuleName = "Classroom";
    public const string SchemaName = "classroom";

    public string Name => ModuleName;

    public string Schema => SchemaName;

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddApplicationFromAssembly(typeof(ClassroomModule).Assembly);

        services.AddModuleDbContext<ClassroomDbContext>(configuration, SchemaName);
        services.AddScoped<IClassroomUnitOfWork>(sp => sp.GetRequiredService<ClassroomDbContext>());
        services.AddScoped<IClassRepository, ClassRepository>();
        services.AddScoped<IClassroomReadService, ClassroomReadService>();

        // Job định kỳ: nhắc lịch học trước 1 ngày / 30 phút (FR-SCHEDULE-02)
        services.AddRecurringJob<SessionReminderJob>();

        // Contract công khai cho module khác
        services.AddScoped<IClassroomModuleApi, ClassroomModuleApi>();
    }

    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.MigrateDbContextAsync<ClassroomDbContext>(cancellationToken);
}
