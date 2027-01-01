using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Exports.Commands;
using Badger.Features.FirmPortfolio.Models;
namespace Badger.Features.FirmPortfolio.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.firm-portfolio.get-authorized-client-summary", 1)]
public sealed record GetAuthorizedClientSummary(Uuid TenantId, Uuid ClientTenantId)
    : IRequest<AuthorizedClientSummaryView>, ITenantAccessRequest, ICallable;
