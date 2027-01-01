using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Queries;
using Badger.Features.Readiness.Readers;
namespace Badger.Features.Readiness.Handlers;

/// <summary>Reads one adopted assessment composed from its own owner streams.</summary>
public sealed class GetReadinessAssessmentHandler(ReadinessReader readiness)
    : IRequestHandler<GetReadinessAssessment, ReadinessAssessmentView>
{
    public async ValueTask<Result<ReadinessAssessmentView>> HandleAsync(
        IRequestContext<GetReadinessAssessment> context, CancellationToken ct)
    {
        var request = context.Request;
        try
        {
            return await readiness.ReadViewAsync(request.TenantId, request.ProgramId, request.AssessmentId, ct)
                .ConfigureAwait(false) is { } view
                ? Result<ReadinessAssessmentView>.Success(view)
                : Result<ReadinessAssessmentView>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The readiness assessment was not found."));
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<ReadinessAssessmentView>.Failure(Unverified(exception));
        }
    }

    internal static RequestError Unverified(ImmutableContentIntegrityException exception) => new(
        RequestErrorKind.Conflict, $"The readiness content cannot be verified: {exception.Message}",
        exception is ImmutableContentUnavailableException);
}
