using OpenExamSuite.Creator.Engine.Models;
using OpenExamSuite.Creator.Engine.Services;
using OpenExamSuite.Shared.Utilities;
namespace OpenExamSuite.Creator.Engine.Tests;
public sealed class CreatorDocumentTests {
static CreatorDocument New()=>new(new Reader(),new Writer());
[Fact] public void NewDocument_InitializesWorkspace(){var d=New();var r=d.NewDocument();Assert.True(r.Success);Assert.True(d.HasDocument);Assert.False(d.IsDirty);Assert.Contains(d.Nodes.Values,n=>n.Type==NodeType.Exam);}
[Fact] public void AddSectionAndQuestion_CreatesValidTree(){var d=New();d.NewDocument();var s=d.AddSection("Assessment");var q=d.AddQuestion(s.Id);Assert.Equal(NodeType.Section,s.Type);Assert.Equal(NodeType.Question,q.Type);Assert.Equal(s.Id,d.Nodes[q.Id].ParentId);Assert.Equal(2,q.Question!.Options.Count);}
[Fact] public void QuestionEdit_CanBeUndoneAndRedone(){var d=New();d.NewDocument();var s=d.AddSection();var q=d.AddQuestion(s.Id);d.UpdateQuestionText(q.Id,"Edited");d.Undo();Assert.Equal(string.Empty,d.Nodes[q.Id].Question!.Text);Assert.True(d.CanRedo);d.Redo();Assert.Equal("Edited",d.Nodes[q.Id].Question!.Text);}
[Fact] public void DeleteQuestion_PreservesParentSection(){var d=New();d.NewDocument();var s=d.AddSection();var q=d.AddQuestion(s.Id);d.DeleteNode(q.Id);Assert.Empty(s.Section!.Questions);Assert.Contains(s.Id,d.Nodes.Keys);Assert.DoesNotContain(q.Id,d.Nodes.Keys);}
[Fact] public void MoveQuestion_PreservesQuestionAndChangesParent(){var d=New();d.NewDocument();var a=d.AddSection("A");var b=d.AddSection("B");var q=d.AddQuestion(a.Id);d.UpdateQuestionText(q.Id,"Move");d.MoveQuestion(q.Id,b.Id,0);Assert.Empty(a.Section!.Questions);Assert.Equal("Move",b.Section!.Questions.Single().Text);Assert.Equal(b.Id,d.Nodes[q.Id].ParentId);}
[Fact] public void SaveAndLoad_PreservesQuestionTextAndImage(){var p=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".oef");try{var d=New();d.NewDocument();var s=d.AddSection();var q=d.AddQuestion(s.Id);var bytes=new byte[]{1,2,3,4};d.UpdateQuestionText(q.Id,"Image question");d.UpdateQuestionImage(q.Id,bytes);Assert.True(d.Save(p).Success);var loaded=New();Assert.True(loaded.Load(p).Success);Assert.Equal("Image question",loaded.Exam.Sections[0].Questions[0].Text);Assert.Equal(bytes,loaded.Exam.Sections[0].Questions[0].ImageData);}finally{if(File.Exists(p))File.Delete(p);}}
[Fact] public void CloseDocument_ClearsSession(){var d=New();d.NewDocument();d.AddSection();d.CloseDocument();Assert.False(d.HasDocument);Assert.Empty(d.Nodes);Assert.Null(d.SelectedNodeId);}
}