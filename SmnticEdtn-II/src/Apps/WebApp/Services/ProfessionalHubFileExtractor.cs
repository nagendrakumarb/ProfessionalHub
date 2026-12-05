using System.Text;
using ExcelDataReader;
using Microsoft.JSInterop;
using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>Browser-side adapters for all supported import formats; no server endpoint is used.</summary>
public sealed class ProfessionalHubFileExtractor(string extension,ResumeParserService resumeParser,IJSRuntime js,IngestionService ingestion) : IContextualFileContentExtractor
{
    public string Extension { get; }=extension.ToLowerInvariant();
    public ValueTask<FileExtraction> ExtractAsync(string fileName,ReadOnlyMemory<byte> bytes,CancellationToken cancellationToken=default)=>ExtractAsync(fileName,bytes,null,cancellationToken);
    public async ValueTask<FileExtraction> ExtractAsync(string fileName,ReadOnlyMemory<byte> memory,FileIngestionContext? context,CancellationToken cancellationToken=default)
    {
        cancellationToken.ThrowIfCancellationRequested();var bytes=memory.ToArray();if(bytes.Length==0)throw new InvalidDataException("The selected file is empty.");if(bytes.Length>15*1024*1024)throw new InvalidDataException("Choose a file no larger than 15 MB.");
        if(Extension is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp" or ".gif")
        {
            var detected=ImportFileValidator.DetectImageExtension(bytes)??throw new InvalidDataException("The selected file is not a supported image.");ImportFileValidator.ValidateImage(bytes,fileName);var ocr=await Recognize(bytes,detected,fileName,context);return Result(fileName,ocr,.8);
        }
        ImportFileValidator.ValidateDocument(bytes,fileName);
        if(Extension is ".txt" or ".csv")return Result(fileName,new UTF8Encoding(false,true).GetString(bytes));
        if(Extension is ".xls" or ".xlsx")return new FileExtraction(fileName,Extension,"",ReadWorkbook(bytes));
        if(Extension==".doc")return Result(fileName,ReadLegacyWord(bytes));
        if(Extension is ".docx" or ".pdf")
        {
            try{var parsed=await resumeParser.ParseAsync(new MemoryStream(bytes,writable:false),fileName);return Result(fileName,parsed.Text);}
            catch when(Extension==".pdf"){var ocr=await Recognize(bytes,Extension,fileName,context);return Result(fileName,ocr,.8);}
        }
        throw new NotSupportedException($"The {Extension} file format is not supported.");
    }
    private async Task<string> Recognize(byte[] bytes,string format,string name,FileIngestionContext? context)
    {
        var text=await js.InvokeAsync<string>("professionalHub.ocr.recognizeBytes",bytes,format,null,$"{context?.Module??"Document"} import",name,new{taskId=context?.TaskId??"",destination=context?.Destination??"",kind="Multi-format file extraction"});
        if(string.IsNullOrWhiteSpace(text))throw new InvalidDataException("OCR did not find readable text in this file.");return text;
    }
    private FileExtraction Result(string name,string text,double confidence=1){var parsed=ingestion.ParseText(text,Extension);return new FileExtraction(name,Extension,text,parsed.Rows,confidence);}
    private IReadOnlyList<IReadOnlyList<string>> ReadWorkbook(byte[] bytes)
    {
        using var stream=new MemoryStream(bytes,writable:false);using var reader=ExcelReaderFactory.CreateReader(stream);var rows=new List<IReadOnlyList<string>>();while(reader.Read()){var cells=new string[reader.FieldCount];for(var i=0;i<cells.Length;i++)cells[i]=reader.GetValue(i)?.ToString()??"";rows.Add(cells);}return rows;
    }
    private static string ReadLegacyWord(byte[] bytes)
    {
        var path=Path.Combine(Path.GetTempPath(),$"professionalhub-{Guid.NewGuid():N}.doc");
        try{File.WriteAllBytes(path,bytes);var text=b2xtranslator.txt.DocTextExtractor.ExtractTextFromFile(path);if(string.IsNullOrWhiteSpace(text))throw new InvalidDataException("No readable text was found in this Word document.");return text;}
        catch(PlatformNotSupportedException ex){throw new InvalidDataException("This browser cannot create a temporary document for .DOC extraction. Save the file as .DOCX and retry.",ex);}
        finally{try{if(File.Exists(path))File.Delete(path);}catch{}}
    }
}
