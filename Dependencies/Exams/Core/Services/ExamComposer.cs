using OpenExamSuite.Shared.Interfaces;
using OpenExamSuite.Shared.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenExamSuite.Shared.Services;

public class ExamComposer : IExamComposer
{
    public SelectionResult SelectSections(Exam exam, IEnumerable<Section> selectedSections)
    {
        var sections = selectedSections.Select(CloneSection).ToList();
        var questions = sections.SelectMany(s => s.Questions).ToList();
        return new SelectionResult(sections, questions);
    }

    public SelectionResult SelectFixedQuestions(Exam exam, int questionCount)
    {
        if (questionCount <= 0 || exam.Sections.Count == 0)
            return new SelectionResult([], []);

        var selectedSections = new List<Section>();
        var remaining = questionCount;

        foreach (var section in exam.Sections)
        {
            if (remaining <= 0)
                break;

            if (section.Questions.Count <= remaining)
            {
                selectedSections.Add(CloneSection(section));
                remaining -= section.Questions.Count;
            }
            else
            {
                selectedSections.Add(new Section
                {
                    Id = section.Id,
                    Title = section.Title,
                    BlueprintQuestionCount = section.BlueprintQuestionCount,
                    BlueprintWeightPercent = section.BlueprintWeightPercent,
                    FoundationalDifficultyPercent = section.FoundationalDifficultyPercent,
                    IntermediateDifficultyPercent = section.IntermediateDifficultyPercent,
                    AdvancedDifficultyPercent = section.AdvancedDifficultyPercent,
                    Questions = section.Questions.Take(remaining).Select(CloneQuestion).ToList()
                });
                remaining = 0;
            }
        }

        var selectedQuestions = selectedSections.SelectMany(s => s.Questions).ToList();
        return new SelectionResult(selectedSections, selectedQuestions);
    }

    public SelectionResult SelectRandomQuestions(Exam exam, int questionCount, int seed)
    {
        if (questionCount <= 0 || exam.Sections.Count == 0)
            return new SelectionResult([], []);

        var random = new Random(seed);
        var sourceQuestions = exam.Sections
            .SelectMany((section, sectionIndex) => section.Questions.Select(question => (SectionIndex: sectionIndex, Question: question)))
            .ToList();
        var count = Math.Min(questionCount, sourceQuestions.Count);

        // Keep section membership alongside each clone. The section lists and the presented
        // question list must contain the same instances so section grading remains correct.
        var pairs = sourceQuestions
            .Select(item => (item.SectionIndex, Clone: CloneQuestion(item.Question)))
            .ToList();

        // Fisher-Yates shuffle of the full pool, then take the prefix.
        for (int i = pairs.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (pairs[i], pairs[j]) = (pairs[j], pairs[i]);
        }

        var selectedPairs = pairs.Take(count).ToList();
        var selectedQuestions = selectedPairs.Select(p => p.Clone).ToList();
        var selectedSections = selectedPairs
            .GroupBy(p => p.SectionIndex)
            .OrderBy(group => group.Key)
            .Select(group => new Section
            {
                Id = exam.Sections[group.Key].Id,
                Title = exam.Sections[group.Key].Title,
                BlueprintQuestionCount = exam.Sections[group.Key].BlueprintQuestionCount,
                BlueprintWeightPercent = exam.Sections[group.Key].BlueprintWeightPercent,
                FoundationalDifficultyPercent = exam.Sections[group.Key].FoundationalDifficultyPercent,
                IntermediateDifficultyPercent = exam.Sections[group.Key].IntermediateDifficultyPercent,
                AdvancedDifficultyPercent = exam.Sections[group.Key].AdvancedDifficultyPercent,
                Questions = group.Select(p => p.Clone).ToList()
            })
            .ToList();

        return new SelectionResult(selectedSections, selectedQuestions);
    }

    private static Question CloneQuestion(Question question)
    {
        return new Question
        {
            Id = question.Id,
            Pool = question.Pool,
            Difficulty = question.Difficulty,
            QuestionType = question.QuestionType,
            Objective = question.Objective,
            Tags = question.Tags,
            Marks = question.Marks,
            IsActive = question.IsActive,
            NegativeMarks = question.NegativeMarks,
            No = question.No,
            Text = question.Text,
            ImageData = question.ImageData?.ToArray(),
            Answer = question.Answer,
            IsMultipleChoice = question.IsMultipleChoice,
            Answers = question.Answers?.ToArray() ?? [],
            Options = question.Options.Select(o => new Option { Alphabet = o.Alphabet, Text = o.Text }).ToList(),
            Explanation = question.Explanation
        };
    }

    private static Section CloneSection(Section section)
    {
        return new Section
        {
            Id = section.Id,
            Title = section.Title,
            BlueprintQuestionCount = section.BlueprintQuestionCount,
            BlueprintWeightPercent = section.BlueprintWeightPercent,
            FoundationalDifficultyPercent = section.FoundationalDifficultyPercent,
            IntermediateDifficultyPercent = section.IntermediateDifficultyPercent,
            AdvancedDifficultyPercent = section.AdvancedDifficultyPercent,
            Questions = section.Questions.Select(CloneQuestion).ToList()
        };
    }
}
