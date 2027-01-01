using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     Defines a team as a native operation on the team owner, accepted under the team id as its immutable creation
///     identity. An exact retry replays the original acceptance, even after deletion, and the same team id with a
///     different name conflicts instead of being silently ignored.
/// </summary>
public sealed class DefineTeamHandler(NativeOperationExecutor operations, IImmutableContentStore content,
    TimeProvider clock) : IRequestHandler<DefineTeam>
{
    const string CommandKind = "DefineTeam";
    const string InitialEpisode = "initial";

    public ValueTask<Result> HandleAsync(IRequestContext<DefineTeam> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.TeamId == Uuid.Empty)
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A tenant and team are required.")));
        return UnitOperations.RunAsync(operations, content, clock, context, RegisterMemberHandler.ActorOf(context.Actor),
            request.TeamId, CommandKind, InitialEpisode, null,
            selected => new Team(request.TenantId, request.TeamId, selected), team => team.Acceptance,
            team => team.PrepareDefine(request.Name),
            (Team team, OperationProvenance operation, ImmutableContentRef response) => team.Define(operation, response, request.Name));
    }
}
