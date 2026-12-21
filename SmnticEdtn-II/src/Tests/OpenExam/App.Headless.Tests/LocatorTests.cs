using OmniAssert;
using OpenExamSuite.Creator.Services;
using Xunit;

namespace OpenExamSuite.App.Headless.Tests;

/// <summary>
/// Verifies Creator discovery in the sibling installation layouts.
/// </summary>
public sealed class LocatorTests
{
    private static string NewRoot(string prefix) =>
        Path.Combine(Path.GetTempPath(), $"{prefix} {Guid.NewGuid():N}");

    private static string CreatorName =>
        OperatingSystem.IsWindows() ? "OpenExamSuite.Creator.exe" : "OpenExamSuite.Creator";

    [Fact]
    public void CreatorLocator_FindsSiblingCreatorFolder()
    {
        var root = NewRoot("oes creator folder");
        var appDir = Path.Combine(root, "Simulator");
        Directory.CreateDirectory(appDir);
        var creatorPath = Path.Combine(root, "Creator", CreatorName);
        Directory.CreateDirectory(Path.GetDirectoryName(creatorPath)!);
        File.WriteAllText(creatorPath, string.Empty);

        try
        {
            var locator = new CreatorLocator(appDir);
            locator.IsInstalled.Must().BeTrue();
            Path.GetFullPath(locator.ExecutablePath!).Must().Be(Path.GetFullPath(creatorPath));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void CreatorLocator_FindsSiblingAppBundle()
    {
        var root = NewRoot("oes creator app");
        var appDir = Path.Combine(root, "Open Exam Suite Simulator.app", "Contents", "MacOS");
        Directory.CreateDirectory(appDir);
        var creatorPath = Path.Combine(root, "Open Exam Suite Creator.app", "Contents", "MacOS", CreatorName);
        Directory.CreateDirectory(Path.GetDirectoryName(creatorPath)!);
        File.WriteAllText(creatorPath, string.Empty);

        try
        {
            var locator = new CreatorLocator(appDir);
            locator.IsInstalled.Must().BeTrue();
            Path.GetFullPath(locator.ExecutablePath!).Must().Be(Path.GetFullPath(creatorPath));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void CreatorLocator_IsNotInstalledWhenNoBinaryExists()
    {
        var previous = Environment.GetEnvironmentVariable(CreatorLocator.OverrideEnvironmentVariable);
        Environment.SetEnvironmentVariable(CreatorLocator.OverrideEnvironmentVariable, null);
        var root = NewRoot("oes creator missing");
        Directory.CreateDirectory(Path.Combine(root, "Simulator"));

        try
        {
            new CreatorLocator(Path.Combine(root, "Simulator")).IsInstalled.Must().BeFalse();
        }
        finally
        {
            Directory.Delete(root, true);
            Environment.SetEnvironmentVariable(CreatorLocator.OverrideEnvironmentVariable, previous);
        }
    }
}
