using System.Text.Json;
using OmniFlow.MAF.Agents.ExamAuthoring;
using OmniFlow.MAF.Agents.Retrieval;
using OpenExamSuite.Shared;
using OpenExamSuite.Shared.Utilities;

namespace OmniFlow.MAF.Agents.ConsoleApp;

/// <summary>Console-side adapter from generic MAF question drafts to the Professional Hub .oef format.</summary>
public sealed class OefExamExporter
{
    public Exam ToOpenExam(
        AuthoredExamQuestionSet authored,
        string code,
        double passmark = 70,
        int timeLimitMinutes = 30)
    {
        ArgumentNullException.ThrowIfNull(authored);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ExamQuestionSetDraftValidator.Validate(authored.Draft, authored.Draft.Questions.Count, authored.Sources);
        if (passmark is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(passmark));
        if (timeLimitMinutes < 0) throw new ArgumentOutOfRangeException(nameof(timeLimitMinutes));

        var exam = new Exam
        {
            Properties = new Properties
            {
                Title = authored.Draft.Title,
                Code = code,
                Version = 1,
                Passmark = passmark,
                TimeLimit = timeLimitMinutes,
                Instructions = "Select the one best answer for each question.",
                HideAnswers = true,
            },
        };
        var section = new Section { Title = authored.Draft.Section };
        for (int index = 0; index < authored.Draft.Questions.Count; index++)
        {
            ExamQuestionDraft source = authored.Draft.Questions[index];
            section.Questions.Add(new Question
            {
                No = index + 1,
                Text = source.Text,
                IsMultipleChoice = false,
                Answer = source.CorrectOption.Trim()[0],
                Options = source.Options.Select(option => new Option
                {
                    Alphabet = option.Key.Trim()[0],
                    Text = option.Text,
                }).ToList(),
                Explanation = $"{source.Explanation} Sources: {string.Join(", ", source.SourceCitationIds.Select(FormatCitation))}",
            });
        }
        exam.Sections.Add(section);
        return exam;

        string FormatCitation(string citationId)
        {
            RagCitation source = authored.Sources.Single(item => item.CitationId == citationId);
            return $"{source.FileName} ({source.StartOffset}..{source.EndOffset})";
        }
    }

    public byte[] ToOefBytes(Exam exam)
    {
        ArgumentNullException.ThrowIfNull(exam);
        using var stream = new MemoryStream();
        ExamWriteResult writeResult = new Writer().ToOef(exam, stream);
        if (!writeResult.Success)
            throw new InvalidOperationException($"Could not serialize the .oef exam: {writeResult.Detail ?? writeResult.Error.ToString()}");
        return stream.ToArray();
    }

    public string ToProvenanceJson(AuthoredExamQuestionSet authored) =>
        JsonSerializer.Serialize(authored, new JsonSerializerOptions { WriteIndented = true });
}
