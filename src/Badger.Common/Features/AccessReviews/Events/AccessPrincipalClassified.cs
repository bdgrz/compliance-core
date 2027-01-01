using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessReviews.Events;

/// <summary>
///     An explicit classification decision for one exact accepted principal; earlier decisions remain in history.
///     The decision number is the position of this fact in the principal's own stream.
///     <paramref name="DecisionContent" /> is the complete <see cref="AccessPrincipalClassificationView" />.
/// </summary>
[Discriminator("bdgrz.access_population.principal_classified", 2)]
public sealed record AccessPrincipalClassified(Uuid TenantId, Uuid PopulationId, string ProviderSubjectId,
    ImmutableContentRef DecisionContent, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
