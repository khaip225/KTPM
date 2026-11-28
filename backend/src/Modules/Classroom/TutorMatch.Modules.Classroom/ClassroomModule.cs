using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions;
using TutorMatch.Infrastructure.Shared.Modules;

namespace TutorMatch.Modules.Classroom;

/// <summary>
/// Module Classroom — Lớp học, học thử, lịch học, lịch bù, điểm danh (UC06, FR-TRIAL, FR-SCHEDULE).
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
        // Handlers, validators, domain event handlers trong module.
        services.AddApplicationFromAssembly(typeof(ClassroomModule).Assembly);

        // TODO (khi module có dữ liệu):
        // services.AddModuleDbContext<ClassroomDbContext>(configuration, SchemaName);
        // services.AddScoped<IClassroomModuleApi, ClassroomModuleApi>();
    }
}
