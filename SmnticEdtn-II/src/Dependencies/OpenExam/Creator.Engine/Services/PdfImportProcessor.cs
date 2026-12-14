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

    public async Task<PdfImportSourceResult> ProcessAsync(
        string filePath,
        int maximumPages = 500,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        cancellationToken.ThrowIfCancellationRequested();

        var text = await _textExtractor.ExtractTextAsync(filePath, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        var embeddedImages = _textExtractor.ExtractPdfImages(filePath).ToList();
        var renderedFallbackUsed = false;
        int pageCount;
        using (var document = PdfDocument.Open(filePath))
            pageCount = document.NumberOfPages;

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
