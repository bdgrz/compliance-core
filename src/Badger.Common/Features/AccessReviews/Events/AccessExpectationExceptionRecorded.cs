using Cntryl.Portia;
using Badger.Features.AccessReviews.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessReviews.Events;

/// <summary>
///     An expiring exception to an approved expectation was approved. The logical id of
///     <paramref name="Operation" /> is the command id, which is also the exception id; the complete
///     <see cref="AccessExpectationExceptionView" /> is verified immutable content.
/// </summary>
[Discriminator("bdgrz.access_expectation.exception_recorded", 2)]
public sealed record AccessExpectationExceptionRecorded(Uuid TenantId, Uuid SystemInstanceId, long Revision,
    ImmutableContentRef ExceptionContent, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
