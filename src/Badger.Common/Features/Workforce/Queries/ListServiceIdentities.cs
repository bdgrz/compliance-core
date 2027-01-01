using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Queries;

/// <summary>
///     Lists non-human identities ordered by display name. <c>UnownedOnly</c> keeps only unowned
///     work, so a filtered page may hold fewer items than the limit while a cursor remains.
/// </summary>
[Discriminator("bdgrz.workforce.service-identity.list", 1)]
public sealed record ListServiceIdentities(Uuid TenantId, bool? UnownedOnly = null,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ServiceIdentityView>>, IWorkforceRequest, ICallable;
