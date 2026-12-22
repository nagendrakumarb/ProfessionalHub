using Avalonia;
using CSnakes.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenExamSuite.Creator.Services;
using OpenExamSuite.Creator.Engine.Services;
using OpenExamSuite.Creator.ViewModels;
using OpenExamSuite.Logging;
using OpenExamSuite.Shared.Utilities;
using OpenExamSuite.Storage.Interfaces;
using OpenExamSuite.Storage.Services;

namespace OpenExamSuite.Creator;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        using var provider = ConfigureServices();
        AppHost.Services = provider;
        AppHost.StartupPaths = args
            .Where(MainWindowViewModel.IsSupportedPath)
            .Select(Path.GetFullPath)
            .ToList();

        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();

    internal static ServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddProvider(new OesFileLoggerProvider()));

        var pythonHome = AppContext.BaseDirectory;
        var pythonEnvironment = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OpenExamSuite",
            "Python",
            "venv");
        var pythonRequirements = Path.Combine(pythonHome, "python-requirements.txt");
        services
            .WithPython()
            .WithHome(pythonHome)
            .WithVirtualEnvironment(pythonEnvironment)
            .WithPipInstaller(pythonRequirements)
            .FromRedistributable("3.12");

        services.AddSingleton<Lazy<IPythonEnvironment>>(provider => new Lazy<IPythonEnvironment>(
            () => provider.GetRequiredService<IPythonEnvironment>(),
            LazyThreadSafetyMode.ExecutionAndPublication));
        services.AddSingleton<PythonDocumentIntelligenceService>();
        services.AddSingleton<PythonDocumentImportService>();

        services.AddSingleton<IAppSettingsService>(_ => new AppSettingsService());
        services.AddSingleton<IExamLibraryService>(_ => new ExamLibraryService());
        services.AddSingleton<Reader>();
        services.AddSingleton<Writer>();
        services.AddSingleton<CreatorDocument>();
        services.AddSingleton<RecentExamsService>();
        services.AddSingleton<ProviderScheduleService>();

        services.AddSingleton<ThemeService>();
        services.AddSingleton<DialogService>();
        services.AddSingleton<ToastService>();
        services.AddSingleton(_ => new SimulatorLocator());
        services.AddSingleton<IToastService>(sp => sp.GetRequiredService<ToastService>());
        services.AddSingleton<ShellServices>();
        services.AddSingleton<MainWindowViewModel>();

        return services.BuildServiceProvider();
    }
}
