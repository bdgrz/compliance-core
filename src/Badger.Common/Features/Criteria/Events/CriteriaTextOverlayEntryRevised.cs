using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Criteria.Events;

/// <summary>
///     One revision of the licensed text overlay of one criterion. The logical id of <paramref name="Operation" />
///     is the command id, and its actor and acceptance time are the attribution of the revision; the complete
///     supplied content is verified immutable content, so the license and text stay exact however large the text is.
/// </summary>
[Discriminator("bdgrz.criteria-overlay.entry-revised", 2)]
public sealed record CriteriaTextOverlayEntryRevised(Uuid TenantId, Uuid EditionId, string Identifier, long Revision,
    ImmutableContentRef OverlayContent, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
