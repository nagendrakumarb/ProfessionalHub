using OpenExamSuite.Shared; using ProfessionalHub.Services; using ProfessionalHub.Models;
namespace ProfessionalHub.Tests;
public sealed class ProfessionalHubReadinessAndImportTests {
[Fact] public void EmptyExam_IsNotReadyForRealExam(){var exam=new Exam{Properties=new Properties{Title="Draft"}};Assert.Contains(ExamReadinessValidator.Validate(exam),x=>x.Code=="empty-exam");}
[Fact] public void MissingTitle_IsReported(){var exam=new Exam{Properties=new Properties{Title=""}};Assert.Contains(ExamReadinessValidator.Validate(exam),x=>x.Code=="exam-title"&&x.QuestionNumber is null);}
[Fact] public void ReadinessFormat_ExplainsBlocker(){var issues=ExamReadinessValidator.Validate(new Exam{Properties=new Properties{Title=""}});Assert.Contains("not ready for a real exam",ExamReadinessValidator.Format(issues),StringComparison.OrdinalIgnoreCase);}
[Fact] public void ImageValidation_RejectsRenamedUnsupportedImage(){var png=new byte[]{137,80,78,71,13,10,26,10};Assert.Throws<InvalidDataException>(()=>ImportFileValidator.ValidateDocument(png,"scan.pdf"));}
[Fact] public void ImageValidation_AcceptsPngSignature(){var png=new byte[]{137,80,78,71,13,10,26,10};Assert.Equal(".png",ImportFileValidator.ValidateImage(png,"image.png"));}
}
[Fact]
public void NotepadAppliedJobFingerprint_IsStableWhenRecordFieldsChange(){
 var first=new NormalizedJob("notepad:row-1","Developer","Acme","Remote","","Description one","","Notepad");
 var edited=first with { Title="Senior Developer", Company="Contoso", Location="Hybrid", Description="Description two" };
 Assert.Equal(JobApplicationStore.Fingerprint(first),JobApplicationStore.Fingerprint(edited));
}
