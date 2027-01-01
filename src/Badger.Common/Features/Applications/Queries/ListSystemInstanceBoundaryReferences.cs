using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Queries;

[Discriminator("bdgrz.system_instance.boundary_references.list", 1)]
/// <summary>Lists current draft and current or historical approved references, after source catchup.</summary>
public sealed record ListSystemInstanceBoundaryReferences(Uuid TenantId, Uuid ApplicationId,
    Uuid SystemInstanceId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ApplicationBoundaryReferenceView>>, IRestrictedApplicationResourceReadRequest,
        ICallable;
