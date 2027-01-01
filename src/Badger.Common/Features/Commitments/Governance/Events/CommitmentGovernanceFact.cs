using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Commitments.Governance.Models;
namespace Badger.Features.Commitments.Governance.Events;

public abstract record CommitmentGovernanceFact(Uuid TenantId, Uuid ProgramId, Uuid CommitmentId,
    long Revision, Uuid CommandId, string IntentSha256, Uuid ActorId, DateTimeOffset OccurredAt) : DomainEvent;
