using Cntryl.Portia;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.Tenants.Contracts;

namespace Badger.Features.MethodologyTemplates.Queries;

/// <summary>Reads the platform operator's separate-draft line header.</summary>
[Discriminator("bdgrz.methodology-templates.get-methodology-template-line", 1)]
public sealed record GetMethodologyTemplateLine(Uuid TemplateId)
    : IReadOnlyRequest, IRequest<MethodologyTemplateLineView>, IPlatformOperatorRequest, ICallable;
