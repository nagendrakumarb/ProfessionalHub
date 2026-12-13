using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>
/// Reconciles scheduled exam statuses through the Exams/Scheduled canonical shelf.
/// Keeps persistence and lease ownership out of the shared application layout.
/// </summary>
public sealed class ScheduledExamReconciliationService(
    AuthenticationStateProvider authState,
    SessionYamlStore yamlStore,
    ICanonicalShelfCatalog<StoredScheduledExam> catalog,
    ICanonicalHome<string, StoredScheduledExam> home,
    GlobalToastService toasts)
{
    private readonly SemaphoreSlim reconciliationGate = new(1, 1);

    public async Task ReconcileAsync()
    {
        await reconciliationGate.WaitAsync();
        try
        {
            var principal = (await authState.GetAuthenticationStateAsync()).User;
            if (principal.Identity?.IsAuthenticated != true) return;

            var storage = await yamlStore.StatusAsync();
            if (!storage.Mapped || !storage.PermissionGranted) return;

            var ownerId = BrowserExamStore.OwnerIdFor(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value);
            var schedulesTask = catalog.ReadAllPagesAsync();
            var settingsTask = yamlStore.ReadAsync<Dictionary<string, string>>("candidate-profile.yaml");
            await Task.WhenAll(schedulesTask, settingsTask);

            var interval = 60;
            var settings = await settingsTask;
            if (settings is not null && int.TryParse(settings.GetValueOrDefault($"candidate-profile:{ownerId}:exam-reminder-minutes"), out var configured))
                interval = Math.Clamp(configured, 15, 1440);

            var now = DateTimeOffset.UtcNow;
            var changedSchedules = new List<StoredScheduledExam>();
            foreach (var item in await schedulesTask)
            {
                if (item.OwnerId != ownerId || item.Status is not ("Scheduled" or "Started")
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

                if (changed) changedSchedules.Add(item);
            }

            foreach (var changedItem in changedSchedules)
            {
                var lease = await home.CheckoutAsync(changedItem.Id, "Scheduled exam reconciliation");
                try
                {
                    var working = lease.WorkingCopy;
                    working.Status = changedItem.Status;
                    working.CancellationReason = changedItem.CancellationReason;
                    working.LastReminderUtc = changedItem.LastReminderUtc;
                    var returned = await home.ReturnAsync(lease, working);
                    if (!returned.Success) throw new CanonicalConflictException(changedItem.Id);
                }
                finally
                {
                    if (!lease.IsReleased) await home.ReleaseWithoutChangesAsync(lease);
                }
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
}
