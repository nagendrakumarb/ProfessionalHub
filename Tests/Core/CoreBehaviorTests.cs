using OpenExamSuite.Shared;
using OpenExamSuite.Shared.Enums;
using OpenExamSuite.Shared.Models;
using OpenExamSuite.Shared.Services;

namespace OpenExamSuite.Core.Tests;
public sealed class CoreBehaviorTests {
[Fact] public void ExamEditor_AddsAndRenamesSections(){var editor=new ExamEditor();var exam=new Exam();editor.AddSection(exam,"Before");editor.RenameSection(exam,"Before","After");Assert.Single(exam.Sections);Assert.Equal("After",exam.Sections[0].Title);}
[Fact] public void ExamEditor_AddsQuestionAndRenumbersAfterRemoval(){var editor=new ExamEditor();var exam=new Exam();editor.AddSection(exam,"A");editor.AddQuestion(exam,"A",new Question{Text="one"});editor.AddQuestion(exam,"A",new Question{Text="two"});editor.RemoveQuestion(exam,"A",1);Assert.Single(exam.Sections[0].Questions);Assert.Equal(1,exam.Sections[0].Questions[0].No);Assert.Equal("two",exam.Sections[0].Questions[0].Text);}
[Theory][InlineData(7,10,700)][InlineData(5,0,0)][InlineData(5,-1,0)][InlineData(6,5,1000)] public void Scorer_NormalizesAndClamps(double earned,double total,double expected){Assert.Equal(expected,new Scorer().ComputeNormalizedScore(earned,total));}
[Fact] public void UndoRedo_TracksChanges(){var history=new UndoRedo();var change=new ChangeRepresentationObject{Action=ActionType.Add,SectionTitle="A"};history.Push(change);Assert.NotNull(history.Undo());Assert.NotNull(history.Redo());}
}