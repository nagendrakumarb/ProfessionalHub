using Microsoft.JSInterop;

namespace ProfessionalHub.Services;

public sealed class FinanceBalanceReminderService(
    ModuleRecordRepository records,
    IJSRuntime js,
    ILogger<FinanceBalanceReminderService> logger)
{
    public async Task<bool> SyncMonthAsync(IReadOnlyCollection<FinanceRecord> records, IReadOnlyCollection<FinanceContributor> contributors, int year, int month)
    {
        try
        {
            var current=await ReadAllAsync();
            var removed=current.Where(note=>note.IsFinanceBalanceReminder&&note.LinkedFinanceRecordDate.Year==year&&note.LinkedFinanceRecordDate.Month==month).ToArray();
            foreach(var note in removed)
            {
                var lease=await records.CheckoutAsync<StickyReminderSchedule>("Reminders","Sticky",note.Id,"Finance balance reminder cleanup");
                var version=lease.CheckoutVersionToken;
                await records.ReleaseWithoutChangesAsync(lease);
                var deleted=await records.DeleteAsync("Reminders","Sticky",note.Id,version);
                if(!deleted.IsSuccess) throw new IOException(deleted.Error ?? $"Could not remove reminder '{note.Id}'.");
            }

            var contributorNames=contributors.ToDictionary(x=>x.Id,x=>x.Name,StringComparer.Ordinal);
            var added=new List<StickyReminderSchedule>();
            void AddReminder(FinanceRecord record,string contributorId,string contributorName,string shareId,string paidBy,decimal amount,decimal settled,DateOnly? dueDate)
            {
                var outstanding=Math.Max(0m,amount-settled);
                if(outstanding<=0||paidBy=="Shared"||dueDate is null||string.IsNullOrWhiteSpace(contributorId))return;
                var person=contributorNames.GetValueOrDefault(contributorId,contributorName);
                var userOwes=paidBy=="Contributor";
                var dueText=dueDate.Value.ToString("dd MMM yyyy",System.Globalization.CultureInfo.InvariantCulture);
                var body=userOwes
                    ? $"You owe {person} {Money(outstanding)} for an amount they paid upfront. Due {dueText}. This balance updates from Income & expenditure."
                    : $"{person} owes you {Money(outstanding)} for an amount you paid upfront. Due {dueText}. This balance updates from Income & expenditure.";
                var dueAt=dueDate.Value.ToDateTime(new TimeOnly(9,0));
                added.Add(new StickyReminderSchedule
                {
                    Title=userOwes?$"Pay {person} · {Money(outstanding)}":$"Receive from {person} · {Money(outstanding)}",
                    Body=body,Color="mint",IsScheduled=true,RepeatMode="once",Cron="0 9 * * *",
                    ScheduledAtLocal=dueAt,StartDate=dueDate.Value,EndDate=dueDate.Value,NoExpiry=false,
                    IsFinanceBalanceReminder=true,LinkedFinanceRecordId=record.Id,LinkedFinanceShareId=shareId,
                    LinkedFinanceRecordDate=record.TransactionDate,CreatedUtc=DateTimeOffset.UtcNow
                });
            }

            foreach(var record in records)
            {
                foreach(var share in record.Contributions)AddReminder(record,share.ContributorId,share.ContributorName,share.Id,share.PaidBy,share.Amount,share.SettledAmount,share.DueDate);
                foreach(var line in record.BillItems)AddReminder(record,line.ContributorId,line.ContributorName,line.Id,line.PaidBy,line.Amount,line.SettledAmount,line.DueDate);
            }

            foreach(var note in added)
            {
                var created=await records.CreateAsync("Reminders","Sticky",note,x=>x.Id);
                if(!created.IsSuccess)throw new IOException(created.Error ?? $"Could not create finance balance reminder '{note.Id}'.");
            }

            var all=await ReadAllAsync();
            try
            {
                await js.InvokeVoidAsync("professionalHub.reminders.configure",all.Select(x=>new
                {
                    id=x.Id,title=x.Title,body=x.Body,isScheduled=x.IsScheduled,repeatMode=x.RepeatMode,cron=x.Cron,
                    startDate=x.StartDate.ToString("yyyy-MM-dd"),endDate=x.EndDate?.ToString("yyyy-MM-dd"),
                    noExpiry=x.NoExpiry,scheduledAtLocal=x.ScheduledAtLocal?.ToString("O")
                }).ToArray());
            }
            catch(Exception ex){logger.LogWarning(ex,"Finance balance reminders were saved but browser scheduling could not refresh.");}
            return true;
        }
        catch(Exception ex)
        {
            logger.LogError(ex,"Could not synchronize finance balance reminders for {Year}-{Month}.",year,month);
            return false;
        }
    }

    private async Task<List<StickyReminderSchedule>> ReadAllAsync()
    {
        var all = new List<StickyReminderSchedule>(); var offset = 0;
        while (true)
        {
            var page = await records.ListPageAsync<StickyReminderSchedule>(
                ModuleCollectionRegistry.GetRequiredFeatureFile("Reminders","Sticky"),
                "Reminders","Sticky",x=>x.Id,offset,100);
            all.AddRange(page.Items);
            if (!page.HasMore || page.Items.Count == 0) return all;
            offset += page.Items.Count;
        }
    }

    private async Task<List<StickyReminderSchedule>> ReadAllAsync()
    {
        var all = new List<StickyReminderSchedule>(); var offset = 0;
        while (true)
        {
            var page = await records.ListPageAsync<StickyReminderSchedule>(
                ModuleCollectionRegistry.GetRequiredFeatureFile("Reminders","Sticky"),
                "Reminders","Sticky",x=>x.Id,offset,100);
            all.AddRange(page.Items);
            if (!page.HasMore || page.Items.Count == 0) return all;
            offset += page.Items.Count;
        }
    }

    private static string Money(decimal amount)=>amount.ToString("C2",System.Globalization.CultureInfo.GetCultureInfo("en-IN"));
}
