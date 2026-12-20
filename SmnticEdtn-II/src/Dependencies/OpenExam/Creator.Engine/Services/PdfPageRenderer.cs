using PDFtoImage;

namespace OpenExamSuite.Creator.Engine.Services;

/// <summary>
/// Renders PDF pages locally as lossless PNG review candidates.
/// Full pages are preserved; puzzle boundaries are not guessed or cropped.
/// </summary>
public sealed class PdfPageRenderer
{
    public int GetPageCount(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
            throw new FileNotFoundException("The PDF source file was not found.", filePath);
        if (!string.Equals(Path.GetExtension(filePath), ".pdf", StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException("PDF page counting requires a .pdf source file.");

        using var input = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Conversion.GetPageCount(input);
    }

    public async Task<IReadOnlyList<PuzzleImageAsset>> RenderAsync(
        string filePath,
        int maximumPages = 500,
        CancellationToken cancellationToken = default,
        IReadOnlyCollection<int>? pageNumbers = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
            throw new FileNotFoundException("The PDF source file was not found.", filePath);
        if (!string.Equals(Path.GetExtension(filePath), ".pdf", StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException("PDF rendering requires a .pdf source file.");
        if (maximumPages < 1 || maximumPages > 5000)
            throw new ArgumentOutOfRangeException(nameof(maximumPages));

        cancellationToken.ThrowIfCancellationRequested();
        await using var input = new FileStream(
            filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, true);

        var pageCount = Conversion.GetPageCount(input);
        if (pageCount <= 0)
            throw new InvalidDataException("The PDF does not contain readable pages.");
        if (pageCount > maximumPages)
            throw new InvalidDataException("The PDF exceeds the configured page safety limit.");

        var selectedPages = pageNumbers is null
            ? Enumerable.Range(1, pageCount).ToArray()
            : pageNumbers.Distinct().Order().ToArray();
        if (selectedPages.Any(page => page < 1 || page > pageCount))
            throw new ArgumentOutOfRangeException(nameof(pageNumbers), "Requested PDF page numbers must be within the document.");

        var pages = new List<PuzzleImageAsset>(selectedPages.Length);
        foreach (var pageNumber in selectedPages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            input.Position = 0;
            var temporaryPng = Path.Combine(
                Path.GetTempPath(), "professionalhub-pdf-" + Guid.NewGuid().ToString("N") + ".png");
            try
            {
                Conversion.SavePng(temporaryPng, input, pageNumber - 1);
                var imageBytes = await File.ReadAllBytesAsync(temporaryPng, cancellationToken);
                if (imageBytes.Length == 0)
                    throw new InvalidDataException($"PDF page {pageNumber} rendered an empty image.");
                pages.Add(new PuzzleImageAsset(Path.GetFileName(filePath), pageNumber, imageBytes, pageNumber, "full-page"));
            }
            finally
            {
                try { File.Delete(temporaryPng); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        return pages;
    }
}
