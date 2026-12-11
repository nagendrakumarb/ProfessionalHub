using System.IO.Compression;
using System.Text;

namespace ProfessionalHub.Services;

/// <summary>Content-based validation for files entering the shared spreadsheet import UI.</summary>
public static class ImportFileValidator
{
    private static readonly byte[] OleSignature = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];

    public const int MaxImageBytes = 25 * 1024 * 1024;

    public static string ValidateImage(ReadOnlySpan<byte> bytes, string fileName)
    {
        if (bytes.Length > MaxImageBytes) throw new InvalidDataException("Choose an image no larger than 25 MB. Please use a JPG or PNG image.");
        if (bytes.IsEmpty) throw new InvalidDataException("The selected image is empty.");
        var extension = DetectImageExtension(bytes);
        if (extension is null)
        {
            if (LooksLikeUnsupportedImage(bytes, fileName))
                throw new InvalidDataException("This image format is not supported. Please use a JPG or PNG image.");
            throw new InvalidDataException("The selected file is not a valid image. Choose a JPG, PNG, WebP, BMP, or GIF image.");
        }
        return extension;
    }

    public static void ValidateDocument(ReadOnlySpan<byte> bytes, string fileName)
    {
        if (bytes.IsEmpty) throw new InvalidDataException("The selected file is empty.");
        if (DetectImageExtension(bytes) is not null || LooksLikeUnsupportedImage(bytes, fileName)) throw InvalidDocument();
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        switch (extension)
        {
            case ".pdf":
                if (bytes.Length < 12 || !StartsWith(bytes, "%PDF-"u8) || !ContainsTail(bytes, "%%EOF"u8, 2048))
                    throw InvalidDocument();
                return;
            case ".docx":
                ValidateZipPackage(bytes, "word/document.xml");
                return;
            case ".xlsx":
                ValidateZipPackage(bytes, "xl/workbook.xml");
                return;
            case ".doc":
            case ".xls":
                if (bytes.Length < 512 || !bytes[..8].SequenceEqual(OleSignature) || !ValidCompoundHeader(bytes))
                    throw InvalidDocument();
                return;
            case ".csv":
            case ".txt":
            case ".md":
            case ".yaml":
            case ".yml":
            case ".rtf":
                if (IsImageSignature(bytes) || !LooksLikeText(bytes)) throw InvalidDocument();
                if (extension == ".rtf" && !Encoding.UTF8.GetString(bytes[..Math.Min(bytes.Length, 16)]).TrimStart().StartsWith("{\\rtf", StringComparison.OrdinalIgnoreCase))
                    throw InvalidDocument();
                return;
            case ".json":
                if (IsImageSignature(bytes) || !LooksLikeText(bytes)) throw InvalidDocument();
                try { using var json = System.Text.Json.JsonDocument.Parse(bytes.ToArray()); }
                catch { throw InvalidDocument(); }
                return;
            case ".xml":
            case ".rss":
                if (IsImageSignature(bytes) || !LooksLikeText(bytes)) throw InvalidDocument();
                try { System.Xml.Linq.XDocument.Parse(Encoding.UTF8.GetString(bytes)); }
                catch { throw InvalidDocument(); }
                return;
            default:
                throw new InvalidDataException("Supported files are PDF, DOC/DOCX, XLS/XLSX, CSV, TXT, JSON, YAML, XML, RSS, and RTF.");
        }
    }

    public static string? DetectImageExtension(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 8 && bytes[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) return ".png";
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return ".jpg";
        if (bytes.Length >= 6 && (Encoding.ASCII.GetString(bytes[..6]) is "GIF87a" or "GIF89a")) return ".gif";
        if (bytes.Length >= 2 && bytes[0] == (byte)'B' && bytes[1] == (byte)'M') return ".bmp";
        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes.Slice(8, 4).SequenceEqual("WEBP"u8)) return ".webp";
        return null;
    }

    private static bool LooksLikeUnsupportedImage(ReadOnlySpan<byte> bytes, string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (ext is ".heic" or ".heif" or ".svg" or ".tif" or ".tiff" or ".avif") return true;
        if (bytes.Length >= 4 && ((bytes[0] == 'I' && bytes[1] == 'I' && bytes[2] == 42 && bytes[3] == 0) ||
                                  (bytes[0] == 'M' && bytes[1] == 'M' && bytes[2] == 0 && bytes[3] == 42))) return true;
        if (bytes.Length >= 12 && Encoding.ASCII.GetString(bytes.Slice(4, 4)) == "ftyp") return true;
        var prefix = Encoding.UTF8.GetString(bytes[..Math.Min(bytes.Length, 512)]).TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        return prefix.StartsWith("<svg", StringComparison.OrdinalIgnoreCase) ||
               (prefix.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase) && prefix.Contains("<svg", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsImageSignature(ReadOnlySpan<byte> bytes) => DetectImageExtension(bytes) is not null || LooksLikeUnsupportedImage(bytes, "");

    private static bool LooksLikeText(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IndexOf((byte)0) >= 0) return false;
        try
        {
            var text = new UTF8Encoding(false, true).GetString(bytes);
            if (string.IsNullOrWhiteSpace(text)) return false;
            var controls = text.Count(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t' or '\f'));
            return controls <= Math.Max(2, text.Length / 100);
        }
        catch (DecoderFallbackException) { return false; }
    }

    private static void ValidateZipPackage(ReadOnlySpan<byte> bytes, string requiredEntry)
    {
        if (bytes.Length < 22 || bytes[0] != 'P' || bytes[1] != 'K') throw InvalidDocument();
        try
        {
            using var stream = new MemoryStream(bytes.ToArray(), writable: false);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);
            if (archive.GetEntry("[Content_Types].xml") is null || archive.GetEntry(requiredEntry) is null) throw InvalidDocument();
        }
        catch (InvalidDataException) { throw; }
        catch { throw InvalidDocument(); }
    }

    private static bool ValidCompoundHeader(ReadOnlySpan<byte> bytes)
    {
        var majorVersion = BitConverter.ToUInt16(bytes.Slice(26, 2));
        var sectorShift = BitConverter.ToUInt16(bytes.Slice(30, 2));
        return (majorVersion is 3 or 4) && (sectorShift is 9 or 12) && bytes.Slice(28, 2).SequenceEqual(new byte[] { 0xFE, 0xFF });
    }

    private static bool StartsWith(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> prefix) => bytes.Length >= prefix.Length && bytes[..prefix.Length].SequenceEqual(prefix);
    private static bool ContainsTail(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> needle, int tailLength) => bytes[^Math.Min(bytes.Length, tailLength)..].IndexOf(needle) >= 0;
    private static InvalidDataException InvalidDocument() => new("The file content does not match a valid supported document. If this is an image, use the ‘Upload an image’ button under ‘Paste free text’.");
}
