using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Queries;
using Badger.Features.Risks.Readers;
namespace Badger.Features.Risks.Handlers;

public sealed class GetRiskMethodVersionHandler(RiskMethodReader reader)
    : IRequestHandler<GetRiskMethodVersion, RiskMethodVersionView>
{
    public async ValueTask<Result<RiskMethodVersionView>> HandleAsync(
        IRequestContext<GetRiskMethodVersion> context, CancellationToken ct)
    {
        try
        {
            var method = await reader.ReadAsync(context.Request.TenantId, context.Request.ProgramId, ct).ConfigureAwait(false);
            return GetRiskMethodHandler.Found(method.GetVersion(context.Request.Version));
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<RiskMethodVersionView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The exact risk method content cannot be verified.", error is ImmutableContentUnavailableException));
        }
    }
}
