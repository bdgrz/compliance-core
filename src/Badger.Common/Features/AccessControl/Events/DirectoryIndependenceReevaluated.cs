using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     A denial-only receipt that one accepted staff member's directory record changed after the acceptance. The
///     complete original <see cref="DirectoryIndependenceReevaluationView" /> is immutable content; the receipt never
///     reactivates an old acceptance. <paramref name="Revision" /> is the engagement revision after it.
/// </summary>
[Discriminator("bdgrz.independence.directory-reevaluated", 1)]
public sealed record DirectoryIndependenceReevaluated(Uuid TenantId, ImmutableContentRef ReevaluationContent,
    OperationProvenance Operation, ulong Revision, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
