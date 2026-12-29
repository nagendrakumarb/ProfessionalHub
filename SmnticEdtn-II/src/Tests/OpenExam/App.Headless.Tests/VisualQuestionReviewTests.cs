using Avalonia.Controls;
using Avalonia.Headless;
using OpenExamSuite.Creator.Engine.Services;
using OpenExamSuite.Creator.Services;
using OpenExamSuite.Creator.ViewModels;
using OpenExamSuite.Creator.Views.Dialogs;
using Xunit;

namespace OpenExamSuite.App.Headless.Tests;

public sealed class VisualQuestionReviewTests
{
    [Fact]
    public void VisualOnlyQuestionDisplaysOriginalImageInReview()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(CreatorHeadlessEntry));
        session.Dispatch(() =>
        {
            var bytes = Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
            var image = new ImportedQuestionImage(bytes, ImportImageTarget.Question, SourcePage: 1);
            var record = new DocumentImportRecord(1, "", true, [], [], [], "PDF page 1")
            {
                RecordId = "visual-1", Representation = "visual_only", Images = [image]
            };
            var progressive = new ProgressiveQuestionRecord(
                record.Ordinal, record.Text, record.Options, record.Answers,
                record.Explanations, record.SourceLocation, record.RequiresHumanReview, record.Images);
            var draft = new BulkQuestionImportCoordinator()
                .PreviewFromProgressiveRecords("sample.pdf", [progressive], []).Drafts.Single();
            Assert.Equal(bytes, draft.Images.Single().Data);
            var item = new TaskCenterQuestionItem(record.RecordId, record, draft);
            var window = new TaskCenterWindow([item], () => { }, () => { }, () => { }, () => { });
            try
            {
                window.Show();
                window.FindControl<ListBox>("QuestionList")!.SelectedIndex = 0;
                var host = window.FindControl<StackPanel>("EditorHost")!;
                Predicate<Border> containsOriginalImage =
                    border => border.Child is Image { Source: not null };
                Assert.Contains(host.Children.OfType<Border>(), containsOriginalImage);
            }
            finally { window.Close(); }
            return Task.CompletedTask;
        }, CancellationToken.None);
    }
}
