using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
namespace Badger.Features.Retention.Projections;

/// <summary>The current inspected artifact metadata used to fence a policy assignment.</summary>
public sealed record EvidenceHandlingPolicySourceSnapshot(
    ArtifactRetentionSource Source,
    ulong Position,
    long ContentLength,
    string SourceState,
    string SourceHandlingClass);
