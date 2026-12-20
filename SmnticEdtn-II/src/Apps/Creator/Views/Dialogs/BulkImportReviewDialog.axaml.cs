using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Interactivity;
using OpenExamSuite.Creator.Engine.Services;
using Avalonia;

namespace OpenExamSuite.Creator.Views.Dialogs;

public partial class BulkImportReviewDialog : Window
{
    public IReadOnlyList<BulkQuestionDraft> Drafts { get; }

    public BulkImportReviewDialog(BulkImportPreview preview)
    {
        InitializeComponent();
        Drafts = preview.Drafts.ToList();
        SourceLabel.Text = preview.SourceName;
        var unassignedImageCount = preview.UnassignedDocumentImages.Count
            + preview.UnassignedPdfImages.Count;
        SummaryLabel.Text = $"{Drafts.Count} draft(s) detected. Review the extracted text and answers.";
        if (unassignedImageCount > 0)
            SummaryLabel.Text += $" {unassignedImageCount} image(s) remain unassigned because the source did not establish a safe question relationship.";
        if (preview.Warnings.Count > 0)
            SummaryLabel.Text += Environment.NewLine + string.Join(
                Environment.NewLine,
                preview.Warnings.Select(warning => $"• {warning}"));
        foreach (var (draft, index) in Drafts.Select((draft, index) => (draft, index)))
        {
            var borderBrush = Application.Current?.FindResource("BorderBrush") is IBrush resolvedBrush
                ? resolvedBrush
                : Brushes.Gray;
            var card = new Border
            {
                Padding = new Avalonia.Thickness(14),
                CornerRadius = new Avalonia.CornerRadius(8),
                BorderThickness = new Avalonia.Thickness(1),
                BorderBrush = borderBrush
            };
            var panel = new StackPanel { Spacing = 7 };
            panel.Children.Add(new TextBlock { Text = $"Question {index + 1} · {draft.SourceName}", FontWeight = FontWeight.SemiBold });
            panel.Children.Add(new TextBlock { Text = "Question text" });
            var question = new TextBox { Text = draft.Text, AcceptsReturn = true, MinHeight = 62, TextWrapping = TextWrapping.Wrap };
            question.TextChanged += (_, _) => draft.Text = question.Text ?? string.Empty;
            panel.Children.Add(question);
            panel.Children.Add(new TextBlock { Text = "Options (one per line: A. option text)" });
            var options = new TextBox { Text = string.Join(Environment.NewLine, draft.Options.Select(option => $"{option.Key}. {option.Text}")), AcceptsReturn = true, MinHeight = 70, TextWrapping = TextWrapping.Wrap };
            options.TextChanged += (_, _) =>
            {
                draft.Options.Clear();
                foreach (var line in (options.Text ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    var dot = line.IndexOf('.');
                    if (dot > 0 && dot <= 2)
                    {
                        var key = line[..dot].Trim().Trim('(', ')');
                        var value = line[(dot + 1)..].Trim();
                        if (key.Length == 1 && char.IsLetter(key[0]) && value.Length > 0)
                            draft.Options.Add((key.ToUpperInvariant(), value));
                    }
                }
            };
            panel.Children.Add(options);
            panel.Children.Add(new TextBlock { Text = "Correct answer(s) — leave blank if not stated in source" });
            var answer = new TextBox { Text = draft.Answer };
            answer.TextChanged += (_, _) => draft.Answer = answer.Text ?? string.Empty;
            panel.Children.Add(answer);
            panel.Children.Add(new TextBlock { Text = "Explanation" });
            var explanation = new TextBox { Text = draft.Explanation, AcceptsReturn = true, MinHeight = 48, TextWrapping = TextWrapping.Wrap };
            explanation.TextChanged += (_, _) => draft.Explanation = explanation.Text ?? string.Empty;
            panel.Children.Add(explanation);
            var imageCount = draft.Images.Count;
            panel.Children.Add(new TextBlock { Text = imageCount == 0 ? "No image attached" : $"{imageCount} image(s) attached to this question", Foreground = Brushes.Gray });
            card.Child = panel;
            DraftHost.Children.Add(card);
        }
    }

    private void Import_Click(object? sender, RoutedEventArgs e)
    {
        if (Drafts.Any(draft => string.IsNullOrWhiteSpace(draft.Text) && draft.Images.Count == 0))
            return;
        Close(true);
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e) => Close(false);
}