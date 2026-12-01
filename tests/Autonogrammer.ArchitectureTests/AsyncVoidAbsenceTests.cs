using System.Reflection;
using System.Runtime.CompilerServices;
using Shouldly;
using Xunit;

namespace Autonogrammer.ArchitectureTests;

/// <summary>
/// No production method may be <c>async void</c>: unobserved crash paths must flow through the shared crash
/// handler (SOTA-80-3), not fire-and-forget handlers. Generated Avalonia XAML types are exempt.
/// </summary>
public sealed class AsyncVoidAbsenceTests
{
    private static readonly string[] RequiredHeads =
    [
        "Autonogrammer.Native",
        "Autonogrammer.Presentation",
        "Autonogrammer.Native.Views",
        "Autonogrammer.EngineHost",
        "Autonogrammer.Sessions",
    ];

    [Fact]
    public void NoProductionMethodIsAsyncVoid()
    {
        List<string> offenders = [];
        List<string> scanned = [];
        foreach (var assembly in ProductAssemblies())
        {
            scanned.Add(assembly.GetName().Name ?? string.Empty);
            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                types = exception.Types.Where(static type => type is not null).ToArray()!;
            }

            foreach (Type type in types)
            {
                if (type.FullName is null || type.FullName.StartsWith("CompiledAvaloniaXaml", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                {
                    if (method.ReturnType == typeof(void) && method.GetCustomAttribute<AsyncStateMachineAttribute>() is not null)
                    {
                        offenders.Add($"{type.FullName}.{method.Name}");
                    }
                }
            }
        }

        foreach (string head in RequiredHeads)
        {
            scanned.Contains(head, StringComparer.Ordinal).ShouldBeTrue($"the {head} assembly was not scanned");
        }

        offenders.ShouldBeEmpty();
    }

    private static IEnumerable<Assembly> ProductAssemblies()
    {
        foreach (string file in Directory.EnumerateFiles(AppContext.BaseDirectory, "Autonogrammer.*.dll"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (name.EndsWith(".Tests", StringComparison.Ordinal))
            {
                continue;
            }

            Assembly? loaded = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(candidate => string.Equals(candidate.GetName().Name, name, StringComparison.Ordinal));
            yield return loaded ?? Assembly.LoadFrom(file);
        }
    }
}
