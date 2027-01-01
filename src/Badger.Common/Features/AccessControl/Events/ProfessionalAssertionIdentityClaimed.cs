using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     The permanent claim of one signed assertion identity by one professional-duty change. The complete verified
///     tuple is the frozen intent the fact points to; the claim is never released.
/// </summary>
[Discriminator("bdgrz.professional-assertion-identity-claim.professional-assertion-identity-claimed", 1)]
public sealed record ProfessionalAssertionIdentityClaimed(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
