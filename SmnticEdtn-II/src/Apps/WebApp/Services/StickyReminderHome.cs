using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

/// <summary>
/// Dedicated owner for the Reminders/Sticky canonical shelf. Components borrow isolated working copies and return or release each lease.
/// </summary>
public sealed class StickyReminderHome(CanonicalCollectionStore store) : ICanonicalHome<string, StickyReminderSchedule>
{
    public ValueTask<StickyReminderSchedule?> LocateAsync(string key, CancellationToken ct = default)
        => new(store.LocateAsync<StickyReminderSchedule>("Reminders", "Sticky", key, ct));
    public async ValueTask<CheckoutLease<string, StickyReminderSchedule>> CheckoutAsync(string key, CancellationToken ct = default)
        => await store.CheckoutAsync<StickyReminderSchedule>("Reminders", "Sticky", key, "Reminders", ct);
    public async ValueTask<CheckoutLease<string, StickyReminderSchedule>> CheckoutAsync(string key, string borrowerComponent, CancellationToken ct = default)
        => await store.CheckoutAsync<StickyReminderSchedule>("Reminders", "Sticky", key, borrowerComponent, ct);
    public ValueTask<ReturnResult> ReturnAsync(CheckoutLease<string, StickyReminderSchedule> lease, StickyReminderSchedule updated, CancellationToken ct = default)
        => new(store.ReturnAsync("Reminders", "Sticky", lease, updated, x => x.Id, ct));
    public ValueTask ReleaseWithoutChangesAsync(CheckoutLease<string, StickyReminderSchedule> lease)
        => store.ReleaseWithoutChangesAsync(lease);
}