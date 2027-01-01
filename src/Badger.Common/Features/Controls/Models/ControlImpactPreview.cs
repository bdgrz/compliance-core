using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Remediation.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Controls.Models;

/// <summary>
///     Downstream effects of one pending successor or retirement. The digest binds a decision to
///     this exact preview; it does not infer criteria coverage, risk treatment, operating
///     effectiveness, or an audit conclusion.
/// </summary>
/// <param name="Kind">successor or retirement.</param>
/// <param name="TargetId">The successor draft version ID or the retirement proposal ID.</param>
public sealed record ControlImpactPreview(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    string Kind, Uuid TargetId, long Revision, Uuid? CurrentVersionId,
    IReadOnlyList<ControlChange> Changes,
    IReadOnlyList<ControlImpactContribution> Contributions,
    IReadOnlyList<string> PendingContexts, bool Complete, string Digest);
