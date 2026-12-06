using ProfessionalHub.CanonicalWorkspace;

namespace ProfessionalHub.Services;

public sealed class DirectoryPerson : ICanonicalEntity<string>
{
    public string ModuleName => "Directory";
    public string EntityFolder => "People";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string EntityType { get; set; } = "Family Member";
    public string Relationship { get; set; } = "";
    public string Mobile { get; set; } = "";
    public string WhatsApp { get; set; } = "";
    public string Email { get; set; } = "";
    public string Address { get; set; } = "";
    public string Notes { get; set; } = "";
    public DateOnly? Birthday { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class VaultRecord : ICanonicalEntity<string>
{
    public string ModuleName => "Vault";
    public string EntityFolder => "Entries";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Category { get; set; } = "Identity & Personal";
    public string PersonId { get; set; } = "";
    public string PersonName { get; set; } = "YOU";
    public string Details { get; set; } = "";
    public bool ProtectDetails { get; set; }
    public string? EncryptedSecret { get; set; }
    public string? SecretIv { get; set; }
    public string? SecretSalt { get; set; }
    public DateOnly? MaturityDate { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public DateOnly? RenewalDate { get; set; }
    public List<VaultProof> Proofs { get; set; } = [];
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class VaultProof
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Label { get; set; } = "";
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "application/octet-stream";
    public long Size { get; set; }
    public DateTimeOffset AddedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class StoredGalleryPhoto : ICanonicalEntity<string>
{
    public string Id => FileId;
    public string ModuleName => "Vault";
    public string EntityFolder => "Media";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string OwnerId { get; set; } = "gallery";
    public string FileId { get; set; } = "";
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "image/jpeg";
    public long Size { get; set; }
    public string PersonId { get; set; } = "";
    public string Label { get; set; } = "";
    public string Url { get; set; } = "";
}

public sealed class VaultAuditEntry : ICanonicalEntity<string>
{
    public string Id => AuditId;
    public string ModuleName => "Vault";
    public string EntityFolder => "Audit";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string AuditId { get; set; } = Guid.NewGuid().ToString("N");
    public string VaultItemId { get; set; } = "";
    public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;
    public string ActorId { get; set; } = "local-user";
    public string ActionType { get; set; } = "Updated";
    public string FieldOrProofChanged { get; set; } = "";
    public string OldValueSummary { get; set; } = "";
    public string NewValueSummary { get; set; } = "";
    public string PreviousHash { get; set; } = "";
    public string IntegrityHash { get; set; } = "";
}

public sealed class VaultReminderState : ICanonicalEntity<string>
{
    public string Id => Key;
    public string ModuleName => "Vault";
    public string EntityFolder => "ReminderState";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string Key { get; set; } = "";
    public DateTimeOffset? SnoozedUntilUtc { get; set; }
    public DateTimeOffset? AcknowledgedUtc { get; set; }
}

public sealed class PrescriptionMedication : ICanonicalEntity<string>
{
    public string ModuleName => "Health";
    public string EntityFolder => "Prescriptions";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string BrandName { get; set; } = "";
    public string GenericName { get; set; } = "";
    public string Composition { get; set; } = "";
    public string Dosage { get; set; } = "";
    public string Frequency { get; set; } = "";
    public string Timing { get; set; } = "";
    public string PersonId { get; set; } = "";
    public string PersonName { get; set; } = "YOU";
    public string Prescriber { get; set; } = "";
    public DateOnly? PrescribedOn { get; set; }
    public string Notes { get; set; } = "";
}

public sealed class QuickCaptureItem : ICanonicalEntity<string>
{
    public string ModuleName => "Notes";
    public string EntityFolder => "Captures";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateOnly? Date { get; set; }
    public string KeyName { get; set; } = "Courier waybill";
    public string KeyValue { get; set; } = "";
    public DateTimeOffset CapturedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class CommunicationSettings : ICanonicalEntity<string>
{
    public string Id => "current";
    public string Id => "current";
    public string ModuleName => "Communications";
    public string EntityFolder => "Settings";
    public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string? VersionToken { get; init; }

    public string SenderName { get; set; } = "";
    public string SenderEmail { get; set; } = "";
    public string Signature { get; set; } = "";
    public string LinkedInProfileUrl { get; set; } = "";
    public string LinkedInClientId { get; set; } = "";
    public string LinkedInRedirectUri { get; set; } = "";
    public string LinkedInApiVersion { get; set; } = "";
    public string LinkedInAuthorUrn { get; set; } = "";
}
