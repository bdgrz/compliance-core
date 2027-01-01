using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Exports.Commands;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.MethodologyTemplates.Commands;

/// <summary>Proposes a reviewed client disposition for one published template successor.</summary>
[Discriminator("bdgrz.methodology-templates.propose-template-successor-adoption", 2)]
public sealed record ProposeTemplateSuccessorAdoption(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid TemplateId,
    string ApplicationKey, long ExpectedRevision, long NewTemplateVersion, string Disposition)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
