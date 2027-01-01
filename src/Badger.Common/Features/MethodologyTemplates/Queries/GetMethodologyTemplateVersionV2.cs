using Cntryl.Portia;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.Programs.Contracts;

namespace Badger.Features.MethodologyTemplates.Queries;

/// <summary>Reads actual published separate-draft entries without legacy authored-version attribution.</summary>
[Discriminator("bdgrz.methodology-templates.get-methodology-template-version", 2)]
public sealed record GetMethodologyTemplateVersionV2(Uuid TenantId, Uuid ProgramId, Uuid MethodologyTemplateVersionId)
    : IReadOnlyRequest, IRequest<MethodologyTemplatePublishedVersionView>, IProgramReadRequest, ICallable;
