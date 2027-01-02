using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.JSInterop;
using ProfessionalHub.Models;

namespace ProfessionalHub.Services;

public sealed partial class JobApplicationStore(IJSRuntime jsRuntime, ModuleRecordRepository records)
{
    public ValueTask<JobFolderState> GetStateAsync() =>
        jsRuntime.InvokeAsync<JobFolderState>("professionalHub.jobLedger.getState");

    public async ValueTask<string[]> LoadFingerprintsAsync() =>
        (await ReadAllAsync()).Select(x=>x.Fingerprint).Where(x=>!string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.Ordinal).ToArray();

    public async ValueTask<AppliedJobReview[]> ListAsync() =>
        (await ReadAllAsync()).OrderByDescending(x=>x.RecordedAt,StringComparer.Ordinal)
            .Select(ToReview).ToArray();

    public async ValueTask<AppliedJobsPage> ListPageAsync(int offset, int limit)
    {
        var page=await records.ListPageAsync<AppliedJobRecord>("applied-jobs.yaml", "Career", "Applications", x => x.Fingerprint, offset, limit);
        return new AppliedJobsPage
        {
            Items=page.Items.Select(ToReview).ToArray(),
            Total=page.Total??0,
            HasMore=page.HasMore
        };
    }

    public async ValueTask<StoredJobResume> GetResumeAsync(string postedDate, string fingerprint)
    {
        var record=await records.GetAsync<AppliedJobRecord>("Career", "Applications", fingerprint);
        if(record is null||string.IsNullOrWhiteSpace(record.ResumeBase64))
            throw new InvalidOperationException("No tailored resume is stored for this job.");
        return new StoredJobResume(
            string.IsNullOrWhiteSpace(record.ResumeFileName)?"Job-Tailored-Resume.docx":record.ResumeFileName,
            record.ResumeBase64);
    }

    public async ValueTask<JobSaveResult> SaveAsync(
        IEnumerable<NormalizedJob> jobs,
        string status,
        byte[]? resumeBytes = null,
        string resumeFileName = "")
    {
        var resumeBase64 = resumeBytes is { Length: > 0 } ? Convert.ToBase64String(resumeBytes) : "";
        var incoming = jobs.Select(job => ToRecord(job, status, resumeFileName, resumeBase64)).ToArray();
        if(incoming.Length==0)throw new InvalidOperationException("No valid job records were supplied for saving.");
        var saved=0;var updated=0;
        foreach(var record in incoming)
        {
            var prior=await records.GetAsync<AppliedJobRecord>("Career", "Applications", record.Fingerprint);
            if(prior is null)
            {
                var created=await records.CreateAsync("Career", "Applications", record, x => x.Fingerprint);
                if(created.IsSuccess){saved++;continue;}
                if(created.Status != RecordSaveStatus.Conflict)throw new IOException(created.Error ?? $"Could not create applied job '{record.Fingerprint}'.");
            }
            var lease=await records.CheckoutAsync<AppliedJobRecord>("Career", "Applications", record.Fingerprint, "Applied jobs");
            try
            {
                var returned=await records.ReturnAsync("Career", "Applications", lease, record, x => x.Fingerprint);
                if(!returned.Success)throw new RecordConcurrencyConflictException(record.Fingerprint);
                updated++;
            }
            finally
            {
                if(!lease.IsReleased)await records.ReleaseWithoutChangesAsync(lease);
            }
        }
        var count=await records.ListPageAsync<AppliedJobRecord>("applied-jobs.yaml", "Career", "Applications", x => x.Fingerprint, 0, 1);
        var total=count.Total??(saved+updated);
        return new JobSaveResult(saved,updated,total,$"{saved} job(s) saved and {updated} updated in applied jobs.");
    }

    public async ValueTask<JobSaveResult> UpdateExistingAsync(string fingerprint, NormalizedJob job, string status)
    {
        if (string.IsNullOrWhiteSpace(fingerprint))
            throw new ArgumentException("A stable applied-job fingerprint is required.", nameof(fingerprint));

        var lease = await records.CheckoutAsync<AppliedJobRecord>("Career", "Applications", fingerprint, "Applied jobs Notepad editor");
        try
        {
            var previous = lease.WorkingCopy;
            var updated = ToRecord(job, status, previous.ResumeFileName, previous.ResumeBase64) with
            {
                Fingerprint = fingerprint,
                RecordedAt = previous.RecordedAt
            };
            var returned = await records.ReturnAsync("Career", "Applications", lease, updated, x => x.Fingerprint);
            if (!returned.Success) throw new RecordConcurrencyConflictException(fingerprint);
            var count = await records.ListPageAsync<AppliedJobRecord>("applied-jobs.yaml", "Career", "Applications", x => x.Fingerprint, 0, 1);
            return new JobSaveResult(0, 1, count.Total ?? 1, "Applied job updated and saved in the existing Career / Applications record.");
        }
        finally
        {
            if (!lease.IsReleased) await records.ReleaseWithoutChangesAsync(lease);
        }
    }

    public async ValueTask<JobSaveResult> UpdateStatusAsync(IEnumerable<string> fingerprints, string status)
    {
        var updated=0;
        foreach(var fingerprint in fingerprints.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal))
        {
            var lease=await records.CheckoutAsync<AppliedJobRecord>("Career", "Applications", fingerprint, "Applied jobs status");
            try
            {
                var current=lease.WorkingCopy;
                if(current.Status.Equals(status,StringComparison.OrdinalIgnoreCase))continue;
                var changed=current with{Status=status,RecordedAt=DateTimeOffset.UtcNow.ToString("O")};
                var returned=await records.ReturnAsync("Career", "Applications", lease, changed, x => x.Fingerprint);
                if(!returned.Success)throw new RecordConcurrencyConflictException(fingerprint);
                updated++;
            }
            finally
            {
                if(!lease.IsReleased)await records.ReleaseWithoutChangesAsync(lease);
            }
        }
        var count=await records.ListPageAsync<AppliedJobRecord>("applied-jobs.yaml", "Career", "Applications", x => x.Fingerprint, 0, 1);
        return new JobSaveResult(0,updated,count.Total??updated,$"{updated} record(s) set to {status}.");
    }

    private async Task<List<AppliedJobRecord>> ReadAllAsync()
    {
        var all = new List<AppliedJobRecord>();
        var offset = 0;
        while (true)
        {
            var page = await records.ListPageAsync<AppliedJobRecord>("applied-jobs.yaml", "Career", "Applications", x => x.Fingerprint, offset, 100);
            all.AddRange(page.Items);
            if (!page.HasMore || page.Items.Count == 0) return all;
            offset += page.Items.Count;
        }
    }

    public async ValueTask<PortableAppliedJobs> ExportPortableAsync()
    {
        var records = await ReadAllAsync();
        var documents = records.Where(x => !string.IsNullOrWhiteSpace(x.ResumeBase64))
            .ToDictionary(x => x.Fingerprint, x => x.ResumeBase64, StringComparer.Ordinal);
        return new PortableAppliedJobs
        {
            Records = records.Select(x => x with { ResumeBase64 = "" }).ToList(),
            Documents = documents
        };
    }

    public async ValueTask<JobSaveResult> ImportPortableAsync(PortableAppliedJobs portable)
    {
        ArgumentNullException.ThrowIfNull(portable);
        var recordsToImport = portable.Records ?? [];
        var documents = portable.Documents ?? new Dictionary<string, string>(StringComparer.Ordinal);
        var ids = recordsToImport.Select(x => x.Fingerprint).ToHashSet(StringComparer.Ordinal);
        if (recordsToImport.Any(x => string.IsNullOrWhiteSpace(x.Fingerprint))
            || recordsToImport.Select(x => x.Fingerprint).Distinct(StringComparer.Ordinal).Count() != recordsToImport.Count
            || documents.Keys.Any(id => !ids.Contains(id)))
            throw new InvalidDataException("The applied-job backup contains invalid record identities.");
        foreach (var pair in documents) _ = Convert.FromBase64String(pair.Value);

        var existing = await records.ListAsync<AppliedJobRecord>(
            "applied-jobs.yaml", "Career", "Applications", x => x.Fingerprint);
        var createItems = new List<AppliedJobRecord>();
        var updateItems = new List<RecordSaveRequest<AppliedJobRecord>>();
        foreach (var item in recordsToImport)
        {
            var resume = documents.GetValueOrDefault(item.Fingerprint) ?? "";
            var imported = item with { ResumeBase64 = resume, LastModifiedUtc = DateTimeOffset.UtcNow };
            if (existing.Versions.TryGetValue(imported.Fingerprint, out var version))
            {
                if (string.IsNullOrWhiteSpace(version))
                    throw new InvalidDataException($"Applied job '{imported.Fingerprint}' has no version token.");
                updateItems.Add(new RecordSaveRequest<AppliedJobRecord>(imported, imported.Fingerprint, version));
            }
            else createItems.Add(imported);
        }

        var createTask = records.CreateBatchAsync("Career", "Applications", createItems, x => x.Fingerprint);
        var updateTask = records.SaveBatchAsync("Career", "Applications", updateItems);
        await Task.WhenAll(createTask, updateTask);
        var createdResults = await createTask;
        var updatedResults = await updateTask;
        var failure = createdResults.Concat(updatedResults).FirstOrDefault(x => !x.IsSuccess);
        if (failure is not null)
            throw new IOException(failure.Error ?? $"Could not restore applied job '{failure.RecordId}'.");
        return new JobSaveResult(createdResults.Count, updatedResults.Count,
            existing.Items.Count + createdResults.Count, "Applied-job backup restored.");
    }

    public static string Fingerprint(NormalizedJob job)
    {
        // Notepad rows are module-owned records. Their stable row ID must
        // survive edits to title/company/location; imported jobs retain the
        // content-based identity used for de-duplication.
        var identity = job.Id.StartsWith("notepad:", StringComparison.Ordinal)
            ? string.Join("|", Normalize(job.Source), Normalize(job.Id))
            : string.Join("|",
                Normalize(job.Source),
                Normalize(job.Id),
                Normalize(job.Url),
                Normalize(job.Title),
                Normalize(job.Company),
                Normalize(job.Location),
                NormalizeDate(job.PostedAt));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity))).ToLowerInvariant();
    }

    private static AppliedJobRecord ToRecord(
        NormalizedJob job,
        string status,
        string resumeFileName,
        string resumeBase64)
    {
        var postedDate = NormalizeDate(job.PostedAt);
        return new AppliedJobRecord(
            Fingerprint(job), job.Id, job.Title, job.Company, job.Location, job.Url, job.Source,
            job.PostedAt, postedDate, job.Description, ExtractSkills(job), status,
            DateTimeOffset.UtcNow.ToString("O"), resumeFileName, resumeBase64);
    }

    private static AppliedJobReview ToReview(AppliedJobRecord record) =>
        new(record.Fingerprint,record.ProviderJobId,record.Title,record.Company,record.Location,
            record.Url,record.Source,record.PostedAt,record.PostedDate,record.Skills,record.Status,
            record.RecordedAt,!string.IsNullOrWhiteSpace(record.ResumeBase64),record.ResumeFileName);

    private static string Normalize(string value) =>
        WhitespaceRegex().Replace(value ?? "", " ").Trim().ToLowerInvariant();

    private static string NormalizeDate(string value) =>
        DateTimeOffset.TryParse(value, out var date)
            ? date.UtcDateTime.ToString("yyyy-MM-dd")
            : DateTimeOffset.UtcNow.UtcDateTime.ToString("yyyy-MM-dd");

    private static string[] ExtractSkills(NormalizedJob job)
    {
        var text = $"{job.Title} {JobTextSanitizer.RelevantDescription(job.Description)}".ToLowerInvariant();
        var known = new[]
        {
            ".net", "asp.net", "c#", "java", "python", "javascript", "typescript", "node.js", "react", "angular",
            "azure", "aws", "gcp", "sql", "mongodb", "cosmos db", "redis", "docker", "kubernetes", "terraform",
            "microservices", "rest", "graphql", "devops", "ci/cd", "git", "machine learning", "data engineering",
            "dynamodb", "authentication", "authorization", "identity", "sdk", "observability", "incident response"
        };
        return known.Where(skill => text.Contains(skill, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}

public sealed class AppliedJobsPage
{
    public AppliedJobReview[] Items { get; set; } = [];
    public int Total { get; set; }
    public bool HasMore { get; set; }
}

public sealed class PortableAppliedJobs
{
    public List<AppliedJobRecord> Records { get; set; } = [];
    public Dictionary<string, string> Documents { get; set; } = new(StringComparer.Ordinal);
}
