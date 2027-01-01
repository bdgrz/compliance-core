using Badger.Features.AccessControl.Models;
using Badger.Features.Criteria.Models;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Events;

/// <summary>Records one exact admitted summary operation that matched the current text and revision.</summary>
[Discriminator("bdgrz.criteria.summary-unchanged", 1)]
public sealed record CriterionSummaryUnchanged(CriterionSummaryIntent Intent, long ExecutionGeneration,
    ActorAttribution Actor, AccessAdmissionEvidence Admission, Uuid OperationClaimEventId) : DomainEvent;
