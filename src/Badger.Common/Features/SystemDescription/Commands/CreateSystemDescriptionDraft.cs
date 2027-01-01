using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.SystemDescription.Models;
namespace Badger.Features.SystemDescription.Commands;

/// <summary>Identified authored intent over its exact selected owner/version scope.</summary>
[Discriminator("bdgrz.system-description.create-system-description-draft", 2)]
public sealed record CreateSystemDescriptionDraft(Uuid TenantId, Uuid ProgramId, Uuid DescriptionId, Uuid ExaminationId, string Title, IReadOnlyList<SystemDescriptionSection> Sections) : IRequest, ICallable, IIdentifiedRequest, IProgramScopedRequest, IClientManagementMutationRequest
{
    Uuid IIdentifiedRequest.RequestId => DescriptionId;
}
