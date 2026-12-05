using Microsoft.JSInterop;

namespace ProfessionalHub.Services;

public sealed class FinanceBalanceReminderService(CanonicalCollectionStore canonical, IJSRuntime js, ILogger<FinanceBalanceReminderService> logger)
{
    public async Task<bool> SyncMonthAsync(IReadOnlyCollection<FinanceRecord> records, IReadOnlyCollection<FinanceContributor> contributors, int year, int month)
    {
        try
        {
            var snapshot=await canonical.LoadAsync<StickyReminderSchedule>("sticky-reminders.yaml","Reminders","Sticky",x=>x.Id);
            var notes=snapshot.Items.ToList();
            var versions=snapshot.Versions.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
            var removed=notes.Where(note=>note.IsFinanceBalanceReminder&&note.LinkedFinanceRecordDate.Year==year&&note.LinkedFinanceRecordDate.Month==month).ToArray();
            foreach(var note in removed)
                await canonical.DeleteAsync("Reminders","Sticky",note.Id,versions.GetValueOrDefault(note.Id));
            notes.RemoveAll(note=>removed.Any(x=>x.Id==note.Id));
            var contributorNames = contributors.ToDictionary(x => x.Id, x => x.Name, StringComparer.Ordinal);
            void AddReminder(FinanceRecord record, string contributorId, string contributorName, string shareId, string paidBy, decimal amount, decimal settled, DateOnly? dueDate)
            {
                var outstanding = Math.Max(0m, amount - settled);
                if (outstanding <= 0 || paidBy == "Shared" || dueDate is null || string.IsNullOrWhiteSpace(contributorId)) return;
                var person = contributorNames.GetValueOrDefault(contributorId, contributorName);
                var userOwes = paidBy == "Contributor";
                var dueText = dueDate.Value.ToString("dd MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
                var body = userOwes
                    ? $"You owe {person} {Money(outstanding)} for an amount they paid upfront. Due {dueText}. This balance updates from Income & expenditure."
                    : $"{person} owes you {Money(outstanding)} for an amount you paid upfront. Due {dueText}. This balance updates from Income & expenditure.";
                var dueAt = dueDate.Value.ToDateTime(new TimeOnly(9, 0));
                notes.Add(new StickyReminderSchedule
                {
                    Title = userOwes ? $"Pay {person} · {Money(outstanding)}" : $"Receive from {person} · {Money(outstanding)}",
                    Body = body,
                    Color = "mint",
                    IsScheduled = true,
                    RepeatMode = "once",
                    Cron = "0 9 * * *",
                    ScheduledAtLocal = dueAt,
                    StartDate = dueDate.Value,
                    EndDate = dueDate.Value,
                    NoExpiry = false,
                    IsFinanceBalanceReminder = true,
                    LinkedFinanceRecordId = record.Id,
                    LinkedFinanceShareId = shareId,
                    LinkedFinanceRecordDate = record.TransactionDate,
                    CreatedUtc = DateTimeOffset.UtcNow
                });
            }
            foreach (var record in records)
            {
                foreach (var share in record.Contributions) AddReminder(record, share.ContributorId, share.ContributorName, share.Id, share.PaidBy, share.Amount, share.SettledAmount, share.DueDate);
                foreach (var line in record.BillItems) AddReminder(record, line.ContributorId, line.ContributorName, line.Id, line.PaidBy, line.Amount, line.SettledAmount, line.DueDate);
            }
            foreach(var note in notes.Where(x=>x.IsFinanceBalanceReminder&&x.LinkedFinanceRecordDate.Year==year&&x.LinkedFinanceRecordDate.Month==month&&!removed.Any(old=>old.Id==x.Id)))
                await canonical.SaveAsync("Reminders","Sticky",note,note.Id,null);
            try
            {
                await js.InvokeVoidAsync("professionalHub.reminders.configure", notes.Select(x => new { id = x.Id, title = x.Title, body = x.Body, isScheduled = x.IsScheduled, repeatMode = x.RepeatMode, cron = x.Cron, startDate = x.StartDate.ToString("yyyy-MM-dd"), endDate = x.EndDate?.ToString("yyyy-MM-dd"), noExpiry = x.NoExpiry, scheduledAtLocal = x.ScheduledAtLocal?.ToString("O") }).ToArray());
            }
            catch (Exception ex) { logger.LogWarning(ex, "Finance balance reminders were saved but browser scheduling could not refresh."); }
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not synchronize finance balance reminders for {Year}-{Month}.", year, month);
            return false;
        }
    }

    private static string Money(decimal amount) => amount.ToString("C2", System.Globalization.CultureInfo.GetCultureInfo("en-IN"));
}
