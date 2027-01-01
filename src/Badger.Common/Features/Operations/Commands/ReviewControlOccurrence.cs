using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Operations.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Retention.Models;
namespace Badger.Features.Operations.Commands;

/// <summary>
///     The reviewer's personal, independent decision on the latest attestation; HTTP-only. The
///     performer or recorder cannot review it without an approved waiver. <paramref name="CommandId" /> is the
///     logical operation identity and the review decision identity.
/// </summary>
[Discriminator("bdgrz.control.occurrence.review", 2)]
public sealed record ReviewControlOccurrence(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid OccurrenceId, long ExpectedRevision, Uuid AttestationId, string Outcome, string Rationale,
    IReadOnlyList<string>? RequestedActions = null, Uuid? SeparationOfDutiesWaiverId = null,
    string? FindingDecision = null, string? FindingRationale = null)
    : IRequest<ControlOccurrenceView>, IControlOperationRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
