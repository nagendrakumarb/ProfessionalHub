using Avalonia; using Avalonia.Headless; using Xunit;
[assembly: CollectionBehavior(DisableTestParallelization = true)]
namespace OpenExamSuite.App.Headless.Tests;
internal static class CreatorHeadlessEntry { public static AppBuilder BuildAvaloniaApp()=>AppBuilder.Configure<OpenExamSuite.Creator.App>().UseHeadless(new AvaloniaHeadlessPlatformOptions()); }