using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Exports.Commands;
using Badger.Features.FirmPortfolio.Models;
namespace Badger.Features.FirmPortfolio.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.firm-portfolio.list-authorized-client-portfolio", 1)]
public sealed record ListAuthorizedClientPortfolio(Uuid TenantId, int? Limit = null, string? Cursor = null)
    : IRequest<Page<AuthorizedClientSummaryView>>, ITenantAccessRequest, ICallable;
