using System.Reflection;
using NetArchTest.Rules;
using TutorMatch.Api;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Infrastructure.Shared.Modules;
using TutorMatch.SharedKernel.Primitives;

namespace TutorMatch.ArchitectureTests;

/// <summary>
/// Dependency Rule của Clean Architecture: phụ thuộc chỉ hướng vào trong
/// (Api → Infrastructure → Application → Domain), không bao giờ ngược lại.
/// </summary>
public class LayerDependencyTests
{
    private static readonly Assembly SharedKernel = typeof(Entity).Assembly;
    private static readonly Assembly ApplicationAbstractions = typeof(ISender).Assembly;
    private static readonly Assembly InfrastructureShared = typeof(IModule).Assembly;

    public static TheoryData<string> ModuleNames => ModuleBoundaryTests.ModuleNames;

    [Fact]
    public void SharedKernel_DependsOnNothing()
    {
        var result = Types.InAssembly(SharedKernel).ShouldNot().HaveDependencyOnAny(
            "TutorMatch.Application", "TutorMatch.Infrastructure", "TutorMatch.Modules", "TutorMatch.Api",
            "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Microsoft.Extensions").GetResult();

        result.IsSuccessful.ShouldBeTrue(ModuleBoundaryTests.Describe(result));
    }

    [Fact]
    public void ApplicationAbstractions_DoNotDependOn_InfrastructureOrWeb()
    {
        var result = Types.InAssembly(ApplicationAbstractions).ShouldNot().HaveDependencyOnAny(
            "TutorMatch.Infrastructure", "TutorMatch.Modules", "TutorMatch.Api",
            "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore").GetResult();

        result.IsSuccessful.ShouldBeTrue(ModuleBoundaryTests.Describe(result));
    }

    [Fact]
    public void InfrastructureShared_DoesNotDependOn_Modules()
    {
        var result = Types.InAssembly(InfrastructureShared).ShouldNot()
            .HaveDependencyOnAny("TutorMatch.Modules", "TutorMatch.Api").GetResult();

        result.IsSuccessful.ShouldBeTrue(ModuleBoundaryTests.Describe(result));
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void ModuleDomain_DoesNotDependOn_OuterLayersOrFrameworks(string name)
    {
        var prefix = $"TutorMatch.Modules.{name}";
        var result = Types.InAssembly(ModuleAssembly(name))
            .That().ResideInNamespace($"{prefix}.Domain")
            .ShouldNot().HaveDependencyOnAny(
                $"{prefix}.Application", $"{prefix}.Infrastructure", $"{prefix}.Api",
                "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(ModuleBoundaryTests.Describe(result));
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void ModuleApplication_DoesNotDependOn_InfrastructureOrApi(string name)
    {
        var prefix = $"TutorMatch.Modules.{name}";
        var result = Types.InAssembly(ModuleAssembly(name))
            .That().ResideInNamespace($"{prefix}.Application")
            .ShouldNot().HaveDependencyOnAny(
                $"{prefix}.Infrastructure", $"{prefix}.Api", "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(ModuleBoundaryTests.Describe(result));
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void ModuleControllers_LiveInApiLayer(string name)
    {
        var prefix = $"TutorMatch.Modules.{name}";
        var result = Types.InAssembly(ModuleAssembly(name))
            .That().HaveNameEndingWith("Controller")
            .Should().ResideInNamespace($"{prefix}.Api")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(ModuleBoundaryTests.Describe(result));
    }

    private static Assembly ModuleAssembly(string name) =>
        ModuleCatalog.All.Single(m => m.Name == name).GetType().Assembly;
}
