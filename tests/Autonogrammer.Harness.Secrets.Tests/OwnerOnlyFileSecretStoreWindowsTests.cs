using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Shouldly;
using Xunit;

namespace Autonogrammer.Harness.Secrets.Tests;

/// <summary>
/// Windows discretionary ACLs of <see cref="OwnerOnlyFileSecretStore"/>: the store file and its directory grant full
/// control to the current user only, with inheritance removed. Runs only on Windows.
/// </summary>
public sealed class OwnerOnlyFileSecretStoreWindowsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "autonogrammer-secrets-win-" + Guid.NewGuid().ToString("N"));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string StorePath => Path.Combine(_root, "state", "secrets.json");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task TheStoreFileAndItsDirectoryGrantOnlyTheCurrentUser()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows discretionary ACLs do not exist on other platforms.");
        }

        var store = new OwnerOnlyFileSecretStore(StorePath);
        await store.SetAsync("NAME", new SecretString("windows-acl-canary"), Token).ConfigureAwait(true);

        AssertSingleUserFullControl(new FileInfo(StorePath).GetAccessControl(), StorePath);
        AssertSingleUserFullControl(new DirectoryInfo(Path.GetDirectoryName(StorePath)!).GetAccessControl(), StorePath);
    }

    [SupportedOSPlatform("windows")]
    private static void AssertSingleUserFullControl(FileSystemSecurity security, string what)
    {
        security.AreAccessRulesProtected.ShouldBeTrue(what);
        var user = WindowsIdentity.GetCurrent().User;
        user.ShouldNotBeNull();
        var rules = security.GetAccessRules(includeExplicit: true, includeInherited: false, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToList();
        rules.Count.ShouldBe(1, what);
        rules[0].IdentityReference.ShouldBe(user, what);
        rules[0].FileSystemRights.ShouldBe(FileSystemRights.FullControl, what);
        rules[0].AccessControlType.ShouldBe(AccessControlType.Allow, what);
    }
}
