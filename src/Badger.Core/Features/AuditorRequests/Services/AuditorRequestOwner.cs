using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Operations.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
namespace Badger.Features.AuditorRequests.Services;

static class AuditorRequestOwner
{
    public static async ValueTask<bool> IsActiveClientMemberAsync(IAggregateReader reader,
        Uuid tenantId, Uuid memberId, CancellationToken ct)
    {
        if (tenantId == Uuid.Empty || memberId == Uuid.Empty)
            return false;
        var member = await reader.HydrateAsync(Member.ForVerification(tenantId, memberId), ct)
            .ConfigureAwait(false);
        return member.IsRegistered && !member.IsSuspended && !member.IsDeprovisioned &&
               member.Affiliation == "client_personnel";
    }

    public static RequestError InvalidOwner() => new(RequestErrorKind.Validation,
        "The auditor request owner must be an active client member.");
}
