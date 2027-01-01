using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Queries;

[Discriminator("bdgrz.application.relationships.list", 1)]
public sealed record ListDirectedApplicationRelationships(Uuid TenantId,
    Uuid ApplicationId, string Direction, int Limit = 50, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ApplicationRelationshipView>>, IApplicationInventoryRequest, ICallable;
