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

/// <summary>Reads the mapping line holding one proposal from its own owner stream, its authoritative source.</summary>
public sealed class GetControlCriterionMappingHandler(ControlMappingReader mappings)
    : IRequestHandler<GetControlCriterionMapping, ControlCriterionMappingView>
{
    public ValueTask<Result<ControlCriterionMappingView>> HandleAsync(
        IRequestContext<GetControlCriterionMapping> context, CancellationToken ct) =>
        MappingLineFailures.ExecuteAsync(() => HandleCoreAsync(context, ct), ct);

    async ValueTask<Result<ControlCriterionMappingView>> HandleCoreAsync(
        IRequestContext<GetControlCriterionMapping> context, CancellationToken ct)
    {
        var request = context.Request;
        return await mappings.ReadViewAsync(request.TenantId, request.ProgramId, request.MappingId, ct)
                .ConfigureAwait(false) is { } view
            ? Result<ControlCriterionMappingView>.Success(view)
            : Result<ControlCriterionMappingView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The control criterion mapping was not found."));
    }
}
