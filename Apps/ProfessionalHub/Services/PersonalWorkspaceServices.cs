using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.JSInterop;
using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

public sealed class ResumeArchiveStore(IJSRuntime js)
{
    public Task<StoredResumeFile?> GetCurrentAsync() =>
        js.InvokeAsync<StoredResumeFile?>("professionalHub.sessionFolder.getCurrentResume").AsTask();

    public async Task<ResumeSaveResult> SaveAsync(string fileName, byte[] bytes, bool archiveCurrent)
    {
        var result = await js.InvokeAsync<ResumeSaveResult>("professionalHub.sessionFolder.saveCurrentResume", fileName, Convert.ToBase64String(bytes), archiveCurrent);
        return result;
    }
}

public sealed class StoredResumeFile
{
    public string FileName { get; set; } = "";
    public string UploadedUtc { get; set; } = "";
    public string Base64 { get; set; } = "";
}

public sealed class ResumeSaveResult
{
    public string FileName { get; set; } = "";
    public string UploadedUtc { get; set; } = "";
    public string? ArchivePath { get; set; }
}

public sealed class ResumeHeadingStyleService
{
    private static readonly string[] SectionHeadings = ["Skills", "Experience", "Work Experience", "Projects", "Education"];

    public byte[] Apply(byte[] source, string mode, string startColor, string endColor)
    {
        ValidateColor(startColor);
        ValidateColor(endColor);
        using var input = new MemoryStream(source, writable: false);
        using var output = new MemoryStream();
        input.CopyTo(output);
        output.Position = 0;
        using (var document = WordprocessingDocument.Open(output, true))
        {
            var body = document.MainDocumentPart?.Document?.Body
                ?? throw new InvalidDataException("The uploaded Word document has no document body.");
            foreach (var paragraph in body.Descendants<Paragraph>())
            {
                var text = paragraph.InnerText.Trim();
                if (!SectionHeadings.Any(heading => text.Equals(heading, StringComparison.OrdinalIgnoreCase))) continue;
                if (mode.Equals("gradient", StringComparison.OrdinalIgnoreCase))
                    ApplyCharacterGradient(paragraph, startColor, endColor);
                else
                    ApplySolidColor(paragraph, startColor);
                var properties = paragraph.ParagraphProperties ?? paragraph.PrependChild(new ParagraphProperties());
                properties.KeepNext = new KeepNext();
                properties.KeepLines = new KeepLines();
            }
            document.MainDocumentPart!.Document!.Save();
        }
        return output.ToArray();
    }

    private static void ApplySolidColor(Paragraph paragraph, string color)
    {
        foreach (var run in paragraph.Descendants<Run>())
        {
            var properties = run.RunProperties ?? run.PrependChild(new RunProperties());
            properties.Color = new Color { Val = color };
            properties.Bold = new Bold();
        }
    }

    private static void ApplyCharacterGradient(Paragraph paragraph, string start, string end)
    {
        var runs = paragraph.Elements<Run>().ToArray();
        var characters = runs.SelectMany(run => run.Elements<Text>().SelectMany(node => node.Text.Select(ch => (Run: run, Character: ch)))).ToArray();
        if (characters.Length == 0) { ApplySolidColor(paragraph, start); return; }

        paragraph.RemoveAllChildren<Run>();
        for (var index = 0; index < characters.Length; index++)
        {
            var ratio = characters.Length == 1 ? 0 : (double)index / (characters.Length - 1);
            var run = new Run();
            if (characters[index].Run.RunProperties is { } originalProperties)
                run.RunProperties = (RunProperties)originalProperties.CloneNode(true);
            var properties = run.RunProperties ?? run.PrependChild(new RunProperties());
            properties.Color = new Color { Val = Blend(start, end, ratio) };
            properties.Bold = new Bold();
            run.AppendChild(new Text(characters[index].Character.ToString()) { Space = SpaceProcessingModeValues.Preserve });
            paragraph.AppendChild(run);
        }
    }

    private static string Blend(string first, string second, double ratio)
    {
        int Part(string hex, int offset) => Convert.ToInt32(hex.Substring(offset, 2), 16);
        var channels = new int[3];
        for (var i = 0; i < 3; i++) channels[i] = (int)Math.Round(Part(first, i * 2) + (Part(second, i * 2) - Part(first, i * 2)) * ratio);
        return string.Concat(channels.Select(channel => channel.ToString("X2", CultureInfo.InvariantCulture)));
    }

    private static void ValidateColor(string value)
    {
        if (value.Length != 6 || !value.All(Uri.IsHexDigit)) throw new ArgumentException("Choose a valid six-digit hexadecimal color.");
    }
}

public sealed class FinanceRecord : ICanonicalEntity<string>
{
    public string ModuleName => "Finance";
    public string EntityFolder => "Transactions";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateOnly TransactionDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public string Type { get; set; } = "Expense";
    public string Category { get; set; } = "Miscellaneous";
    public string Merchant { get; set; } = "";
    public string Reference { get; set; } = "";
    public string Source { get; set; } = "Manual";
    public string PaymentSettlementId { get; set; } = "";
    public decimal Amount { get; set; }
    public string Notes { get; set; } = "";
    public string PastedSourceText { get; set; } = "";
    public decimal? BillPrintedTotal { get; set; }
    public List<FinanceBillLine> BillItems { get; set; } = [];
    public List<FinanceContribution> Contributions { get; set; } = [];
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public int Month => TransactionDate.Month;
    public int Year => TransactionDate.Year;
}

public sealed class PaymentSettlement : ICanonicalEntity<string>
{
    public string ModuleName => "Finance";
    public string EntityFolder => "Settlements";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string SourceModule { get; set; } = "Manual";
    public string SourceRecordId { get; set; } = "";
    public DateOnly? SourceRecordDate { get; set; }
    public string FinanceContributionId { get; set; } = "";
    public string FinanceBillLineId { get; set; } = "";
    public string Description { get; set; } = "";
    public string CounterpartyName { get; set; } = "";
    public string ContributorId { get; set; } = "";
    public string Direction { get; set; } = "Outgoing";
    public decimal ExpectedAmount { get; set; }
    public string PaymentMode { get; set; } = "UPI · PhonePe";
    public string PayeeUpiId { get; set; } = "";
    public string HostedCheckoutUrl { get; set; } = "";
    public string TransactionReference { get; set; } = "";
    public decimal? ActualAmount { get; set; }
    public DateOnly? PaymentDate { get; set; }
    public string ResultStatus { get; set; } = "Pending";
    public string Notes { get; set; } = "";
    public string FinanceRecordId { get; set; } = "";
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? SubmittedUtc { get; set; }
}

public sealed class FinanceContributor : ICanonicalEntity<string>
{
    public string ModuleName => "Finance";
    public string EntityFolder => "Contributors";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Color { get; set; } = "teal";
    public string UpiId { get; set; } = "";
    public decimal UpiAmount { get; set; }
    public string HostedCheckoutUrl { get; set; } = "";
    public bool IsArchived { get; set; }
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class FinanceContribution
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ContributorId { get; set; } = "";
    public string ContributorName { get; set; } = "";
    public decimal Amount { get; set; }
    public string PaidBy { get; set; } = "Shared";
    public DateOnly? DueDate { get; set; }
    public decimal SettledAmount { get; set; }
    public List<string> AppliedSettlementIds { get; set; } = [];
}

public sealed class FinanceBillLine
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }
    public string ContributorId { get; set; } = "";
    public string ContributorName { get; set; } = "";
    public string PaidBy { get; set; } = "Shared";
    public DateOnly? DueDate { get; set; }
    public decimal SettledAmount { get; set; }
    public List<string> AppliedSettlementIds { get; set; } = [];
}

public sealed class FinancialYearOptions : ICanonicalEntity<string>
{
    public string Id => "current";
    public string ModuleName => "Finance";
    public string EntityFolder => "Configuration";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public int StartMonth { get; set; } = 4;
    public int EndMonth => StartMonth == 1 ? 12 : StartMonth - 1;
    public int EndYearFor(int startYear) => StartMonth == 1 ? startYear : startYear + 1;
}

public sealed class MedicalRecord : ICanonicalEntity<string>
{
    public string ModuleName => "Health";
    public string EntityFolder => "MedicalRecords";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateOnly RecordedDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public string RecordType { get; set; } = "Doctor visit";
    public string DoctorOrFacility { get; set; } = "";
    public string TestName { get; set; } = "";
    public string Value { get; set; } = "";
    public string Unit { get; set; } = "";
    public string ReferenceRange { get; set; } = "";
    public string Notes { get; set; } = "";
    public string FamilyMemberId { get; set; } = "";
    public string FamilyMemberName { get; set; } = "YOU";
    public string ClinicalCategory { get; set; } = "General";
    public string PastedReportText { get; set; } = "";
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class StickyReminderSchedule : ICanonicalEntity<string>
{
    public string ModuleName => "Reminders";
    public string EntityFolder => "Sticky";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string Color { get; set; } = "yellow";
    public bool IsScheduled { get; set; }
    public string RepeatMode { get; set; } = "daily";
    public string Cron { get; set; } = "0 9 * * *";
    public DateTime? ScheduledAtLocal { get; set; }
    public DateOnly StartDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly? EndDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddMonths(1));
    public bool NoExpiry { get; set; }
    public bool IsFinanceBalanceReminder { get; set; }
    public string LinkedFinanceRecordId { get; set; } = "";
    public string LinkedFinanceShareId { get; set; } = "";
    public DateOnly LinkedFinanceRecordDate { get; set; }
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class MedicalFamilyMember : ICanonicalEntity<string>
{
    public string ModuleName => "Health";
    public string EntityFolder => "FamilyMembers";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Relationship { get; set; } = "Family member";
    public string Color { get; set; } = "teal";
    public bool IsArchived { get; set; }
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class HouseholdStockItem : ICanonicalEntity<string>
{
    public string ModuleName => "Stock";
    public string EntityFolder => "Items";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Category { get; set; } = "Groceries & Staples";
    public string CustomType { get; set; } = "";
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "items";
    public decimal LowStockThreshold { get; set; } = 1;
    public decimal DailyUseRate { get; set; }
    public int SupplierLeadDays { get; set; }
    public string PersonName { get; set; } = "YOU";
    public string Context { get; set; } = "";
    public string LinkedVaultItemId { get; set; } = "";
    public string LinkedPrescriptionId { get; set; } = "";
    public string AlertState { get; set; } = "";
    public DateTimeOffset? SnoozedUntilUtc { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class PersonalRecordsService(
    SessionYamlStore json,
    ModuleRecordRepository records,
    ICanonicalHome<string,FinancialYearOptions> financialYearHome,
    ICanonicalCreatableHome<string,FinancialYearOptions> financialYearCreateHome,
    ICanonicalHome<string,FinanceRecord> financeHome,
    ICanonicalCreatableHome<string,FinanceRecord> financeCreateHome,
    ICanonicalDeletableHome<string,FinanceRecord> financeDeleteHome,
    ICanonicalHome<string,MedicalRecord> medicalHome,
    ICanonicalCreatableHome<string,MedicalRecord> medicalCreateHome,
    ICanonicalDeletableHome<string,MedicalRecord> medicalDeleteHome,
    ICanonicalShelfCatalog<FinanceContributor> contributorCatalog,
    ICanonicalHome<string,FinanceContributor> contributorHome,
    ICanonicalCreatableHome<string,FinanceContributor> contributorCreateHome,
    ICanonicalDeletableHome<string,FinanceContributor> contributorDeleteHome,
    ICanonicalShelfCatalog<PaymentSettlement> settlementCatalog,
    ICanonicalHome<string,PaymentSettlement> settlementHome,
    ICanonicalCreatableHome<string,PaymentSettlement> settlementCreateHome,
    ICanonicalDeletableHome<string,PaymentSettlement> settlementDeleteHome,
    ICanonicalShelfCatalog<MedicalFamilyMember> familyCatalog,
    ICanonicalHome<string,MedicalFamilyMember> familyHome,
    ICanonicalCreatableHome<string,MedicalFamilyMember> familyCreateHome,
    ICanonicalDeletableHome<string,MedicalFamilyMember> familyDeleteHome)
{
    private readonly ModuleRecordRepository moduleRecords = records;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<List<FinanceRecord>> GetFinanceMonthAsync(int year, int month)
    {
        // session-folder maintains a month-to-ID index as canonical records are created,
        // returned, or deleted. Read only IDs for the requested month, then direct-read
        // those records; do not enumerate the complete Finance/Transactions shelf.
        var records = await json.ReadMonthAsync<List<FinanceRecord>>("finance-records.yaml", year, month) ?? [];
        return records.OrderBy(x => x.TransactionDate).ThenBy(x => x.CreatedUtc).ToList();
    }

    // Month APIs are query/view adapters. Saving a month is an upsert batch only;
    // omission from a stale or partial view must never delete another canonical record.
    public async Task SaveFinanceMonthAsync(int year, int month, List<FinanceRecord> records)
    {
        var existingIds = (await GetFinanceMonthAsync(year, month)).Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var record in records)
            if (string.IsNullOrWhiteSpace(record.Id)) record.Id = Guid.NewGuid().ToString("N");

        var creates = records.Where(record => !existingIds.Contains(record.Id)).ToArray();
        if (creates.Length > 0)
        {
            var results = await moduleRecords.CreateBatchAsync("Finance", "Transactions", creates, record => record.Id);
            for (var index = 0; index < creates.Length; index++)
            {
                var result = results[index];
                if (result.IsSuccess) continue;
                if (result.Status == RecordSaveStatus.Conflict)
                    await UpdateWithLeaseAsync(financeHome, creates[index].Id, "Income and expenditure", working => CopyInto(creates[index], working));
                else throw new IOException(result.Error ?? $"Could not create finance record '{creates[index].Id}'.");
            }
        }

        foreach (var record in records.Where(record => existingIds.Contains(record.Id)))
            await UpdateWithLeaseAsync(financeHome, record.Id, "Income and expenditure", working => CopyInto(record, working));
    }

    public Task DeleteFinanceRecordAsync(string id) =>
        DeleteWithLeaseAsync(financeHome, financeDeleteHome, id, "Income and expenditure delete");

    /// <summary>
    /// Saves one Finance entity directly by its stable ID. Monthly screens are views over
    /// this canonical collection; a Notepad edit must never replace a month snapshot.
    /// </summary>
    public async Task<DateOnly?> SaveFinanceRecordAsync(FinanceRecord record)
    {
        if (string.IsNullOrWhiteSpace(record.Id))
            throw new ArgumentException("A stable Finance record ID is required.", nameof(record));

        var existing = await financeHome.LocateAsync(record.Id);
        if (existing is null)
        {
            var created = await financeCreateHome.CreateAsync(record);
            if (created.Success) return null;
            if (!created.ConflictDetected)
                throw new IOException($"Could not create finance record '{record.Id}'.");
            var concurrent = await financeHome.LocateAsync(record.Id)
                ?? throw new IOException($"Finance record '{record.Id}' reported a create conflict but could not be reloaded.");
            await UpdateWithLeaseAsync(financeHome, record.Id, "Notepad Finance editor", working =>
            {
                record.Contributions = concurrent.Contributions;
                record.BillItems = concurrent.BillItems;
                record.BillPrintedTotal = concurrent.BillPrintedTotal;
                record.PastedSourceText = concurrent.PastedSourceText;
                record.Source = concurrent.Source;
                record.PaymentSettlementId = concurrent.PaymentSettlementId;
                record.CreatedUtc = concurrent.CreatedUtc;
                CopyInto(record, working);
            });
            return concurrent.TransactionDate;
        }

        var previousDate = existing.TransactionDate;
        await UpdateWithLeaseAsync(financeHome, record.Id, "Notepad Finance editor", working =>
        {
            // These fields are maintained by bill parsing, contribution allocation and
            // payment workflows, not by the lightweight Notepad form.
            record.Contributions = working.Contributions;
            record.BillItems = working.BillItems;
            record.BillPrintedTotal = working.BillPrintedTotal;
            record.PastedSourceText = working.PastedSourceText;
            record.Source = working.Source;
            record.PaymentSettlementId = working.PaymentSettlementId;
            record.CreatedUtc = working.CreatedUtc;
            CopyInto(record, working);
        });
        return previousDate;
    }

    public async Task<List<FinanceContributor>> GetFinanceContributorsAsync() =>
        await contributorCatalog.ReadAllPagesAsync();

    public Task<DateTimeOffset> SaveFinanceContributorsAsync(List<FinanceContributor> contributors) =>
        SaveShelfAsync(contributors, contributorHome, contributorCreateHome, x => x.Id);

    public async Task<List<PaymentSettlement>> GetPaymentSettlementsAsync() =>
        await settlementCatalog.ReadAllPagesAsync();

    public async Task<PaymentSettlement?> GetPaymentSettlementAsync(string id) =>
        await settlementHome.LocateAsync(id);

    public async Task<DateTimeOffset> SavePaymentSettlementAsync(PaymentSettlement settlement)
    {
        if (string.IsNullOrWhiteSpace(settlement.Id)) settlement.Id = Guid.NewGuid().ToString("N");
        var existing = await settlementHome.LocateAsync(settlement.Id);
        if (existing is null)
        {
            var created = await settlementCreateHome.CreateAsync(settlement);
            if (!created.Success && !created.ConflictDetected)
                throw new IOException($"Could not create payment settlement '{settlement.Id}'.");
            if (created.ConflictDetected)
                await UpdateWithLeaseAsync(settlementHome, settlement.Id, "Payment settlement editor", working => CopyInto(settlement, working));
        }
        else
            await UpdateWithLeaseAsync(settlementHome, settlement.Id, "Payment settlement editor", working => CopyInto(settlement, working));
        return DateTimeOffset.UtcNow;
    }

    public Task<DateTimeOffset> SavePaymentSettlementsAsync(List<PaymentSettlement> settlements) =>
        SaveShelfAsync(settlements, settlementHome, settlementCreateHome, x => x.Id);

    public async Task<List<MedicalRecord>> GetMedicalMonthAsync(int year, int month)
    {
        // The Health/MedicalRecords month index keeps this view independent of the
        // total number of records stored for other months.
        var records = await json.ReadMonthAsync<List<MedicalRecord>>("medical-records.yaml", year, month) ?? [];
        return records.OrderBy(x => x.RecordedDate).ThenBy(x => x.CreatedUtc).ToList();
    }

    // Month APIs are query/view adapters. Saving a month is an upsert batch only;
    // explicit deletion is always performed against the stable canonical record ID.
    public async Task SaveMedicalMonthAsync(int year, int month, List<MedicalRecord> records)
    {
        var existingIds = (await GetMedicalMonthAsync(year, month)).Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var record in records)
            if (string.IsNullOrWhiteSpace(record.Id)) record.Id = Guid.NewGuid().ToString("N");

        var creates = records.Where(record => !existingIds.Contains(record.Id)).ToArray();
        if (creates.Length > 0)
        {
            var results = await moduleRecords.CreateBatchAsync("Health", "MedicalRecords", creates, record => record.Id);
            for (var index = 0; index < creates.Length; index++)
            {
                var result = results[index];
                if (result.IsSuccess) continue;
                if (result.Status == RecordSaveStatus.Conflict)
                    await UpdateWithLeaseAsync(medicalHome, creates[index].Id, "Medical records", working => CopyInto(creates[index], working));
                else throw new IOException(result.Error ?? $"Could not create medical record '{creates[index].Id}'.");
            }
        }

        foreach (var record in records.Where(record => existingIds.Contains(record.Id)))
            await UpdateWithLeaseAsync(medicalHome, record.Id, "Medical records", working => CopyInto(record, working));
    }

    public Task DeleteMedicalRecordAsync(string id) =>
        DeleteWithLeaseAsync(medicalHome, medicalDeleteHome, id, "Medical records delete");

    /// <summary>
    /// Saves one Health/MedicalRecords entity directly by its stable ID. The month index
    /// is maintained by canonical storage from RecordedDate, independently of this editor.
    /// </summary>
    public async Task<DateOnly?> SaveMedicalRecordAsync(MedicalRecord record)
    {
        if (string.IsNullOrWhiteSpace(record.Id))
            throw new ArgumentException("A stable Medical Record ID is required.", nameof(record));

        var existing = await medicalHome.LocateAsync(record.Id);
        if (existing is null)
        {
            var created = await medicalCreateHome.CreateAsync(record);
            if (created.Success) return null;
            if (!created.ConflictDetected)
                throw new IOException($"Could not create medical record '{record.Id}'.");
            var concurrent = await medicalHome.LocateAsync(record.Id)
                ?? throw new IOException($"Medical record '{record.Id}' reported a create conflict but could not be reloaded.");
            await UpdateWithLeaseAsync(medicalHome, record.Id, "Notepad Medical Records editor", working =>
            {
                record.FamilyMemberId = concurrent.FamilyMemberId;
                record.FamilyMemberName = concurrent.FamilyMemberName;
                record.PastedReportText = concurrent.PastedReportText;
                record.CreatedUtc = concurrent.CreatedUtc;
                CopyInto(record, working);
            });
            return concurrent.RecordedDate;
        }

        var previousDate = existing.RecordedDate;
        await UpdateWithLeaseAsync(medicalHome, record.Id, "Notepad Medical Records editor", working =>
        {
            // Preserve report-import and family attribution data that the lightweight
            // Notepad form does not expose.
            record.FamilyMemberId = working.FamilyMemberId;
            record.FamilyMemberName = working.FamilyMemberName;
            record.PastedReportText = working.PastedReportText;
            record.CreatedUtc = working.CreatedUtc;
            CopyInto(record, working);
        });
        return previousDate;
    }

    private static async Task<DateTimeOffset> SaveShelfAsync<T>(
        List<T> records,
        ICanonicalHome<string,T> home,
        ICanonicalCreatableHome<string,T> createHome,
        Func<T,string> idSelector) where T : class
    {
        foreach (var record in records)
        {
            var id = idSelector(record);
            if (string.IsNullOrWhiteSpace(id))
                throw new InvalidDataException("A canonical record is missing its stable ID.");
            var existing = await home.LocateAsync(id);
            if (existing is null)
            {
                var created = await createHome.CreateAsync(record);
                if (!created.Success && !created.ConflictDetected)
                    throw new IOException($"Could not create canonical record '{id}'.");
                if (created.ConflictDetected)
                    await UpdateWithLeaseAsync(home, id, "Personal records", working => CopyInto(record, working));
                continue;
            }
            await UpdateWithLeaseAsync(home, id, "Personal records", working => CopyInto(record, working));
        }
        return DateTimeOffset.UtcNow;
    }

    private static async Task UpdateWithLeaseAsync<T>(
        ICanonicalHome<string,T> home, string id, string borrower, Action<T> update) where T : class
    {
        var lease = await home.CheckoutAsync(id, borrower);
        try
        {
            update(lease.WorkingCopy);
            var returned = await home.ReturnAsync(lease, lease.WorkingCopy);
            if (!returned.Success) throw new RecordConcurrencyConflictException(id);
        }
        finally
        {
            if (!lease.IsReleased) await home.ReleaseWithoutChangesAsync(lease);
        }
    }

    private static async Task DeleteWithLeaseAsync<T>(
        ICanonicalHome<string,T> home, ICanonicalDeletableHome<string,T> deleteHome,
        string id, string borrower) where T : class
    {
        var lease = await home.CheckoutAsync(id, borrower);
        var version = lease.CheckoutVersionToken;
        try
        {
            await home.ReleaseWithoutChangesAsync(lease);
        }
        finally
        {
            if (!lease.IsReleased) await home.ReleaseWithoutChangesAsync(lease);
        }
        await deleteHome.DeleteAsync(id, version);
    }

    private static void CopyInto<T>(T source, T target) where T : class
    {
        var copy = JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(source, JsonOptions), JsonOptions)
            ?? throw new InvalidDataException("The record could not be copied into its isolated working lease.");
        foreach (var property in typeof(T).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            if (property.CanRead && property.CanWrite)
                property.SetValue(target, property.GetValue(copy));
    }

    public async Task<List<MedicalFamilyMember>> GetMedicalFamilyMembersAsync() =>
        await familyCatalog.ReadAllPagesAsync();

    public Task<DateTimeOffset> SaveMedicalFamilyMembersAsync(List<MedicalFamilyMember> members) =>
        SaveShelfAsync(members, familyHome, familyCreateHome, x => x.Id);

    public async Task<FinancialYearOptions> GetFinancialYearAsync() =>
        await financialYearHome.LocateAsync("current") ?? new FinancialYearOptions();

    public async Task<DateTimeOffset> SaveFinancialYearAsync(FinancialYearOptions options)
    {
        var existing=await financialYearHome.LocateAsync("current");
        if(existing is null)
        {
            var created=await financialYearCreateHome.CreateAsync(options);
            if(!created.Success && !created.ConflictDetected)
                throw new IOException("Financial year settings could not be created.");
            if(created.ConflictDetected)
                await UpdateWithLeaseAsync(financialYearHome,"current","Financial year settings",working=>working.StartMonth=options.StartMonth);
        }
        else
        {
            await UpdateWithLeaseAsync(financialYearHome,"current","Financial year settings",working=>working.StartMonth=options.StartMonth);
        }
        return DateTimeOffset.UtcNow;
    }

    public static List<FinanceRecord> ParseFinanceCsv(string csv, int year, int month)
    {
        var lines = csv.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2) return [];
        var headers = ParseCsvLine(lines[0]).Select((value, index) => (value: value.Trim(), index)).ToDictionary(x => x.value, x => x.index, StringComparer.OrdinalIgnoreCase);
        string Cell(string[] cells, string key) => headers.TryGetValue(key, out var index) && index < cells.Length ? cells[index].Trim() : "";
        var results = new List<FinanceRecord>();
        foreach (var line in lines.Skip(1))
        {
            var cells = ParseCsvLine(line);
            var rowYear = int.TryParse(Cell(cells, "Year"), out var parsedYear) ? parsedYear : year;
            var rowMonth = int.TryParse(Cell(cells, "Month"), out var parsedMonth) && parsedMonth is >= 1 and <= 12 ? parsedMonth : month;
            var date = DateOnly.TryParse(Cell(cells, "Date"), CultureInfo.InvariantCulture, out var parsedDate)
                ? parsedDate : new DateOnly(rowYear, rowMonth, 1);
            var amountText = Cell(cells, "Amount").Replace(",", "").Trim();
            if (!decimal.TryParse(amountText, NumberStyles.Number | NumberStyles.AllowCurrencySymbol, CultureInfo.InvariantCulture, out var amount)) continue;
            results.Add(new FinanceRecord
            {
                TransactionDate = date,
                Type = Cell(cells, "Type") is { Length: > 0 } type ? type : "Expense",
                Category = Cell(cells, "Category") is { Length: > 0 } category ? category : "Miscellaneous",
                Merchant = Cell(cells, "Merchant"), Reference = Cell(cells, "Reference"),
                Amount = Math.Abs(amount), Source = Cell(cells, "Source") is { Length: > 0 } source ? source : "CSV import",
                Notes = Cell(cells, "Notes"), PastedSourceText = line,
                BillPrintedTotal = decimal.TryParse(Cell(cells, "BillPrintedTotal"), NumberStyles.Number | NumberStyles.AllowCurrencySymbol, CultureInfo.InvariantCulture, out var printedTotal) ? Math.Abs(printedTotal) : null,
                BillItems = TryParseFinanceList<FinanceBillLine>(Cell(cells, "BillItems")),
                Contributions = TryParseFinanceList<FinanceContribution>(Cell(cells, "Contributions"))
            });
        }
        return results;
    }

    public static List<MedicalRecord> ParseMedicalCsv(string csv, int year, int month)
    {
        var lines = csv.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2) return [];
        var headers = ParseCsvLine(lines[0]).Select((value, index) => (value: value.Trim(), index)).ToDictionary(x => x.value, x => x.index, StringComparer.OrdinalIgnoreCase);
        string Cell(string[] cells, string key) => headers.TryGetValue(key, out var index) && index < cells.Length ? cells[index].Trim() : "";
        return lines.Skip(1).Select(line =>
        {
            var cells = ParseCsvLine(line);
            var rowYear = int.TryParse(Cell(cells, "Year"), out var parsedYear) ? parsedYear : year;
            var rowMonth = int.TryParse(Cell(cells, "Month"), out var parsedMonth) && parsedMonth is >= 1 and <= 12 ? parsedMonth : month;
            return new MedicalRecord
            {
                RecordedDate = DateOnly.TryParse(Cell(cells, "Date"), CultureInfo.InvariantCulture, out var date) ? date : new DateOnly(rowYear, rowMonth, 1),
                RecordType = Cell(cells, "RecordType") is { Length: > 0 } type ? type : "Lab result",
                DoctorOrFacility = Cell(cells, "DoctorOrFacility"), TestName = Cell(cells, "TestName"),
                Value = Cell(cells, "Value"), Unit = Cell(cells, "Unit"), ReferenceRange = Cell(cells, "ReferenceRange"),
                Notes = Cell(cells, "Notes"), FamilyMemberId = Cell(cells, "FamilyMemberId"), FamilyMemberName = Cell(cells, "FamilyMemberName") is { Length: > 0 } familyName ? familyName : "YOU", ClinicalCategory = Cell(cells, "ClinicalCategory") is { Length: > 0 } clinical ? clinical : "General", PastedReportText = line
            };
        }).Where(x => !string.IsNullOrWhiteSpace(x.TestName) || !string.IsNullOrWhiteSpace(x.DoctorOrFacility)).ToList();
    }

    public static byte[] ExcelTemplate(string[] headers)
    {
        static string ExcelColumn(int zeroBased)
        {
            var number = zeroBased + 1; var name = string.Empty;
            while (number > 0) { var remainder = (number - 1) % 26; name = (char)('A' + remainder) + name; number = (number - 1) / 26; }
            return name;
        }
        using var stream = new MemoryStream();
        using (var document = DocumentFormat.OpenXml.Packaging.SpreadsheetDocument.Create(stream, DocumentFormat.OpenXml.SpreadsheetDocumentType.Workbook))
        {
            var workbookPart = document.AddWorkbookPart();
            workbookPart.Workbook = new DocumentFormat.OpenXml.Spreadsheet.Workbook();
            var worksheetPart = workbookPart.AddNewPart<DocumentFormat.OpenXml.Packaging.WorksheetPart>();
            var data = new DocumentFormat.OpenXml.Spreadsheet.SheetData();
            worksheetPart.Worksheet = new DocumentFormat.OpenXml.Spreadsheet.Worksheet(data);
            var header = new DocumentFormat.OpenXml.Spreadsheet.Row();
            for (var column = 0; column < headers.Length; column++)
                header.Append(new DocumentFormat.OpenXml.Spreadsheet.Cell { CellReference = ExcelColumn(column) + "1", DataType = DocumentFormat.OpenXml.Spreadsheet.CellValues.InlineString, InlineString = new DocumentFormat.OpenXml.Spreadsheet.InlineString(new DocumentFormat.OpenXml.Spreadsheet.Text(headers[column])) });
            data.Append(header);
            var sheets = workbookPart.Workbook.AppendChild(new DocumentFormat.OpenXml.Spreadsheet.Sheets());
            sheets.Append(new DocumentFormat.OpenXml.Spreadsheet.Sheet { Id = workbookPart.GetIdOfPart(worksheetPart), SheetId = 1, Name = "Records" });
            worksheetPart.Worksheet.Save(); workbookPart.Workbook.Save();
        }
        return stream.ToArray();
    }

    private static List<Dictionary<string, string>> ReadExcelRows(Stream source)
    {
        using var memory = new MemoryStream(); source.CopyTo(memory); memory.Position = 0;
        using var document = DocumentFormat.OpenXml.Packaging.SpreadsheetDocument.Open(memory, false);
        var workbook = document.WorkbookPart ?? throw new InvalidDataException("Workbook is missing.");
        var sheet = workbook.Workbook.Sheets?.Elements<DocumentFormat.OpenXml.Spreadsheet.Sheet>().FirstOrDefault() ?? throw new InvalidDataException("Worksheet is missing.");
        var part = (DocumentFormat.OpenXml.Packaging.WorksheetPart)workbook.GetPartById(sheet.Id!);
        var rows = part.Worksheet.GetFirstChild<DocumentFormat.OpenXml.Spreadsheet.SheetData>()?.Elements<DocumentFormat.OpenXml.Spreadsheet.Row>().ToList() ?? [];
        if (rows.Count < 2) return [];
        var shared = workbook.SharedStringTablePart?.SharedStringTable?.Elements<DocumentFormat.OpenXml.Spreadsheet.SharedStringItem>().Select(x => x.InnerText).ToList() ?? [];
        static int ColumnIndex(string reference)
        {
            var letters = new string(reference.TakeWhile(char.IsLetter).ToArray()); int result = 0;
            foreach (var c in letters) result = result * 26 + (char.ToUpperInvariant(c) - 'A' + 1);
            return Math.Max(0, result - 1);
        }
        string Value(DocumentFormat.OpenXml.Spreadsheet.Cell cell)
        {
            var raw = cell.CellValue?.InnerText ?? cell.InlineString?.InnerText ?? "";
            if (cell.DataType?.Value == DocumentFormat.OpenXml.Spreadsheet.CellValues.SharedString && int.TryParse(raw, out var index) && index >= 0 && index < shared.Count) return shared[index];
            return raw;
        }
        var headers = new Dictionary<int, string>();
        foreach (var cell in rows[0].Elements<DocumentFormat.OpenXml.Spreadsheet.Cell>()) headers[ColumnIndex(cell.CellReference?.Value ?? "A")] = Value(cell).Trim();
        var result = new List<Dictionary<string, string>>();
        foreach (var row in rows.Skip(1))
        {
            var cells = row.Elements<DocumentFormat.OpenXml.Spreadsheet.Cell>().ToDictionary(c => ColumnIndex(c.CellReference?.Value ?? "A"), Value);
            var record = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var header in headers) if (!string.IsNullOrWhiteSpace(header.Value)) record[header.Value] = cells.GetValueOrDefault(header.Key, "");
            if (record.Values.Any(v => !string.IsNullOrWhiteSpace(v))) result.Add(record);
        }
        return result;
    }

    private static DateOnly ExcelOrDate(string value, int year, int month)
    {
        if (DateOnly.TryParse(value, CultureInfo.InvariantCulture, out var date)) return date;
        if (double.TryParse(value, CultureInfo.InvariantCulture, out var serial) && serial >= 1 && serial < 100000)
            return DateOnly.FromDateTime(new DateTime(1899, 12, 30).AddDays(serial));
        return new DateOnly(year, month, 1);
    }

    public static List<MedicalRecord> ParseMedicalExcel(Stream source, int year, int month) => ReadExcelRows(source).Select(row => new MedicalRecord
    {
        RecordedDate = ExcelOrDate(row.GetValueOrDefault("Date", ""), year, month),
        RecordType = row.GetValueOrDefault("RecordType", "Lab result"), DoctorOrFacility = row.GetValueOrDefault("DoctorOrFacility", ""),
        TestName = row.GetValueOrDefault("TestName", ""), Value = row.GetValueOrDefault("Value", ""), Unit = row.GetValueOrDefault("Unit", ""),
        ReferenceRange = row.GetValueOrDefault("ReferenceRange", ""), Notes = row.GetValueOrDefault("Notes", ""), FamilyMemberId = row.GetValueOrDefault("FamilyMemberId", ""), FamilyMemberName = row.GetValueOrDefault("FamilyMemberName", "YOU") is { Length: > 0 } family ? family : "YOU", ClinicalCategory = row.GetValueOrDefault("ClinicalCategory", "General")
    }).Where(x => !string.IsNullOrWhiteSpace(x.TestName) || !string.IsNullOrWhiteSpace(x.DoctorOrFacility) || !string.IsNullOrWhiteSpace(x.Notes) || !string.IsNullOrWhiteSpace(x.Value)).ToList();

    public static List<FinanceRecord> ParseFinanceExcel(Stream source, int year, int month) => ReadExcelRows(source).Select(row => new FinanceRecord
    {
        TransactionDate = ExcelOrDate(row.GetValueOrDefault("Date", ""), year, month),
        Type = row.GetValueOrDefault("Type", "Expense"), Category = row.GetValueOrDefault("Category", ""),
        Amount = decimal.TryParse(row.GetValueOrDefault("Amount", ""), NumberStyles.Number | NumberStyles.AllowCurrencySymbol, CultureInfo.InvariantCulture, out var amount) ? Math.Abs(amount) : 0,
        Merchant = row.GetValueOrDefault("Merchant", ""), Reference = row.GetValueOrDefault("Reference", ""),
        Source = row.GetValueOrDefault("Source", "Manual cash"), Notes = row.GetValueOrDefault("Notes", "")
    }).Where(x => x.Amount > 0 && (!string.IsNullOrWhiteSpace(x.Category) || !string.IsNullOrWhiteSpace(x.Merchant))).ToList();

    public static string FinanceCsvTemplate(int year, int month) => "Date,Type,Category,Amount,Merchant,Reference,Source,Notes\r\n";
    public static string MedicalCsvTemplate(int year, int month) => "Date,FamilyMemberId,FamilyMemberName,ClinicalCategory,RecordType,DoctorOrFacility,TestName,Value,Unit,ReferenceRange,Notes\r\n";

    public static string ToFinanceCsv(IEnumerable<FinanceRecord> records)
    {
        static string Q(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
        return "Id,Month,Year,Date,Type,Category,Merchant,Reference,Source,Amount,Notes,BillPrintedTotal,BillItems,Contributions\r\n" + string.Join("\r\n", records.Select(x => string.Join(',', Q(x.Id), x.TransactionDate.Month, x.TransactionDate.Year, x.TransactionDate.ToString("yyyy-MM-dd"), Q(x.Type), Q(x.Category), Q(x.Merchant), Q(x.Reference), Q(x.Source), x.Amount.ToString("0.00", CultureInfo.InvariantCulture), Q(x.Notes), x.BillPrintedTotal?.ToString("0.00", CultureInfo.InvariantCulture) ?? "", Q(JsonSerializer.Serialize(x.BillItems, JsonOptions)), Q(JsonSerializer.Serialize(x.Contributions, JsonOptions)))));
    }

    private static List<T> TryParseFinanceList<T>(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return [];
        try { return JsonSerializer.Deserialize<List<T>>(value, JsonOptions) ?? []; }
        catch (JsonException) { return []; }
    }

    public static string ToMedicalCsv(IEnumerable<MedicalRecord> records)
    {
        static string Q(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
        return "Id,Month,Year,Date,FamilyMemberId,FamilyMemberName,ClinicalCategory,RecordType,DoctorOrFacility,TestName,Value,Unit,ReferenceRange,Notes\r\n" + string.Join("\r\n", records.Select(x => string.Join(',', Q(x.Id), x.RecordedDate.Month, x.RecordedDate.Year, Q(x.RecordedDate.ToString("yyyy-MM-dd")), Q(x.FamilyMemberId), Q(x.FamilyMemberName), Q(x.ClinicalCategory), Q(x.RecordType), Q(x.DoctorOrFacility), Q(x.TestName), Q(x.Value), Q(x.Unit), Q(x.ReferenceRange), Q(x.Notes))));
    }

    private static string[] ParseCsvLine(string line)
    {
        var values = new List<string>(); var cell = new System.Text.StringBuilder(); var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '"' && quoted && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
            else if (ch == '"') quoted = !quoted;
            else if (ch == ',' && !quoted) { values.Add(cell.ToString()); cell.Clear(); }
            else cell.Append(ch);
        }
        values.Add(cell.ToString());
        return values.ToArray();
    }
}

