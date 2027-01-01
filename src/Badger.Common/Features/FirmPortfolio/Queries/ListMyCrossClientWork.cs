using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Exports.Commands;
using Badger.Features.FirmPortfolio.Models;
using Badger.Features.Work.Commands;
namespace Badger.Features.FirmPortfolio.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.firm-portfolio.list-my-cross-client-work", 1)]
public sealed record ListMyCrossClientWork(Uuid TenantId, int? Limit = null, string? Cursor = null)
    : IRequest<Page<CrossClientWorkItemView>>, ITenantAccessRequest, ICallable;
