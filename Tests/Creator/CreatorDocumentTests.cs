using OpenExamSuite.Creator.Engine.Models;
using OpenExamSuite.Creator.Engine.Services;

namespace ProfessionalHub.Tests.Creator;

public sealed class CreatorDocumentTests
{
    private static CreatorDocument CreateDocument() => new(null!, null!);

    [Fact]
    public void NewDocument_CreatesAnEditableDocumentAndExamNode()
    {
        var document = CreateDocument();

        var result = document.NewDocument();

        Assert.True(result.Success);
        Assert.True(document.HasDocument);
        Assert.False(document.IsDirty);
        Assert.Contains(document.Nodes.Values, node => node.Type == NodeType.Exam);
    }

    [Fact]
    public void AddSectionAndQuestion_PreservesHierarchyAndSelection()
    {
        var document = CreateDocument();
        document.NewDocument();

        var section = document.AddSection("General");
        var question = document.AddQuestion(section.Id);

        Assert.Single(document.Exam.Sections);
        Assert.Single(document.Exam.Sections[0].Questions);
        Assert.Equal(NodeType.Question, document.Nodes[question.Id].Type);
        Assert.Equal(section.Id, document.Nodes[question.Id].ParentId);
        Assert.Equal(question.Id, document.SelectedNodeId);
        Assert.True(document.CanUndo);
    }

    [Fact]
    public void DeleteQuestion_LeavesItsSectionIntact()
    {
        var document = CreateDocument();
        document.NewDocument();
        var section = document.AddSection("General");
        var question = document.AddQuestion(section.Id);

        document.DeleteNode(question.Id);

        Assert.Single(document.Exam.Sections);
        Assert.Empty(document.Exam.Sections[0].Questions);
        Assert.DoesNotContain(document.Nodes.Values, node => node.Id == question.Id);
    }

    [Fact]
    public void CloseDocument_ReturnsToStartStateAndClearsNodes()
    {
        var document = CreateDocument();
        document.NewDocument();
        document.AddSection("General");

        document.CloseDocument();

        Assert.False(document.HasDocument);
        Assert.Empty(document.Nodes);
        Assert.Null(document.SelectedNodeId);
        Assert.Empty(document.Problems);
    }
}