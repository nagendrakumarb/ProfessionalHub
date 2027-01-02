using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace ProfessionalHub.Services;

/// <summary>
/// Reconciles scheduled exam statuses through the module-owned Exams/Scheduled record collection.
/// Keeps persistence and lease ownership out of the shared application layout.
/// </summary>
public sealed class ScheduledExamReconciliationService(
    AuthenticationStateProvider authState,
    SessionFolderService yamlStore,
    ModuleRecordRepository records,
    GlobalToastService toasts)
{
    private const int PageSize = 100;
    private readonly SemaphoreSlim reconciliationGate = new(1, 1);

    public async Task ReconcileAsync()
    {
        if (!await reconciliationGate.WaitAsync(0)) return;
        try
        {
            var principal = (await authState.GetAuthenticationStateAsync()).User;
            if (principal.Identity?.IsAuthenticated != true) return;

            var storage = await yamlStore.StatusAsync();
            if (!storage.Mapped || !storage.PermissionGranted) return;

            var ownerId = BrowserExamStore.OwnerIdFor(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value);
            var settings = await records.GetAsync<Dictionary<string, string>>("Career", "Profile", "current");
            var interval = 60;
            if (settings is not null && int.TryParse(settings.GetValueOrDefault($"candidate-profile:{ownerId}:exam-reminder-minutes"), out var configured))
                interval = Math.Clamp(configured, 15, 1440);

            var now = DateTimeOffset.UtcNow;
            var offset = 0;
            while (true)
            {
                // Process bounded pages. Do not materialize the entire schedule collection:
                // reconciliation only needs the current owner's actionable records.
                var page = await records.ListPageAsync<StoredScheduledExam>("scheduled-exams.yaml", "Exams", "Scheduled", x => x.Id, offset, PageSize);
                if (page.Items.Count == 0) break;

                foreach (var item in page.Items)
                {
                    if (!string.Equals(item.OwnerId, ownerId, StringComparison.Ordinal)
                        || item.Status is not ("Scheduled" or "Started")
                        || !DateTimeOffset.TryParse(item.ScheduledUtc, out var start))
                        continue;

                    var changed = false;
                    if (item.Status == "Started")
                    {
                        if (now > start.AddMinutes(Math.Max(1, item.ExamDurationMinutes) + Math.Clamp(item.NoShowGraceMinutes, 0, 1440)))
                        {
                            item.Status = "Cancelled";
                            item.CancellationReason = "Automatically closed after an interrupted exam session";
                            changed = true;
                            try { await toasts.WarningAsync($"The interrupted {item.ExamTitle} session was closed."); } catch { }
                        }
                    }
                    else if (now > start.AddMinutes(Math.Clamp(item.NoShowGraceMinutes, 0, 1440)))
                    {
                        item.Status = "NoShow";
                        item.CancellationReason = "Automatically cancelled after the no-show grace period";
                        changed = true;
                        try { await toasts.ErrorAsync($"{item.ExamTitle} was automatically cancelled because you did not attend."); } catch { }
                    }
                    else if (now < start)
                    {
                        var last = DateTimeOffset.TryParse(item.LastReminderUtc, out var parsed) ? parsed : DateTimeOffset.MinValue;
                        if (last == DateTimeOffset.MinValue || now - last >= TimeSpan.FromMinutes(interval))
                        {
                            item.LastReminderUtc = now.ToString("O");
                            changed = true;
                            try { await toasts.InfoAsync($"Reminder: {item.ExamTitle} is scheduled for {start.ToLocalTime():f}."); } catch { }
                        }
                    }

                    if (changed)
                        await PersistReconciledScheduleAsync(item);
                }

                if (!page.HasMore) break;
                offset += page.Items.Count;
            }
        }
        catch
        {
            // Reconciliation is best-effort background work and must never block navigation.
        }
        finally
        {
            reconciliationGate.Release();
        }
    }

    private async Task PersistReconciledScheduleAsync(StoredScheduledExam changedItem)
    {
        var lease = await records.CheckoutAsync<StoredScheduledExam>("Exams", "Scheduled", changedItem.Id, "Scheduled exam reconciliation");
        try
        {
            var working = lease.WorkingCopy;
            working.Status = changedItem.Status;
            working.CancellationReason = changedItem.CancellationReason;
            working.LastReminderUtc = changedItem.LastReminderUtc;
            var returned = await records.ReturnAsync("Exams", "Scheduled", lease, working, x => x.Id);
            if (!returned.Success) throw new RecordConcurrencyConflictException(changedItem.Id);
        }
        finally
        {
            if (!lease.IsReleased) await records.ReleaseWithoutChangesAsync(lease);
        }
    }
}
