using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Events;

/// <summary>
///     The root native fact of a finding. <paramref name="LinksManifest" /> is the complete original link list as
///     verified immutable content, so a large list is never an event-size rejection.
/// </summary>
[Discriminator("bdgrz.finding.raised", 3)]
public sealed record FindingRaisedV2(Uuid RequestId, Uuid TenantId, Uuid ProgramId, Uuid FindingId, long Revision,
    FindingSource Source, string Title, string Description, string Severity,
    string AffectedScope, Uuid OwnerMemberId, DateOnly DueOn, ImmutableContentRef LinksManifest,
    ActorReference RaisedBy, DateTimeOffset RaisedAt, string CreationKind, string? InitialActionSha256,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
