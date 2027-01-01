using Badger.Features.Retention.Commands;
namespace Badger.Features.Evidence.Models;

/// <summary>A short-lived opaque location for one authorized artifact download.</summary>
public sealed record EvidenceArtifactDownloadLink(Uri Location, DateTimeOffset ExpiresAt);
