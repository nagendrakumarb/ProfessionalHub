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
        await VerifyPdfRawPage(engine);
        await VerifyOriginalPuzzlePdf(engine);
    }

    private static async Task VerifyOriginalPuzzlePdf(PythonDocumentIntelligenceService engine)
    {
        // Run a single bounded pass against the real regression PDF. This deliberately
        // verifies only the first three records; it must not scan the entire document.
        var relativePath = Path.Combine(
            "Data Sources", "Exams", "Olawale Kolawole Puzzle Artiles-CmpressedFile.pdf");
        string? source = null;
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, relativePath);
            if (File.Exists(candidate))
            {
                source = candidate;
                break;
            }
        }

        Assert.False(string.IsNullOrWhiteSpace(source),
            $"The real PDF regression fixture was not found: {relativePath}");

        var directoryInfo = Directory.CreateTempSubdirectory("creator-real-puzzle-pdf-");
        try
        {
            var firstProgressPath = Path.Combine(directoryInfo.FullName, "first-progress.jsonl");
            var firstStopPath = Path.Combine(directoryInfo.FullName, "first-stop");
            var checkpointPath = Path.Combine(directoryInfo.FullName, "checkpoint.json");
            const int firstRunLimit = 2;
            await File.WriteAllTextAsync(firstStopPath, $"record_limit={firstRunLimit}");

            var firstResponse = await Task.Run(() => engine.ExtractQuestionsJsonlWithProgress(
                source!, firstProgressPath, firstStopPath, checkpointPath));
            using var firstResult = JsonDocument.Parse(firstResponse);
            Assert.True(firstResult.RootElement.GetProperty("success").GetBoolean(),
                $"First bounded PDF run failed: {firstResponse}");
            Assert.True(firstResult.RootElement.TryGetProperty("stopped", out var firstStopped)
                && firstStopped.GetBoolean(),
                $"First run should stop at {firstRunLimit} newly completed records: {firstResponse}");

            var firstRunEvents = (await File.ReadAllLinesAsync(firstProgressPath))
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => JsonDocument.Parse(line))
                .ToList();
            try
            {
                var firstRecords = firstRunEvents
                    .Where(item => item.RootElement.TryGetProperty("event", out var eventName)
                        && eventName.GetString() == "record_completed"
                        && !(item.RootElement.TryGetProperty("restored", out var restored) && restored.GetBoolean()))
                    .Select(item => item.RootElement.GetProperty("record").GetProperty("record_id").GetString()!)
                    .ToArray();
                Assert.Equal(firstRunLimit, firstRecords.Length);
                Assert.Equal(firstRecords.Length, firstRecords.Distinct(StringComparer.Ordinal).Count());

                // Resume the same checkpoint in a second bounded invocation. The
                // bridge must replay the first two records as restored, then publish
                // exactly one new record without duplicating prior work.
                var secondProgressPath = Path.Combine(directoryInfo.FullName, "second-progress.jsonl");
                var secondStopPath = Path.Combine(directoryInfo.FullName, "second-stop");
                const int secondRunLimit = 1;
                await File.WriteAllTextAsync(secondStopPath, $"record_limit={secondRunLimit}");
                var secondResponse = await Task.Run(() => engine.ExtractQuestionsJsonlWithProgress(
                    source!, secondProgressPath, secondStopPath, checkpointPath));
                using var secondResult = JsonDocument.Parse(secondResponse);
                Assert.True(secondResult.RootElement.GetProperty("success").GetBoolean(),
                    $"Resumed bounded PDF run failed: {secondResponse}");
                Assert.True(secondResult.RootElement.TryGetProperty("stopped", out var secondStopped)
                    && secondStopped.GetBoolean(),
                    $"Resumed run should stop after {secondRunLimit} new record: {secondResponse}");

                var secondRunEvents = (await File.ReadAllLinesAsync(secondProgressPath))
                    .Where(line => !string.IsNullOrWhiteSpace(line))
                    .Select(line => JsonDocument.Parse(line))
                    .ToList();
                try
                {
                    var restoredIds = secondRunEvents
                        .Where(item => item.RootElement.TryGetProperty("event", out var eventName)
                            && eventName.GetString() == "record_completed"
                            && item.RootElement.TryGetProperty("restored", out var restored)
                            && restored.GetBoolean())
                        .Select(item => item.RootElement.GetProperty("record").GetProperty("record_id").GetString()!)
                        .ToArray();
                    var resumedIds = secondRunEvents
                        .Where(item => item.RootElement.TryGetProperty("event", out var eventName)
                            && eventName.GetString() == "record_completed"
                            && !(item.RootElement.TryGetProperty("restored", out var restored) && restored.GetBoolean()))
                        .Select(item => item.RootElement.GetProperty("record").GetProperty("record_id").GetString()!)
                        .ToArray();

                    var crossPageReviewEvents = firstRunEvents.Concat(secondRunEvents)
                        .Select(item => item.RootElement)
                        .Where(root => root.TryGetProperty("stage", out var stage)
                            && stage.GetString() == "cross_page_visual_review_required")
                        .ToArray();
                    Assert.NotEmpty(crossPageReviewEvents);
                    Assert.Contains(crossPageReviewEvents, root =>
                        root.TryGetProperty("source_pages", out var pages)
                        && pages.EnumerateArray().Select(value => value.GetInt32())
                            .SequenceEqual(new[] { 1, 2 }));

                    Assert.Equal(firstRunLimit, restoredIds.Length);
                    Assert.True(firstRecords.ToHashSet(StringComparer.Ordinal).SetEquals(restoredIds),
                        "Resume did not restore exactly the records committed by the first run.");
                    Assert.Equal(secondRunLimit, resumedIds.Length);
                    Assert.DoesNotContain(resumedIds[0], firstRecords);
                    Assert.Equal(firstRunLimit + secondRunLimit,
                        firstRecords.Concat(resumedIds).Distinct(StringComparer.Ordinal).Count());
                }
                finally
                {
                    foreach (var item in secondRunEvents) item.Dispose();
                }
            }
            finally
            {
                foreach (var item in firstRunEvents) item.Dispose();
            }
        }
        finally
        {
            try { directoryInfo.Delete(recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static async Task VerifyPdfRawPage(PythonDocumentIntelligenceService engine)
    {
        var directory = Directory.CreateTempSubdirectory("creator-csnakes-pdf-");
        try
        {
            var source = Path.Combine(directory.FullName, "page.pdf");
            var progressPath = Path.Combine(directory.FullName, "progress.jsonl");
            var log = new DiagnosticEventLog(Path.Combine(directory.FullName, "diagnostic.jsonl"));
            await File.WriteAllBytesAsync(source, CreatePdf());
            var response = await Task.Run(() => engine.ExtractQuestionsJsonlWithProgress(
                source, progressPath, Path.Combine(directory.FullName, "stop"),
                Path.Combine(directory.FullName, "checkpoint.json")));
            using var result = JsonDocument.Parse(response);
            Assert.True(result.RootElement.GetProperty("success").GetBoolean(), response);

            var originals = new List<string>();
            foreach (var line in await File.ReadAllLinesAsync(progressPath))
            {
                using var item = JsonDocument.Parse(line);
                if (item.RootElement.TryGetProperty("stage", out var stage) &&
                    stage.GetString() == "source_unit_completed" &&
                    item.RootElement.TryGetProperty("page_number", out _))
                {
                    Assert.Equal(JsonValueKind.Object, item.RootElement.GetProperty("raw_extraction").ValueKind);
                    var runtime = item.RootElement.GetProperty("_diagnostic").GetProperty("runtime");
                    foreach (var module in new[] { "source_units", "csnakes_adapter" })
                    {
                        var identity = runtime.GetProperty(module == "csnakes_adapter" ? "adapter" : module);
                        var packaged = Path.Combine(AppContext.BaseDirectory, "PythonRuntime", "docintel", module + ".py");
                        var expected = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                            await File.ReadAllBytesAsync(packaged))).ToLowerInvariant();
                        Assert.Equal(expected, identity.GetProperty("sha256").GetString());
                    }
                    originals.Add(item.RootElement.GetProperty("raw_extraction").GetRawText());
                }
            }
            Assert.Single(originals);

            var importer = new PythonDocumentImportService(engine);
            await importer.ConsumeProgressiveDocumentEventsAsync(
                source, progressPath, [], [], [], [], [], 0, [],
                System.Diagnostics.Stopwatch.StartNew(), new LogProgress(log), null, CancellationToken.None);
            var snapshot = await log.SnapshotAsync();
            Assert.Equal(1, snapshot.CapturedPages);
            Assert.Equal(0, snapshot.MissingPages);
            Assert.Empty(snapshot.Errors);
            using var export = JsonDocument.Parse(JsonSerializer.Serialize(new { rawExtractionEvents = snapshot.Events }));
            var exported = export.RootElement.GetProperty("rawExtractionEvents").EnumerateArray()
                .Single(e => e.TryGetProperty("raw_extraction", out _)).GetProperty("raw_extraction");
            Assert.True(System.Text.Json.Nodes.JsonNode.DeepEquals(
                System.Text.Json.Nodes.JsonNode.Parse(originals[0]),
                System.Text.Json.Nodes.JsonNode.Parse(exported.GetRawText())));
        }
        finally
        {
            try { directory.Delete(recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private sealed class LogProgress(DiagnosticEventLog log) : IProgress<DocumentImportProgress>
    {
        public void Report(DocumentImportProgress value) => log.Append(value.RawEventJson);
    }

    private static byte[] CreatePdf()
    {
        // A small self-contained PDF with native text and an embedded RGB image.
        var pixels = Enumerable.Range(0, 128 * 128 * 3).Select(i => (byte)(i % 251)).ToArray();
        var hex = Convert.ToHexString(pixels) + ">";
        var drawing = "BT /F1 18 Tf 50 740 Td (Sample page text) Tj ET\nq 200 0 0 200 50 480 cm /Im1 Do Q\n";
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> /XObject << /Im1 6 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            $"<< /Length {drawing.Length} >>\nstream\n{drawing}endstream",
            $"<< /Type /XObject /Subtype /Image /Width 128 /Height 128 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /ASCIIHexDecode /Length {hex.Length} >>\nstream\n{hex}\nendstream"
        ];
        var pdf = new System.Text.StringBuilder("%PDF-1.4\n");
        var offsets = new List<int> { 0 };
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(pdf.Length);
            pdf.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        var xref = pdf.Length;
        pdf.Append($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1)) pdf.Append($"{offset:D10} 00000 n \n");
        pdf.Append($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return System.Text.Encoding.ASCII.GetBytes(pdf.ToString());
    }
}
