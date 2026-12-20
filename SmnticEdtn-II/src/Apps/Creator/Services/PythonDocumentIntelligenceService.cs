using System.IO;
using CSnakes.Runtime;

namespace OpenExamSuite.Creator.Services;

/// <summary>
/// Calls the Python Document Intelligence core directly inside the Creator process.
/// </summary>
public sealed class PythonDocumentIntelligenceService
{
    private readonly IPythonEnvironment _environment;

    public PythonDocumentIntelligenceService(IPythonEnvironment environment)
    {
        _environment = environment;
        _environment.DocintelBridge().ConfigurePackageRoot(
            Path.Combine(AppContext.BaseDirectory, "PythonRuntime"));
    }

    public string GetCapabilitiesJson() =>
        _environment.DocintelBridge().GetCapabilitiesJson();

    public string ExtractDocumentJson(string sourcePath) =>
        _environment.DocintelBridge().ExtractDocumentJson(Path.GetFullPath(sourcePath));
}
