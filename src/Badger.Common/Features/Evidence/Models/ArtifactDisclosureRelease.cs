namespace Badger.Features.Evidence.Models;

/// <summary>The artifact owner's answer to one requested disclosure.</summary>
public sealed record ArtifactDisclosureRelease(bool Released, string? RefusalReason)
{
    public static ArtifactDisclosureRelease Accepted { get; } = new(true, null);

    public static ArtifactDisclosureRelease Refused(string reason) => new(false, reason);
}
