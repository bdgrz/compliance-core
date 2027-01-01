using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Events;

/// <summary>An attributed analysis revision; the original finding source remains immutable.</summary>
[Discriminator("bdgrz.finding.analysis.revised", 1)]
public sealed record FindingAnalysisRevised(Uuid RequestId, Uuid TenantId, Uuid ProgramId, Uuid FindingId,
    long Revision, string Analysis, string Severity, IReadOnlyList<FindingLink> AffectedRecords,
    ActorReference RevisedBy, DateTimeOffset RevisedAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
