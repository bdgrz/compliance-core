using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.Programs.Contracts;

namespace Badger.Features.MethodologyTemplates.Queries;

/// <summary>Lists separate-draft templates with an actual published version for the authorized program.</summary>
[Discriminator("bdgrz.methodology-templates.list-methodology-templates", 2)]
public sealed record ListMethodologyTemplatesV2(Uuid TenantId, Uuid ProgramId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<MethodologyTemplateSummaryView>>, IProgramReadRequest, ICallable;
