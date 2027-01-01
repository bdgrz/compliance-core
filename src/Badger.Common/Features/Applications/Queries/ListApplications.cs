using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Queries;

[Discriminator("bdgrz.application.list", 1)]
public sealed record ListApplications(Uuid TenantId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ApplicationView>>, IRestrictedApplicationResourceReadRequest, ICallable;
