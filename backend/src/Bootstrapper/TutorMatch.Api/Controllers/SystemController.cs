using Microsoft.AspNetCore.Mvc;
using TutorMatch.Infrastructure.Shared.Modules;

namespace TutorMatch.Api.Controllers;

/// <summary>Thông tin hệ thống — dùng để FE/kiểm thử xác nhận host đã nạp đủ module.</summary>
[ApiController]
[Route("api/v1/system")]
[Tags("System")]
public sealed class SystemController(IReadOnlyList<IModule> modules, IHostEnvironment environment) : ControllerBase
{
    [HttpGet("info")]
    [ProducesResponseType<SystemInfoResponse>(StatusCodes.Status200OK)]
    public ActionResult<SystemInfoResponse> GetInfo() => new SystemInfoResponse(
        Name: "TutorMatch API",
        Version: typeof(SystemController).Assembly.GetName().Version?.ToString() ?? "1.0.0",
        Environment: environment.EnvironmentName,
        Architecture: "Modular Monolith",
        Modules: modules.Select(m => new ModuleInfo(m.Name, m.Schema)).ToList());
}

public sealed record SystemInfoResponse(
    string Name, string Version, string Environment, string Architecture, IReadOnlyList<ModuleInfo> Modules);

public sealed record ModuleInfo(string Name, string Schema);
