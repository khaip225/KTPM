using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TutorMatch.IntegrationTests;

/// <summary>Khởi động toàn bộ host trong bộ nhớ và gọi thử các endpoint nền tảng.</summary>
public class ApiSmokeTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_Liveness_ReturnsHealthy()
    {
        var response = await _client.GetAsync("/health");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe("Healthy");
    }

    [Fact]
    public async Task SystemInfo_ListsAllTwelveModules()
    {
        var info = await _client.GetFromJsonAsync<SystemInfoDto>("/api/v1/system/info");

        info.ShouldNotBeNull();
        info.Architecture.ShouldBe("Modular Monolith");
        info.Modules.Count.ShouldBe(12);
        info.Modules.Select(m => m.Schema).ShouldContain("matching");
    }

    [Fact]
    public async Task OpenApiDocument_IsServed_InDevelopment()
    {
        var response = await _client.GetAsync("/openapi/v1.json");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("TutorMatch API");
    }

    [Fact]
    public async Task UnknownRoute_Returns404()
    {
        var response = await _client.GetAsync("/api/v1/does-not-exist");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private sealed record SystemInfoDto(string Name, string Version, string Environment, string Architecture, List<ModuleDto> Modules);

    private sealed record ModuleDto(string Name, string Schema);
}
