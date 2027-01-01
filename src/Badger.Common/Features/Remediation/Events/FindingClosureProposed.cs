using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Events;

/// <summary>One closure proposal revision was recorded, retaining exact evidence and admitted-action selections.</summary>
[Discriminator("bdgrz.finding.closure.proposed", 1)]
public sealed record FindingClosureProposed(Uuid RequestId, Uuid TenantId, Uuid ProgramId, Uuid FindingId,
    long Revision, Uuid ClosureId, long ProposalRevision, FindingClosureTerms Terms,
    ImmutableSelectionManifest ActionsReliedOn, ActorReference ProposedBy, DateTimeOffset ProposedAt,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
