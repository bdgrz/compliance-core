using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.MethodologyTemplates.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.methodology-templates.list-methodology-templates", 1)]
public sealed record ListMethodologyTemplates(Uuid TenantId, Uuid ProgramId, int? Limit = null, string? Cursor = null)
    : IRequest<Page<MethodologyTemplateSummaryView>>, IProgramReadRequest, ICallable;
