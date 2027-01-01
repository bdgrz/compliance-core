using Cntryl.Portia;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.MethodologyTemplates.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.methodology-templates.get-template-application", 1)]
public sealed record GetTemplateApplication(Uuid TenantId, Uuid ProgramId, Uuid TemplateApplicationId)
    : IReadOnlyRequest, IRequest<TemplateApplicationView>, IProgramReadRequest, ICallable;
