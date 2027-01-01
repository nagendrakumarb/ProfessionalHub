using System.Text.Json;
using System.Text.Json.Nodes;
using OpenExamSuite.Creator.Services;
using Xunit;

namespace OpenExamSuite.App.Headless.Tests;

public sealed class DiagnosticExtractionTests
{
    [Fact]
    public async Task CompletedPageSurvivesConsumerAndDiagnosticExportWithoutQuestions()
    {
        var directory = Directory.CreateTempSubdirectory("creator-diagnostic-test-");
        try
        {
            var log = new DiagnosticEventLog(Path.Combine(directory.FullName, "events.jsonl"));
            var image = Convert.ToBase64String(Enumerable.Range(0, 65536).Select(i => (byte)i).ToArray());
            var raw = new JsonObject
            {
                ["text"] = new JsonArray(new JsonObject { ["text"] = "Text α" }),
                ["blocks"] = new JsonArray(new JsonObject
                {
                    ["kind"] = "image", ["source"] = new JsonObject { ["bbox"] = new JsonArray(1, 2, 30, 40) },
                    ["text_observations"] = new JsonArray(new JsonObject { ["text"] = "label", ["confidence"] = 0.87 })
                }),
                ["tables"] = new JsonArray(new JsonObject { ["rows"] = new JsonArray(new JsonArray("a", "b")) }),
                ["images"] = new JsonArray(new JsonObject { ["data_base64"] = image }),
                ["warnings"] = new JsonArray("review"),
                ["engine"] = "test",
                ["future_field"] = new JsonObject { ["nested"] = new JsonArray(1, true, null) }
            };
            var page = new JsonObject
            {
                ["event"] = "progress", ["stage"] = "source_unit_completed",
                ["page_number"] = 1, ["raw_extraction"] = raw.DeepClone()
            };
            using (var input = JsonDocument.Parse(page.ToJsonString()))
            {
                var progress = PythonDocumentImportService.CreateProgress(input.RootElement, TimeSpan.Zero);
                log.Append(progress.RawEventJson);
            }
            var imageOnly = new JsonObject
            {
                ["event"] = "progress", ["stage"] = "source_unit_completed", ["page_number"] = 2,
                ["raw_extraction"] = new JsonObject { ["images"] = new JsonArray(new JsonObject { ["data_base64"] = image }) }
            };
            using (var input = JsonDocument.Parse(imageOnly.ToJsonString()))
                log.Append(PythonDocumentImportService.CreateProgress(input.RootElement, TimeSpan.Zero).RawEventJson);

            // The snapshot waits for queued writes, as the Task Center export does.
            var snapshot = await log.SnapshotAsync();
            Assert.Equal(2, snapshot.CapturedPages);
            Assert.Empty(snapshot.Errors);
            var export = JsonSerializer.Serialize(new { rawExtractionEvents = snapshot.Events });
            var exported = JsonNode.Parse(export)!["rawExtractionEvents"]!.AsArray();
            Assert.True(JsonNode.DeepEquals(raw, exported[0]!["raw_extraction"]));
            Assert.True(JsonNode.DeepEquals(imageOnly["raw_extraction"], exported[1]!["raw_extraction"]));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public async Task MissingPayloadAndPersistenceFailureAreVisible()
    {
        var directory = Directory.CreateTempSubdirectory("creator-diagnostic-errors-");
        try
        {
            var log = new DiagnosticEventLog(Path.Combine(directory.FullName, "events.jsonl"));
            log.Append("""{"event":"progress","stage":"source_unit_completed","page_number":1}""");
            log.Append("""{"event":"progress","stage":"source_unit_completed","page_number":2,"_diagnostic":{"raw_extraction_status":"serialization_failed"}}""");
            var snapshot = await log.SnapshotAsync();
            Assert.Equal(1, snapshot.MissingPages);
            Assert.Equal(1, snapshot.SerializationFailedPages);
            var failing = new DiagnosticEventLog(directory.FullName);
            failing.Append("{}");
            Assert.NotEmpty((await failing.SnapshotAsync()).Errors);
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public async Task LegacyPdfCompletionWithoutPageNumberIsReportedMissing()
    {
        var directory = Directory.CreateTempSubdirectory("creator-legacy-diagnostic-");
        try
        {
            var log = new DiagnosticEventLog(Path.Combine(directory.FullName, "events.jsonl"));
            log.Append("""{"event":"progress","stage":"source_unit_completed","completed":1,"total":277,"detail":"PDF page 1 extracted"}""");
            var snapshot = await log.SnapshotAsync();
            Assert.Equal(0, snapshot.CapturedPages);
            Assert.Equal(1, snapshot.MissingPages);
        }
        finally { directory.Delete(recursive: true); }
    }
}
