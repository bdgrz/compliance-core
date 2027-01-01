using Cntryl.Portia;
using Cntryl.Portia.Communications.Aws;
using Badger.Features.UserIdentities.Models;

namespace Badger.Adapters.Aws;

sealed class PortiaAwsMailTenantResolver(EmailChallengeDeliverySettings settings) : IAwsMailTenantResolver
{
    public ValueTask<AwsMailIdentity> ResolveAsync(TenantId tenantId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _ = tenantId;
        return ValueTask.FromResult(new AwsMailIdentity(settings.FromAddress!));
    }
}
