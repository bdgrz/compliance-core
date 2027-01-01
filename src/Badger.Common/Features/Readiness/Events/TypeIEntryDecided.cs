using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Readiness.Models;

namespace Badger.Features.Readiness.Events;

/// <summary>A complete historical assessment and copied plans behind management's decision.</summary>
[Discriminator("bdgrz.readiness.type_i_entry.decision_created", 1)]
public sealed record TypeIEntryDecided(Uuid TenantId, Uuid DecisionId, Uuid ProgramId,
    Uuid AssessmentId, string RuleVersion, DateTimeOffset AsOf, string InputFingerprint,
    string Verdict, string Outcome, IReadOnlyList<ReadinessGapView> OpenGaps, string Rationale,
    Uuid? ReplacesDecisionId, Uuid DeciderMemberId, ActorReference DecidedBy,
    DateTimeOffset DecidedAt, string AuthoredIntentSha256) : DomainEvent;
