using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Badger.Features.Programs.Contracts;
using Badger.Features.SystemDescription.Models;
namespace Badger.Features.SystemDescription.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.system-description.list-system-description-versions", 1)]
public sealed record ListSystemDescriptionVersions(Uuid TenantId, Uuid ProgramId, Uuid SystemDescriptionId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<SystemDescriptionVersionView>>, IProgramReadRequest, ICallable;
