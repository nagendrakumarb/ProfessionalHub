using OpenExamSuite.Shared; using ProfessionalHub.Services;
namespace ProfessionalHub.Tests;
public sealed class ProfessionalHubReadinessAndImportTests {
[Fact] public void EmptyExam_IsNotReadyForRealExam(){var exam=new Exam{Properties=new Properties{Title="Draft"}};Assert.Contains(ExamReadinessValidator.Validate(exam),x=>x.Code=="empty-exam");}
[Fact] public void MissingTitle_IsReported(){var exam=new Exam{Properties=new Properties{Title=""}};Assert.Contains(ExamReadinessValidator.Validate(exam),x=>x.Code=="exam-title"&&x.QuestionNumber is null);}
[Fact] public void ReadinessFormat_ExplainsBlocker(){var issues=ExamReadinessValidator.Validate(new Exam{Properties=new Properties{Title=""}});Assert.Contains("not ready for a real exam",ExamReadinessValidator.Format(issues),StringComparison.OrdinalIgnoreCase);}
[Fact] public void ImageValidation_RejectsRenamedUnsupportedImage(){var png=new byte[]{137,80,78,71,13,10,26,10};Assert.Throws<InvalidDataException>(()=>ImportFileValidator.ValidateDocument(png,"scan.pdf"));}
[Fact] public void ImageValidation_AcceptsPngSignature(){var png=new byte[]{137,80,78,71,13,10,26,10};Assert.Equal(".png",ImportFileValidator.ValidateImage(png,"image.png"));}
}