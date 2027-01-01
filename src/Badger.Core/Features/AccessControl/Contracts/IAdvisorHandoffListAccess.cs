using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Contracts;

public interface IAdvisorHandoffListAccess
{
    ValueTask<AdvisorHandoffListVisibility> GetListVisibilityAsync(Uuid tenantId,
        Uuid programId, Uuid userId, CancellationToken ct = default);
}
