using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Interactivity;
using Avalonia.Input;
using OpenExamSuite.Creator.Engine.Services;

namespace OpenExamSuite.Creator.Views.Dialogs;

public partial class BulkImportReviewDialog : Window
{
    public List<BulkQuestionDraft> Drafts { get; }

    public BulkImportReviewDialog(BulkImportPreview preview)
    {
        InitializeComponent();
        Drafts = preview.Drafts.ToList();
        SourceLabel.Text = preview.SourceName;

        var unassignedImageCount = preview.UnassignedDocumentImages.Count
            + preview.UnassignedPdfImages.Count;
        var imageOnlyCount = Drafts.Count(draft => string.IsNullOrWhiteSpace(draft.Text)
            && draft.Images.Any(image => image.Target == ImportImageTarget.Question));
        SummaryLabel.Text = imageOnlyCount == Drafts.Count && Drafts.Count > 0
            ? $"{Drafts.Count} image questions found. Deselect any image you do not want to import."
            : $"{Drafts.Count} questions found. Check the wording and answers, make corrections where needed, then import.";
        if (unassignedImageCount > 0)
            SummaryLabel.Text += $" {unassignedImageCount} image(s) could not be safely matched to a question.";
        if (preview.Warnings.Count > 0)
            SummaryLabel.Text += Environment.NewLine + string.Join(
                Environment.NewLine, preview.Warnings.Select(warning => $"• {warning}"));

        foreach (var (draft, index) in Drafts.Select((draft, index) => (draft, index)))
            DraftHost.Children.Add(CreateDraftCard(draft, index));
    }

    private void UpdateSelectionSummary()
    {
        var selected = Drafts.Count(draft => draft.IsSelected);
        SummaryLabel.Text = $"{selected} of {Drafts.Count} questions selected.";
    }

    private void SelectAll_Click(object? sender, RoutedEventArgs e)
    {
        foreach (var draft in Drafts) draft.IsSelected = true;
        RefreshSelectionControls();
    }

    private void DeselectAll_Click(object? sender, RoutedEventArgs e)
    {
        foreach (var draft in Drafts) draft.IsSelected = false;
        RefreshSelectionControls();
    }

    private void InvertSelection_Click(object? sender, RoutedEventArgs e)
    {
        foreach (var draft in Drafts) draft.IsSelected = !draft.IsSelected;
        RefreshSelectionControls();
    }

    private void RefreshSelectionControls()
    {
        DraftHost.Children.Clear();
        foreach (var (draft, index) in Drafts.Select((draft, index) => (draft, index)))
            DraftHost.Children.Add(CreateDraftCard(draft, index));
        UpdateSelectionSummary();
    }

    public List<BulkQuestionDraft> SelectedDrafts => Drafts.Where(draft => draft.IsSelected).ToList();

    private static Control CreateDraftCard(BulkQuestionDraft draft, int index)
    {
        var panel = new StackPanel { Spacing = 12 };

        var heading = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        heading.Children.Add(new StackPanel
        {
            Spacing = 3,
            Children =
            {
                new TextBlock { Text = $"QUESTION {index + 1}", Classes = { "label" } },
                new TextBlock { Text = draft.SourceName, Classes = { "caption" } }
            }
        });
        var status = new Border
        {
            Classes = { "chip" },
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = draft.RequiresHumanReview ? "CHECK THIS QUESTION" : "READY TO EDIT" }
        };
        Grid.SetColumn(status, 1);
        heading.Children.Add(status);
        panel.Children.Add(heading);

        var isImageOnly = string.IsNullOrWhiteSpace(draft.Text)
            && draft.Images.Any(image => image.Target == ImportImageTarget.Question);
        var include = new CheckBox
        {
            Content = "Include this question",
            IsChecked = draft.IsSelected,
            VerticalAlignment = VerticalAlignment.Center
        };
        include.IsCheckedChanged += (_, _) => { draft.IsSelected = include.IsChecked == true; UpdateSelectionSummary(); };
        panel.Children.Add(include);

        if (isImageOnly)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "The image itself is the complete question. No wording, options or answer are required.",
                Classes = { "caption" },
                TextWrapping = TextWrapping.Wrap
            });

            foreach (var image in draft.Images.Where(image => image.Target == ImportImageTarget.Question))
            {
                using var stream = new MemoryStream(image.Data, writable: false);
                var bitmap = new Bitmap(stream);
                panel.Children.Add(new Border
                {
                    Classes = { "option" },
                    Padding = new Thickness(8),
                    Child = new Image
                    {
                        Source = bitmap,
                        MaxWidth = 900,
                        MaxHeight = 460,
                        Stretch = Stretch.Uniform,
                        HorizontalAlignment = HorizontalAlignment.Center
                    }
                });
            }

            return new Border { Classes = { "card" }, Child = panel };
        }
        if (!string.IsNullOrWhiteSpace(draft.SourceLocation))
            panel.Children.Add(new TextBlock
            {
                Text = $"Source: {draft.SourceLocation}",
                Classes = { "caption" },
                TextWrapping = TextWrapping.Wrap
            });

        if (!string.IsNullOrWhiteSpace(draft.Topic))
        {
            panel.Children.Add(CreateLabel("Topic"));
            var topic = new TextBox
            {
                Text = draft.Topic,
                Watermark = "Enter a topic (optional)…"
            };
            topic.TextChanged += (_, _) => draft.Topic = topic.Text ?? string.Empty;
            panel.Children.Add(topic);
        }

        panel.Children.Add(CreateLabel("Question"));
        var question = new TextBox
        {
            Text = draft.Text,
            AcceptsReturn = true,
            MinHeight = 82,
            TextWrapping = TextWrapping.Wrap,
            Watermark = "Enter the question statement…"
        };
        question.TextChanged += (_, _) => draft.Text = question.Text ?? string.Empty;
        panel.Children.Add(question);

        panel.Children.Add(CreateLabel("Answer options"));
        var optionsHost = new StackPanel { Spacing = 8 };
        void RenderOptions()
        {
            optionsHost.Children.Clear();
            if (draft.Options.Count == 0)
            {
                optionsHost.Children.Add(new Border
                {
                    Classes = { "option" },
                    Padding = new Thickness(14),
                    Child = new TextBlock
                    {
                        Text = "No answer choices were found in the source. Add the choices here; none will be invented.",
                        Classes = { "caption" },
                        TextWrapping = TextWrapping.Wrap
                    }
                });
            }

            for (var optionIndex = 0; optionIndex < draft.Options.Count; optionIndex++)
            {
                var capturedIndex = optionIndex;
                var option = draft.Options[capturedIndex];
                var optionText = new TextBox
                {
                    Text = option.Text,
                    Watermark = $"Enter option {option.Key}…",
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                optionText.TextChanged += (_, _) =>
                {
                    if (capturedIndex < draft.Options.Count)
                        draft.Options[capturedIndex] = (option.Key, optionText.Text ?? string.Empty);
                };

                var letter = new Border
                {
                    Classes = { "letter" },
                    Child = new TextBlock { Text = option.Key }
                };
                var remove = new Button
                {
                    Content = "Remove option",
                    Classes = { "quiet" },
                    VerticalAlignment = VerticalAlignment.Center
                };
                remove.Click += (_, _) =>
                {
                    if (capturedIndex >= draft.Options.Count) return;
                    draft.Options.RemoveAt(capturedIndex);
                    for (var i = 0; i < draft.Options.Count; i++)
                    {
                        var key = ((char)('A' + i)).ToString();
                        draft.Options[i] = (key, draft.Options[i].Text);
                    }
                    RenderOptions();
                };
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("34,*,Auto"), ColumnSpacing = 10 };
                row.Children.Add(letter);
                Grid.SetColumn(optionText, 1);
                row.Children.Add(optionText);
                Grid.SetColumn(remove, 2);
                row.Children.Add(remove);
                optionsHost.Children.Add(new Border { Classes = { "option" }, Child = row });
            }
        }

        RenderOptions();
        var addOption = new Button
        {
            Content = "Add answer option",
            Classes = { "quiet" },
            HorizontalAlignment = HorizontalAlignment.Left
        };
        addOption.Click += (_, _) =>
        {
            var key = ((char)('A' + draft.Options.Count)).ToString();
            draft.Options.Add((key, string.Empty));
            RenderOptions();
        };
        panel.Children.Add(optionsHost);
        panel.Children.Add(addOption);

        panel.Children.Add(CreateLabel("Correct answer(s)"));
        var answer = new TextBox
        {
            Text = draft.Answer,
            Watermark = "Example: A, C — leave blank if the source does not specify"
        };
        answer.TextChanged += (_, _) => draft.Answer = answer.Text ?? string.Empty;
        panel.Children.Add(answer);

        panel.Children.Add(CreateLabel("Explanation (optional)"));
        var explanation = new TextBox
        {
            Text = draft.Explanation,
            AcceptsReturn = true,
            MinHeight = 64,
            TextWrapping = TextWrapping.Wrap,
            Watermark = "Add or correct the explanation…"
        };
        explanation.TextChanged += (_, _) => draft.Explanation = explanation.Text ?? string.Empty;
        panel.Children.Add(explanation);

        panel.Children.Add(new TextBlock
        {
            Text = draft.Images.Count == 0
                ? "No image associated with this question"
                : $"{draft.Images.Count} source image(s) attached",
            Classes = { "caption" }
        });

        return new Border { Classes = { "card" }, Child = panel };
    }

    private static TextBlock CreateLabel(string text) =>
        new() { Text = text, Classes = { "strong" } };

    private void ReviewScrollViewer_KeyDown(object? sender, KeyEventArgs e)
    {
        // Keep normal cursor/navigation behavior when editing question fields.
        if (e.Source is TextBox || sender is not ScrollViewer scrollViewer)
            return;

        var current = scrollViewer.Offset;
        var maxOffset = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
        var pageStep = Math.Max(80, scrollViewer.Viewport.Height * 0.85);
        var nextOffset = e.Key switch
        {
            Key.Up => current.Y - 48,
            Key.Down => current.Y + 48,
            Key.PageUp => current.Y - pageStep,
            Key.PageDown => current.Y + pageStep,
            Key.Home => 0,
            Key.End => maxOffset,
            _ => double.NaN
        };

        if (double.IsNaN(nextOffset))
            return;

        scrollViewer.Offset = new Vector(current.X, Math.Clamp(nextOffset, 0, maxOffset));
        e.Handled = true;
    }

    private void Import_Click(object? sender, RoutedEventArgs e)
    {
        var selectedDrafts = SelectedDrafts;
        if (selectedDrafts.Count == 0)
        {
            SummaryLabel.Text = "Select at least one question to import.";
            return;
        }

        if (selectedDrafts.Any(draft => string.IsNullOrWhiteSpace(draft.Text)
            && !draft.Images.Any(image => image.Target == ImportImageTarget.Question)))
        {
            SummaryLabel.Text = "A selected question needs either question text or an attached question image.";
            return;
        }

        Drafts.Clear();
        Drafts.AddRange(selectedDrafts);
        Close(true);
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e) => Close(false);
}