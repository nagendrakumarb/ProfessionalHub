using OmniAssert;
using OpenExamSuite.Creator.Services;
using Xunit;

namespace OpenExamSuite.App.Headless.Tests;

/// <summary>
/// Verifies Creator's discovery of the companion Simulator installation.
/// </summary>
public sealed class LocatorTests
{
    private static string NewRoot(string prefix) =>
        Path.Combine(Path.GetTempPath(), $"{prefix} {Guid.NewGuid():N}");

    private static string SimulatorName =>
        OperatingSystem.IsWindows() ? "OpenExamSuite.Simulator.exe" : "OpenExamSuite.Simulator";

    [Fact]
    public void SimulatorLocator_FindsSiblingSimulatorFolder()
    {
        var root = NewRoot("oes simulator folder");
        var appDir = Path.Combine(root, "Creator");
        Directory.CreateDirectory(appDir);
        var simulatorPath = Path.Combine(root, "Simulator", SimulatorName);
        Directory.CreateDirectory(Path.GetDirectoryName(simulatorPath)!);
        File.WriteAllText(simulatorPath, string.Empty);

        try
        {
            var locator = new SimulatorLocator(appDir);
            locator.IsInstalled.Must().BeTrue();
            Path.GetFullPath(locator.ExecutablePath!).Must().Be(Path.GetFullPath(simulatorPath));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void SimulatorLocator_FindsSiblingAppBundle()
    {
        var root = NewRoot("oes simulator app");
        var appDir = Path.Combine(root, "Open Exam Suite Creator.app", "Contents", "MacOS");
        Directory.CreateDirectory(appDir);
        var simulatorPath = Path.Combine(root, "Open Exam Suite Simulator.app", "Contents", "MacOS", SimulatorName);
        Directory.CreateDirectory(Path.GetDirectoryName(simulatorPath)!);
        File.WriteAllText(simulatorPath, string.Empty);

        try
        {
            var locator = new SimulatorLocator(appDir);
            locator.IsInstalled.Must().BeTrue();
            Path.GetFullPath(locator.ExecutablePath!).Must().Be(Path.GetFullPath(simulatorPath));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void SimulatorLocator_IsNotInstalledWhenNoBinaryExists()
    {
        var root = NewRoot("oes simulator missing");
        var appDir = Path.Combine(root, "Creator");
        Directory.CreateDirectory(appDir);

        try
        {
            new SimulatorLocator(appDir).IsInstalled.Must().BeFalse();
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
