using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.ControlMappings.Commands;

/// <summary>
///     Accepts or rejects the pending proposal named by <paramref name="MappingId" /> at the exact revision of its
///     mapping line. <paramref name="CommandId" /> is the logical operation identity of this review.
/// </summary>
[Discriminator("bdgrz.control_mapping.review", 2)]
public sealed record ReviewControlCriterionMapping(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid MappingId,
    long ExpectedRevision, string Outcome, string Rationale, Uuid? SeparationOfDutiesWaiverId = null)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
