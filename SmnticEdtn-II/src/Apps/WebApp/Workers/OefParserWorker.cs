using System;
using System.IO;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;
using OpenExamSuite.Shared;
using OpenExamSuite.Shared.Utilities;

[SupportedOSPlatform("browser")]
public static partial class OefParserWorker
{
    [JSExport]
    public static string ParseOef(string base64)
    {
        if (string.IsNullOrWhiteSpace(base64))
            throw new ArgumentException("The OEF payload is empty.", nameof(base64));

        var bytes = Convert.FromBase64String(base64);
        using var stream = new MemoryStream(bytes, writable: false);
        var result = new Reader().FromOef(stream);
        if (!result.Success || result.Exam is null)
            throw new InvalidDataException("The OEF file is invalid or uses an unsupported format.");

        return JsonSerializer.Serialize(result.Exam);
    }
}
