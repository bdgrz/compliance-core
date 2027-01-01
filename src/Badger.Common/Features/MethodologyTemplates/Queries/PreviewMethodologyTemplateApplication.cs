using Cntryl.Portia;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.MethodologyTemplates.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.methodology-templates.preview-methodology-template-application", 1)]
public sealed record PreviewMethodologyTemplateApplication(Uuid TenantId, Uuid ProgramId, Uuid TemplateId)
    : IRequest<MethodologyTemplateApplicationPreview>, IProgramReadRequest, ICallable;
