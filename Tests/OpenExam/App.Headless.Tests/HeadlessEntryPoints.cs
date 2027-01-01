using Avalonia;
using Avalonia.Headless;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace OpenExamSuite.App.Headless.Tests;

/// <summary>
/// Builds Creator on the Avalonia headless platform for Creator workflow tests.
/// </summary>
internal static class CreatorHeadlessEntry
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<OpenExamSuite.Creator.App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
