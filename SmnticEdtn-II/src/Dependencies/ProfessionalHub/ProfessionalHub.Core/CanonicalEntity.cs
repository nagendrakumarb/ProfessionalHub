namespace ProfessionalHub.CanonicalWorkspace;

/// <summary>Domain identity and canonical shelf metadata shared by all persisted entities.</summary>
public interface ICanonicalEntity<TKey> where TKey : notnull
{
    TKey Id { get; }
    string ModuleName { get; }
    string EntityFolder { get; }
    DateTimeOffset LastModifiedUtc { get; init; }
    string? VersionToken { get; init; }
}