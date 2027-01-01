using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Policies.Rules;
using Badger.Features.Programs.Readers;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Policies.Models;
using Badger.Features.Policies.Queries;
using Badger.Features.Policies.Readers;
namespace Badger.Features.Policies.Handlers;

/// <summary>Reads the authoritative policy stream, so the record never lags its commands.</summary>
public sealed class GetPolicyHandler(PolicyReader reader, TimeProvider clock)
    : IRequestHandler<GetPolicy, PolicyView>
{
    public async ValueTask<Result<PolicyView>> HandleAsync(IRequestContext<GetPolicy> context,
        CancellationToken ct)
    {
        var request = context.Request;
        var policy = await PolicySource.ReadAsync(reader, request.TenantId, request.ProgramId,
            request.PolicyId, ct).ConfigureAwait(false);
        return policy.IsSuccess
            ? Result<PolicyView>.Success(policy.Value.ToView(PolicySource.Today(clock)))
            : Result<PolicyView>.Failure(policy.Error);
    }
}
