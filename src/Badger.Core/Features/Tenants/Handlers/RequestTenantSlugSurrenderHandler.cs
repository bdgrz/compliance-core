using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Proofs.Models;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
namespace Badger.Features.Tenants.Handlers;

/// <summary>
///     Starts the tenant's surrender of its confirmed slug.
/// </summary>
public sealed class RequestTenantSlugSurrenderHandler(NativeOperationExecutor operations, IImmutableContentStore content,
    TimeProvider clock) : IRequestHandler<RequestTenantSlugSurrender>
{
    const string CommandKind = "RequestTenantSlugSurrender";
    const string CurrentEpisode = "current";

    public ValueTask<Result> HandleAsync(IRequestContext<RequestTenantSlugSurrender> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty)
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A tenant is required.")));
        return UnitOperations.RunAsync(operations, content, clock, context, RegisterMemberHandler.ActorOf(context.Actor),
            request.CommandId, CommandKind, CurrentEpisode, null, selected => new Tenant(request.TenantId, selected),
            tenant => tenant.Acceptance, tenant => tenant.PrepareRequestSlugSurrender(request.Slug),
            (Tenant tenant, OperationProvenance operation, ImmutableContentRef response) => tenant.RequestSlugSurrender(operation, response, request.Slug));
    }
}
