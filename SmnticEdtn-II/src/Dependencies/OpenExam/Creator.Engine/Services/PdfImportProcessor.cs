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

        if (embeddedImages.Count == 0)
        {
            embeddedImages.AddRange(await _pageRenderer.RenderAsync(
                filePath, maximumPages, cancellationToken));
            renderedFallbackUsed = true;
        }
        else
        {
            var pagesWithEmbeddedImages = embeddedImages
                .Where(image => image.SourcePage.HasValue)
                .Select(image => image.SourcePage!.Value)
                .ToHashSet();

            // Preserve vector-only pages in mixed PDFs without duplicating pages that
            // already yielded embedded image objects.
            var renderedPages = await _pageRenderer.RenderAsync(
                filePath, maximumPages, cancellationToken);
            var missingPageFallbacks = renderedPages
                .Where(page => page.SourcePage.HasValue
                    && !pagesWithEmbeddedImages.Contains(page.SourcePage.Value));
            embeddedImages.AddRange(missingPageFallbacks);
            renderedFallbackUsed = missingPageFallbacks.Any();
        }

        return new PdfImportSourceResult(text, embeddedImages, renderedFallbackUsed);
    }
}
