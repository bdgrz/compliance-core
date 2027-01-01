using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.PolicyDistribution.Queries;
namespace Badger.Features.ControlMappings.Models;

/// <summary>
///     One attributable proposal of a mapping. <c>MappingId</c> is the id of this proposal; review and retirement
///     name it. Status is proposed, accepted, rejected, superseded, or retired; only an accepted version counts
///     toward coverage.
/// </summary>
public sealed record ControlCriterionMappingVersionView(int VersionNumber, Uuid MappingId,
    Uuid ControlVersionId, string Status, string Rationale, string ApplicabilityExplanation,
    ActorReference ProposedBy, DateTimeOffset ProposedAt, Uuid? ReviewDecisionId,
    ActorReference? ReviewedBy, string? ReviewRationale, DateTimeOffset? ReviewedAt,
    Uuid? SeparationOfDutiesWaiverId, ActorReference? RetiredBy, string? RetirementRationale,
    DateTimeOffset? RetiredAt);
