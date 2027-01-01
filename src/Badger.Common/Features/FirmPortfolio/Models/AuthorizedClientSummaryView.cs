using Cntryl.Portia;
namespace Badger.Features.FirmPortfolio.Models;

/// <summary>Client summary visible within the actor's authorized portfolio.</summary>
public sealed record AuthorizedClientSummaryView(Uuid TenantId, Uuid ClientTenantId,
    string Name, string Status, int ProgramCount, int OpenWorkCount, DateTimeOffset AsOf);
