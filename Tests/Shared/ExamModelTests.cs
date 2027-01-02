using OpenExamSuite.Shared;
namespace OpenExamSuite.Shared.Tests;
public sealed class ExamModelTests {
[Fact] public void NewExam_HasDefaultPropertiesAndEmptySections(){var exam=new Exam();Assert.NotNull(exam.Properties);Assert.NotNull(exam.Sections);Assert.Empty(exam.Sections);Assert.Equal(0,exam.NumberOfQuestions);}
[Fact] public void QuestionAndOptionModels_PreserveQuestionContent(){var q=new Question{No=1,Text="Question",Answer='B',Answers=['B']};q.Options.Add(new Option{Alphabet='A',Text="No"});q.Options.Add(new Option{Alphabet='B',Text="Yes"});var section=new Section{Title="General",Questions=[q]};var exam=new Exam();exam.Sections.Add(section);Assert.Equal(1,exam.NumberOfQuestions);Assert.Equal("Question",exam.Sections[0].Questions[0].Text);Assert.Equal("Yes",exam.Sections[0].Questions[1-1].Options[1].Text);}
}