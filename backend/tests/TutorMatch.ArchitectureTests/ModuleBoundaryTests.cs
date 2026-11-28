using System.Reflection;
using NetArchTest.Rules;
using TutorMatch.Api;
using TutorMatch.Infrastructure.Shared.Modules;

namespace TutorMatch.ArchitectureTests;

/// <summary>
/// "Fitness functions" cho Modular Monolith: tự động kiểm tra ranh giới module mỗi lần chạy test,
/// để kiến trúc không bị phá vỡ khi code vội.
/// </summary>
public class ModuleBoundaryTests
{
    private const string ModulePrefix = "TutorMatch.Modules.";

    public static TheoryData<string> ModuleNames
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var module in ModuleCatalog.All) data.Add(module.Name);
            return data;
        }
    }

    private static Assembly ModuleAssembly(string name) =>
        ModuleCatalog.All.Single(m => m.Name == name).GetType().Assembly;

    private static Assembly ContractsAssembly(string name) =>
        Assembly.Load($"{ModulePrefix}{name}.Contracts");

    private static IEnumerable<string> OtherModules(string name) =>
        ModuleCatalog.All.Select(m => m.Name).Where(n => n != name);

    [Fact]
    public void ModuleCatalog_RegistersEveryModuleAssembly()
    {
        var binDirectory = AppContext.BaseDirectory;
        var moduleDlls = Directory.GetFiles(binDirectory, $"{ModulePrefix}*.dll")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(n => !n!.EndsWith(".Contracts", StringComparison.Ordinal))
            .OrderBy(n => n)
            .ToList();

        var registered = ModuleCatalog.All.Select(m => m.GetType().Assembly.GetName().Name).OrderBy(n => n).ToList();

        registered.ShouldBe(moduleDlls, "Mọi module phải được khai báo trong ModuleCatalog.");
        ModuleCatalog.All.Select(m => m.Schema).ShouldBeUnique("Mỗi module phải có schema riêng.");
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Module_DoesNotReference_OtherModuleImplementations(string name)
    {
        var forbidden = OtherModules(name).Select(n => $"{ModulePrefix}{n}").ToHashSet();

        var references = ModuleAssembly(name).GetReferencedAssemblies().Select(a => a.Name!);

        references.Where(forbidden.Contains).ShouldBeEmpty(
            $"Module {name} chỉ được dùng *.Contracts của module khác, không tham chiếu trực tiếp project module.");
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Module_DoesNotUse_OtherModuleInternalNamespaces(string name)
    {
        var forbidden = OtherModules(name)
            .SelectMany(n => new[] { "Domain", "Application", "Infrastructure", "Api" }.Select(l => $"{ModulePrefix}{n}.{l}"))
            .ToArray();

        var result = Types.InAssembly(ModuleAssembly(name)).ShouldNot().HaveDependencyOnAny(forbidden).GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Module_ExposesOnlyItsEntryPoint_AsPublic(string name)
    {
        var publicTypes = ModuleAssembly(name).GetExportedTypes()
            .Where(t => !typeof(IModule).IsAssignableFrom(t))
            // Migration do EF sinh ra luôn là public — chấp nhận.
            .Where(t => t.Namespace?.Contains(".Migrations", StringComparison.Ordinal) != true)
            .Select(t => t.FullName)
            .ToList();

        publicTypes.ShouldBeEmpty($"Module {name}: mọi type ngoài {name}Module phải để internal (đóng gói module).");
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Contracts_DoNotDependOn_AnyModuleImplementation(string name)
    {
        var forbidden = ModuleCatalog.All
            .SelectMany(m => new[] { "Domain", "Application", "Infrastructure", "Api" }.Select(l => $"{ModulePrefix}{m.Name}.{l}"))
            .Append("Microsoft.EntityFrameworkCore")
            .ToArray();

        var result = Types.InAssembly(ContractsAssembly(name)).ShouldNot().HaveDependencyOnAny(forbidden).GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    internal static string Describe(TestResult result) =>
        result.IsSuccessful
            ? string.Empty
            : "Vi phạm: " + string.Join(", ", result.FailingTypeNames ?? []);
}
