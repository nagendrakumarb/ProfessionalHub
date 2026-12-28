using UglyToad.PdfPig;

namespace OpenExamSuite.Creator.Engine.Services;

/// <summary>
/// Coordinates local PDF text and image extraction. Embedded images retain their original
/// page placement; pages without extractable image objects are rendered as full-page PNGs.
/// No puzzle boundaries are guessed and no source image is discarded.
/// </summary>
public sealed record PdfImportSourceResult(
    string ExtractedText,
    IReadOnlyList<PuzzleImageAsset> ImageAssets,
    bool UsedRenderedPageFallback);

public sealed class PdfImportProcessor
{
    private readonly ImportSourceTextExtractor _textExtractor;
    private readonly PdfPageRenderer _pageRenderer;

    public PdfImportProcessor(
        ImportSourceTextExtractor? textExtractor = null,
        PdfPageRenderer? pageRenderer = null)
    {
        _textExtractor = textExtractor ?? new ImportSourceTextExtractor();
        _pageRenderer = pageRenderer ?? new PdfPageRenderer();
    }

    public static bool IsDenseImageCollection(IReadOnlyList<int> pageImageCounts) =>
        pageImageCounts.Count is >= 2 and <= 50
        && pageImageCounts.All(count => count >= 30);

    /// <summary>
    /// Recognizes a short, consistently image-dense PDF as an image collection. Such a
    /// document is imported one embedded image at a time instead of flattening all page
    /// text and images into guessed question boundaries.
    /// </summary>
    public bool IsImageCollectionPdf(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!string.Equals(Path.GetExtension(filePath), ".pdf", StringComparison.OrdinalIgnoreCase))
            return false;

        using var document = PdfDocument.Open(filePath);
        if (document.NumberOfPages is < 2 or > 50)
            return false;
        return IsDenseImageCollection(document.GetPages()
            .Select(page => page.GetImages().Count())
            .ToArray());
    }

    public async Task<PdfImportSourceResult> ProcessAsync(
        string filePath,
        int maximumPages = 500,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        cancellationToken.ThrowIfCancellationRequested();

        // PdfPig parsing, image decoding and blank-image sampling are CPU-bound.
        // Running them directly inside an async method still blocks the Avalonia UI
        // thread before the first incomplete await. Keep all synchronous PDF work
        // on a worker thread; the caller remains responsive and can stop at stage boundaries.
        var text = await Task.Run(
            () => _textExtractor.ExtractTextAsync(filePath, cancellationToken),
            cancellationToken).Unwrap();
        cancellationToken.ThrowIfCancellationRequested();

        var embeddedImages = await Task.Run(
            () => _textExtractor.ExtractPdfImages(filePath).ToList(),
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        var renderedFallbackUsed = false;
        var pageCount = await Task.Run(() =>
        {
            using var document = PdfDocument.Open(filePath);
            return document.NumberOfPages;
        }, cancellationToken);

        if (pageCount > maximumPages)
            throw new InvalidDataException("The PDF exceeds the configured page safety limit.");

        var pagesWithEmbeddedImages = embeddedImages
            .Where(image => image.SourcePage.HasValue)
            .Select(image => image.SourcePage!.Value)
            .ToHashSet();
        var pagesNeedingFallback = Enumerable.Range(1, pageCount)
            .Where(page => !pagesWithEmbeddedImages.Contains(page))
            .ToArray();

        if (pagesNeedingFallback.Length > 0)
        {
            var renderedPages = await _pageRenderer.RenderAsync(
                filePath, maximumPages, cancellationToken, pagesNeedingFallback);
            embeddedImages.AddRange(renderedPages);
            renderedFallbackUsed = true;
        }

        return new PdfImportSourceResult(text, embeddedImages, renderedFallbackUsed);
    }
}
