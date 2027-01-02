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
    public static string ParseOef(byte[] bytes)
    {
        if (bytes is null || bytes.Length == 0)
            throw new ArgumentException("The OEF payload is empty.", nameof(bytes));

        // JS interop passes the worker's Uint8Array directly. Avoid the previous
        // Uint8Array -> base64 string -> byte[] conversion and its extra allocations.
        using var stream = new MemoryStream(bytes, writable: false);
        var result = new Reader().FromOef(stream);
        if (!result.Success || result.Exam is null)
            throw new InvalidDataException("The OEF file is invalid or uses an unsupported format.");

        return JsonSerializer.Serialize(result.Exam);
    }
}
