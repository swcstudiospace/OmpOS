using Autonogrammer.Native.Logging;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.Logging;

/// <summary>Crash markers: the newest marker parses, absence means a clean exit, and unreadable state never throws.</summary>
public sealed class CrashRecoveryTests
{
    [Fact]
    public void NoCrashesDirectoryMeansACleanExit()
    {
        string root = NewDirectory();

        CrashRecovery.ReadLast(root).ShouldBeNull();
    }

    [Fact]
    public void TheNewestMarkerParses()
    {
        string root = NewDirectory();
        string crashes = Directory.CreateDirectory(Path.Combine(root, "crashes")).FullName;
        File.WriteAllText(Path.Combine(crashes, "crash-20240101T000000000Z.log"), "origin: AppDomain\ntype: System.Exception\nmessage: old\n");
        File.WriteAllText(Path.Combine(crashes, "crash-20240201T000000000Z.log"), "origin: Dispatcher\ntype: System.InvalidOperationException\nmessage: new\n");

        CrashRecovery? recovery = CrashRecovery.ReadLast(root);

        recovery.ShouldNotBeNull();
        recovery.Origin.ShouldBe("Dispatcher");
        recovery.Type.ShouldBe("System.InvalidOperationException");
        recovery.Message.ShouldBe("new");
    }

    [Fact]
    public void AMarkerWithoutFieldsFallsBackToUnknown()
    {
        string root = NewDirectory();
        string crashes = Directory.CreateDirectory(Path.Combine(root, "crashes")).FullName;
        File.WriteAllText(Path.Combine(crashes, "crash-20240201T000000000Z.log"), "garbage\n");

        CrashRecovery? recovery = CrashRecovery.ReadLast(root);

        recovery.ShouldNotBeNull();
        recovery.Origin.ShouldBe("unknown");
        recovery.Type.ShouldBeNull();
        recovery.Message.ShouldBeNull();
    }

    [Fact]
    public void InstallAndDisposeBalanceWithoutThrowing()
    {
        string root = NewDirectory();
        using var loggerFactory = DesktopLogging.CreateFactory();
        var handler = new DesktopCrashHandler(root, loggerFactory.CreateLogger("Test.Crash"));

        handler.Install();
        handler.Dispose();
        handler.Dispose();
    }

    private static string NewDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), "ag-crash-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}
