using CSnakes.Runtime;

namespace OpenExamSuite.Creator.Services;

/// <summary>
/// Calls the Python Document Intelligence core directly inside the Creator process.
/// Python runtime resolution and dependency installation are deferred until first use.
/// </summary>
public sealed class PythonDocumentIntelligenceService
{
    private readonly Lazy<IDocintelBridge> _module;

    public PythonDocumentIntelligenceService(Lazy<IPythonEnvironment> environment)
    {
        _module = new Lazy<IDocintelBridge>(() =>
        {
            var module = environment.Value.DocintelBridge();
            module.ConfigurePackageRoot(Path.Combine(AppContext.BaseDirectory, "PythonRuntime"));
            return module;
        }, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public string GetCapabilitiesJson() => _module.Value.GetCapabilitiesJson();

    public string ExtractDocumentJson(string sourcePath) =>
        _module.Value.ExtractDocumentJson(Path.GetFullPath(sourcePath));

    public string ExtractDocumentJsonWithProgress(
        string sourcePath,
        string progressPath,
        string stopPath,
        string checkpointPath) =>
        _module.Value.ExtractDocumentJsonWithProgress(
            Path.GetFullPath(sourcePath),
            Path.GetFullPath(progressPath),
            Path.GetFullPath(stopPath),
            Path.GetFullPath(checkpointPath));
}


    public string ExtractQuestionsJsonlWithProgress(
        string sourcePath,
        string progressPath,
        string stopPath,
        string checkpointPath) =>
        _module.Value.ExtractQuestionsJsonlWithProgress(
            Path.GetFullPath(sourcePath),
            Path.GetFullPath(progressPath),
            Path.GetFullPath(stopPath),
            Path.GetFullPath(checkpointPath));
