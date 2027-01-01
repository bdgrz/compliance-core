using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.ControlMappings.Models;
using Badger.Features.ControlMappings.Queries;
using Badger.Features.ControlMappings.Readers;
namespace Badger.Features.ControlMappings.Handlers;

/// <summary>Reads the applicability line holding one proposal from its own owner stream, its authoritative source.</summary>
public sealed class GetCriterionApplicabilityHandler(ApplicabilityReader applicability)
    : IRequestHandler<GetCriterionApplicability, CriterionApplicabilityView>
{
    public ValueTask<Result<CriterionApplicabilityView>> HandleAsync(
        IRequestContext<GetCriterionApplicability> context, CancellationToken ct) =>
        MappingLineFailures.ExecuteAsync(() => HandleCoreAsync(context, ct), ct);

    async ValueTask<Result<CriterionApplicabilityView>> HandleCoreAsync(
        IRequestContext<GetCriterionApplicability> context, CancellationToken ct)
    {
        var request = context.Request;
        return await applicability.ReadViewAsync(request.TenantId, request.ProgramId, request.DecisionId, ct)
                .ConfigureAwait(false) is { } view
            ? Result<CriterionApplicabilityView>.Success(view)
            : Result<CriterionApplicabilityView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The criterion applicability decision was not found."));
    }
}
