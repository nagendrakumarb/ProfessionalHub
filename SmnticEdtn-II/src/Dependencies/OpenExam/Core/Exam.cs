using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Serialization;
using ProtoBuf;

namespace OpenExamSuite.Shared;

/// <summary>
/// Matches Newtonsoft.Json: <c>char[]</c> is serialized as a JSON string, not a JSON array.
/// </summary>
public sealed class CharArrayAsStringConverter : JsonConverter<char[]>
{
    public override char[]? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return null;
            case JsonTokenType.String:
                var s = reader.GetString();
                return string.IsNullOrEmpty(s) ? [] : s.ToCharArray();
            case JsonTokenType.StartArray:
                var list = new List<char>();
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    if (reader.TokenType == JsonTokenType.String)
                    {
                        var cs = reader.GetString();
                        if (!string.IsNullOrEmpty(cs))
                            list.Add(cs[0]);
                    }
                    else if (reader.TokenType == JsonTokenType.Number)
                        list.Add((char)reader.GetInt32());
                }

                return list.ToArray();
            default:
                throw new JsonException($"Unexpected token parsing char[]: {reader.TokenType}.");
        }
    }

    public override void Write(Utf8JsonWriter writer, char[]? value, JsonSerializerOptions options)
    {
        if (value == null)
            writer.WriteNullValue();
        else
            writer.WriteStringValue(new string(value));
    }
}

[Serializable]
[ProtoContract]
public class Exam
{
    [ProtoIgnore]
    public int NumberOfQuestions => Sections.Sum(s => s.Questions.Count);

    [ProtoMember(1)]
    public Properties Properties { get; set; } = new();

    [ProtoMember(2)]
    public List<Section> Sections { get; set; } = [];

    // Methods
    public void AddSection(string sectionName)
    {
        var section = Sections.FirstOrDefault(s => s.Title == sectionName);
        if (section == null)
        {
            section = new Section { Title = sectionName };
            Sections.Add(section);
        }
    }

    public void RemoveSection(string sectionName)
    {
        var section = Sections.FirstOrDefault(s => s.Title == sectionName);
        if (section != null)
            Sections.Remove(section);
    }

    public void AddQuestion(string sectionName, Question question)
    {
        var section = Sections.FirstOrDefault(s => s.Title == sectionName);
        if (section == null)
        {
            section = new Section
            {
                Title = sectionName
            };
            Sections.Add(section);
        }

        question.No = 1;
        section.Questions.Add(question);
    }

    public void RemoveQuestion(string sectionName, Question question)
    {
        var section = Sections.FirstOrDefault(s => s.Title == sectionName);
        section?.Questions.Remove(question);
    }
}

[Serializable]
[ProtoContract]
public class Properties
{
    [ProtoMember(1)]
    public string Title { get; set; } = string.Empty;

    [ProtoMember(2)]
    public string Code { get; set; } = string.Empty;

    [ProtoMember(3)]
    public int Version { get; set; }

    [ProtoMember(4)]
    public double Passmark { get; set; }

    [ProtoMember(5)]
    public int TimeLimit { get; set; }

    [ProtoMember(6)]
    public string Instructions { get; set; } = string.Empty;

    [ProtoMember(7)]
    public bool HideAnswers { get; set; }

    // Stable identity and the canonical per-exam question-bank version.
    [ProtoMember(19)] public string ExamId { get; set; } = string.Empty;
    [ProtoMember(20)] public string QuestionBankId { get; set; } = string.Empty;
    [ProtoMember(21)] public int QuestionBankVersion { get; set; } = 1;

    // Creator-authored real-exam policy. These fields travel with the published .oef file.
    [ProtoMember(8)] public int MinimumAdvanceSchedulingHours { get; set; } = 24;
    [ProtoMember(9)] public int FailureCooldownHours { get; set; } = 24;
    [ProtoMember(10)] public int RequiredPracticeAttempts { get; set; } = 2;
    [ProtoMember(11)] public double MinimumPracticePassRatePercent { get; set; } = 70;
    [ProtoMember(12)] public int CancellationCutoffHours { get; set; } = 24;
    [ProtoMember(13)] public int NoShowGraceMinutes { get; set; } = 15;
    [ProtoMember(14)] public bool AllowPassedRetake { get; set; }
    [ProtoMember(15)] public int MaximumReschedules { get; set; } = 1;
    [ProtoMember(16)] public int MaximumFailedRetakes { get; set; } = 2;

    // Optional while drafting. Publishing and candidate access require a published provider.
    [ProtoMember(17)] public string ProviderId { get; set; } = string.Empty;
    [ProtoMember(18)] public string ProviderName { get; set; } = string.Empty;

    // Optional exam blueprint. "QuestionCount" uses section targets; "Weight" allocates the
    // configured total using largest-remainder rounding.
    [ProtoMember(22)] public string BlueprintAllocationMode { get; set; } = "QuestionCount";
    [ProtoMember(23)] public int BlueprintQuestionCount { get; set; }
}

[Serializable]
[ProtoContract]
public class Section
{
    [ProtoMember(3)] public string Id { get; set; } = string.Empty;

    [ProtoMember(1)]
    public string Title { get; set; } = string.Empty;

    [ProtoMember(2)]
    public List<Question> Questions { get; set; } = [];

    [ProtoMember(4)] public int BlueprintQuestionCount { get; set; }
    [ProtoMember(5)] public double BlueprintWeightPercent { get; set; }
    [ProtoMember(6)] public double FoundationalDifficultyPercent { get; set; }
    [ProtoMember(7)] public double IntermediateDifficultyPercent { get; set; }
    [ProtoMember(8)] public double AdvancedDifficultyPercent { get; set; }

    public override string ToString()
    {
        return Title;
    }
}

[Serializable]
[ProtoContract]
public class Question
{
    // IDs are independent of display number and position.
    [ProtoMember(9)] public string Id { get; set; } = string.Empty;
    [ProtoMember(10)] public string Pool { get; set; } = "Unassigned";
    [ProtoMember(11)] public string Difficulty { get; set; } = "Intermediate";
    [ProtoMember(12)] public string QuestionType { get; set; } = "SingleChoice";
    [ProtoMember(13)] public string Objective { get; set; } = string.Empty;
    [ProtoMember(14)] public string Tags { get; set; } = string.Empty;
    [ProtoMember(15)] public double Marks { get; set; } = 1;
    [ProtoMember(16)] public bool IsActive { get; set; } = true;
    [ProtoMember(17)] public double NegativeMarks { get; set; }

    [ProtoMember(1)]
    public int No { get; set; }

    [ProtoMember(2)]
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// Persisted image bytes. Serialized as <c>Image</c> in JSON and <c>ImageBytes</c> in XML
    /// to preserve existing file formats.
    /// </summary>
    [ProtoMember(3)]
    [JsonPropertyName("Image")]
    [XmlElement("ImageBytes")]
    public byte[]? ImageData { get; set; }

    [ProtoMember(4)]
    public char Answer { get; set; }

    [ProtoMember(5)]
    public bool IsMultipleChoice { get; set; }

    [ProtoMember(6)]
    [JsonConverter(typeof(CharArrayAsStringConverter))]
    public char[] Answers { get; set; } = [];

    [ProtoMember(7)]
    public List<Option> Options { get; set; } = [];

    [ProtoMember(8)]
    public string Explanation { get; set; } = string.Empty;

    // Creator import provenance. Empty for manually authored or legacy questions.
    [ProtoMember(18)]
    public string ImportIdentity { get; set; } = string.Empty;
}

[Serializable]
[ProtoContract]
public class Option
{
    [ProtoMember(1)]
    public char Alphabet { get; set; }

    [ProtoMember(2)]
    public string Text { get; set; } = string.Empty;

    /// <summary>Optional image associated with this option.</summary>
    [ProtoMember(3)]
    [JsonPropertyName("Image")]
    [XmlElement("ImageBytes")]
    public byte[]? ImageData { get; set; }
}
