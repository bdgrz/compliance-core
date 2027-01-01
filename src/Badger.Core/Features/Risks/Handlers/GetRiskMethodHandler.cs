using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Queries;
using Badger.Features.Risks.Readers;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Risks.Handlers;

/// <summary>Reads the small per-program method stream directly, so reads never lag writes.</summary>
public sealed class GetRiskMethodHandler(RiskMethodReader reader)
    : IRequestHandler<GetRiskMethod, RiskMethodVersionView>
{
    public async ValueTask<Result<RiskMethodVersionView>> HandleAsync(
        IRequestContext<GetRiskMethod> context, CancellationToken ct)
    {
        try
        {
            var version = await reader.CurrentAsync(context.Request.TenantId, context.Request.ProgramId, ct).ConfigureAwait(false);
            return Found(version);
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<RiskMethodVersionView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The exact risk method content cannot be verified.", error is ImmutableContentUnavailableException));
        }
    }

    internal static Result<RiskMethodVersionView> Found(RiskMethodVersionView? version) =>
        version is null
            ? Result<RiskMethodVersionView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The risk method version was not found."))
            : Result<RiskMethodVersionView>.Success(version);
}
