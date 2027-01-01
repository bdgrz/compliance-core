using Cntryl.Portia;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.MethodologyTemplates.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.methodology-templates.get-methodology-template-version", 1)]
public sealed record GetMethodologyTemplateVersion(Uuid TenantId, Uuid ProgramId, Uuid MethodologyTemplateVersionId)
    : IRequest<MethodologyTemplateVersionView>, IProgramReadRequest, ICallable;
