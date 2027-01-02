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
        cancellationToken.ThrowIfCancellationRequested();var bytes=memory.ToArray();if(bytes.Length==0)throw new InvalidDataException("The selected file is empty.");var imageFile=Extension is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp" or ".gif";var maxBytes=imageFile?ImportFileValidator.MaxImageBytes:15*1024*1024;if(bytes.Length>maxBytes)throw new InvalidDataException(imageFile?"Choose an image no larger than 25 MB.":"Choose a document no larger than 15 MB.");
        if(Extension is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp" or ".gif")
        {
            var detected=ImportFileValidator.ValidateImage(bytes,fileName);var ocr=await Recognize(bytes,detected,fileName,context);return Result(fileName,ocr,.8);
        }
        ImportFileValidator.ValidateDocument(bytes,fileName);
        if(Extension is ".txt" or ".csv")return Result(fileName,new UTF8Encoding(false,true).GetString(bytes));
        if(Extension is ".xls" or ".xlsx")return new FileExtraction(fileName,Extension,"",ReadWorkbook(bytes));
        if(Extension==".doc")throw new InvalidDataException("Legacy .DOC files cannot be read in the browser. Save the document as .DOCX and upload it again.");
        if(Extension is ".docx" or ".pdf")
        {
            ImportFileValidator.ValidateDocument(bytes,fileName);
            try
            {
                var parsed=await resumeParser.ParseAsync(new MemoryStream(bytes,writable:false),fileName);
                if(Extension==".pdf"&&string.IsNullOrWhiteSpace(parsed.Text))
                {
                    var ocr=await Recognize(bytes,Extension,fileName,context);
                    return Result(fileName,ocr,.8);
                }
                return Result(fileName,parsed.Text);
            }
            catch (Exception ex) when (Extension == ".pdf" && ex is not OperationCanceledException)
            {
                var ocr=await Recognize(bytes,Extension,fileName,context);
                return Result(fileName,ocr,.8);
            }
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
}
