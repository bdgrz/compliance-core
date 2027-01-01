using Cntryl.Portia;
using Badger.Features.PolicyDistribution.Queries;
namespace Badger.Features.Retention.Models;

/// <summary>A governance reference to existing content, never a second copy of it.</summary>
public sealed record ArtifactRetentionSource(Uuid TenantId, string SourceKind, Uuid SourceId, string ContentSha256);
