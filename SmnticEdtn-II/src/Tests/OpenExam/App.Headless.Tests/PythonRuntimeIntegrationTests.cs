using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using OpenExamSuite.Creator;
using OpenExamSuite.Creator.Services;
using Xunit;

namespace OpenExamSuite.App.Headless.Tests;

public sealed class PythonRuntimeIntegrationTests
{
    [Fact]
    public async Task Creator_invokes_document_intelligence_in_process_through_csnakes()
    {
        if (!OperatingSystem.IsWindows())
            return;

        using var services = Program.ConfigureServices();
        var engine = services.GetRequiredService<PythonDocumentIntelligenceService>();

        var capabilitiesJson = await Task.Run(engine.GetCapabilitiesJson);
        using var capabilities = JsonDocument.Parse(capabilitiesJson);
        Assert.Equal("2", capabilities.RootElement.GetProperty("bridge_version").GetString());
        Assert.Contains(
            ".txt",
            capabilities.RootElement.GetProperty("supported_extensions")
                .EnumerateArray()
                .Select(value => value.GetString()));

        var root = Path.Combine(Path.GetTempPath(), $"creator-csnakes-smoke-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var source = Path.Combine(root, "sample.txt");
            var progress = Path.Combine(root, "progress.jsonl");
            var stop = Path.Combine(root, "stop");
            var checkpoint = Path.Combine(root, "checkpoint.json");
            await File.WriteAllTextAsync(source,
                "1. Which planet is known as the Red Planet?\nA. Venus\nB. Mars\nC. Jupiter\nD. Mercury\n");

            var response = await Task.Run(() =>
                engine.ExtractQuestionsJsonlWithProgress(source, progress, stop, checkpoint));
            using var result = JsonDocument.Parse(response);
            Assert.True(
                result.RootElement.GetProperty("success").GetBoolean(),
                response);
            Assert.True(File.Exists(progress), "The Python bridge did not create its progress stream.");
            var progressLines = await File.ReadAllLinesAsync(progress);
            Assert.Contains(progressLines, line =>
            {
                using var item = JsonDocument.Parse(line);
                return item.RootElement.TryGetProperty("_diagnostic", out var diagnostic)
                    && diagnostic.GetProperty("bridge_version").GetString() == "2"
                    && !string.IsNullOrWhiteSpace(diagnostic.GetProperty("python_module").GetString());
            });
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
