using System.Runtime.Versioning;
using System.Text;
using Autonogrammer.Harness.Abstractions;
using Shouldly;
using Xunit;

namespace Autonogrammer.Harness.Rpc.Tests;

/// <summary>
/// The omp version gate warns past the verified line and lets the session start: only an unparseable version
/// fails before any engine spawn, and only a handshake mismatch fails after it.
/// </summary>
/// <remarks>
/// The fake omp is a POSIX shell script. It reports the scripted version for <c>--version</c> and logs every
/// invocation. An engine spawn adds lines to that log, so the log shows whether the start reached spawning.
/// The fake exits right after reporting, so a spawn that proceeds past the gate fails the handshake immediately
/// instead of hanging.
/// </remarks>
public sealed class OmpPinMismatchTests : IDisposable
{
    private readonly string _directory;
    private readonly string _ompPath;
    private readonly string _invocationLog;

    /// <summary>Creates a fresh fixture directory for the fake omp and its invocation log.</summary>
    public OmpPinMismatchTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "omp-pin-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _ompPath = Path.Combine(_directory, "omp");
        _invocationLog = Path.Combine(_directory, "invocations.log");
    }

    /// <summary>Removes the fixture directory.</summary>
    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    /// <summary>An off-line release warns and still spawns: the handshake, not the probe, is the hard gate.</summary>
    /// <param name="version">A release outside the verified 19.1.x line.</param>
    [Theory]
    [InlineData("19.0.0")]
    [InlineData("19.2.0")]
    [InlineData("18.12.6")]
    [InlineData("20.1.0")]
    [SupportedOSPlatform("linux")]
    public async Task CreateSessionAsync_OffLineVersion_WarnsAndSpawns(string version)
    {
        if (!OperatingSystem.IsLinux())
        {
            Assert.Skip("The fake omp fixture is a POSIX shell script.");
        }

        // Arrange
        WriteFakeOmp($"omp/{version}");
        var warnings = new List<string>();
        var client = new OmpRpcClient(new OmpRpcClientOptions
        {
            OmpPath = _ompPath,
            Cwd = _directory,
            VersionWarning = warnings.Add,
            HandshakeTimeout = TimeSpan.FromSeconds(5),
            CommandTimeout = TimeSpan.FromSeconds(5),
        });
        var ct = TestContext.Current.CancellationToken;

        // Act: the start proceeds past the gate and fails the handshake against the exiting fake.
        await Should.ThrowAsync<HarnessException>(
            async () => await client.CreateSessionAsync(ct).ConfigureAwait(false)).ConfigureAwait(true);

        // Assert
        warnings.ShouldHaveSingleItem().ShouldContain(version, Case.Sensitive);
        string[] invocations = await File.ReadAllLinesAsync(_invocationLog, ct).ConfigureAwait(true);
        invocations.Length.ShouldBeGreaterThan(1, "the engine spawn must follow the version probe");
        invocations[0].ShouldBe("--version");
    }

    /// <summary>An unparseable version fails before any engine spawn.</summary>
    [Fact]
    [SupportedOSPlatform("linux")]
    public async Task CreateSessionAsync_UnparseableVersion_ThrowsBeforeEngineSpawn()
    {
        if (!OperatingSystem.IsLinux())
        {
            Assert.Skip("The fake omp fixture is a POSIX shell script.");
        }

        // Arrange
        WriteFakeOmp("not a version at all");
        var warnings = new List<string>();
        var client = new OmpRpcClient(new OmpRpcClientOptions
        {
            OmpPath = _ompPath,
            Cwd = _directory,
            VersionWarning = warnings.Add,
        });
        var ct = TestContext.Current.CancellationToken;

        // Act & Assert
        await Should.ThrowAsync<ProcessStartHarnessException>(
            async () => await client.CreateSessionAsync(ct).ConfigureAwait(false)).ConfigureAwait(true);

        warnings.ShouldBeEmpty();
        string[] invocations = await File.ReadAllLinesAsync(_invocationLog, ct).ConfigureAwait(true);
        invocations.ShouldBe(["--version"]);
    }

    /// <summary>Writes an executable fake omp that prints <paramref name="line"/> and logs each invocation.</summary>
    /// <param name="line">The line the fake prints for every invocation.</param>
    [SupportedOSPlatform("linux")]
    private void WriteFakeOmp(string line)
    {
        string script = "#!/bin/sh\n"
            + $"echo \"$*\" >> '{_invocationLog}'\n"
            + $"echo '{line}'\n";
        File.WriteAllText(_ompPath, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.SetUnixFileMode(_ompPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
}
