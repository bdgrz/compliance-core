using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Boundaries.Services;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Boundaries.Commands;
using Badger.Features.Boundaries.Models;
using Badger.Features.Programs.Aggregates;
namespace Badger.Features.Boundaries.Handlers;

public sealed class CreateBoundaryHandler(BoundaryOperations operations, IBoundaryReferenceValidator references)
    : IRequestHandler<CreateBoundary, BoundaryRegistration>
{
    public ValueTask<Result<BoundaryRegistration>> HandleAsync(IRequestContext<CreateBoundary> context, CancellationToken ct)
    {
        var request = context.Request;
        return operations.ExecuteAsync<CreateBoundary, BoundaryRegistration>(context, request.TenantId, request.ProgramId,
            request.BoundaryId, request.BoundaryId, nameof(CreateBoundary), null,
            async (snapshot, actor, at, token) =>
            {
                var program = await operations.Sources.HydrateAsync(new ComplianceProgram(request.TenantId, request.ProgramId), token).ConfigureAwait(false);
                return !program.IsCreated ? Result.Failure(new RequestError(RequestErrorKind.NotFound, "The program was not found."))
                    : await references.ValidateAsync(request.TenantId, request.ProgramId, request.Content, token).ConfigureAwait(false);
            },
            (rules, actor, at) =>
            {
                var result = rules.Create(request.ProgramId, Uuid.CreateVersion5(request.BoundaryId, "draft-1"), request.Content,
                    actor.MemberId, actor.Display, at);
                return result.IsSuccess ? Result.Success : Result.Failure(result.Error!);
            }, null, null, ct);
    }
}
