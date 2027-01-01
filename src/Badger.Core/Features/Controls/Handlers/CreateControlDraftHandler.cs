using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Kernel.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Commands;
using Badger.Features.Controls.Models;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Controls.Handlers;

public sealed class CreateControlDraftHandler(ControlOperations operations, IAggregateReader reader,
    IControlApplicabilityReferenceValidator applicability) : IRequestHandler<CreateControlDraft, ControlRegistration>
{
    public ValueTask<Result<ControlRegistration>> HandleAsync(IRequestContext<CreateControlDraft> context, CancellationToken ct)
    {
        var request = context.Request;
        var identifier = ControlDraft.NormalizeIdentifier(request.Identifier);
        var id = ControlDraft.IdFor(request.TenantId, request.ProgramId, identifier);
        var authored = request with
        {
            Identifier = identifier,
            Content = ControlRules.ValidateContent(request.Content) is null ? ControlRules.NormalizeContent(request.Content) : request.Content
        };
        return operations.ExecuteAsync<CreateControlDraft, ControlRegistration>(context, request.TenantId, request.ProgramId,
            id, id, nameof(CreateControlDraft), null,
            async (snapshot, actor, at, token) =>
            {
                if (ControlDraft.ValidateCreateInput(identifier, request.Content) is { } structural)
                    return Result.Failure(structural);
                var program = await reader.HydrateAsync(new ComplianceProgram(request.TenantId, request.ProgramId), token)
                    .ConfigureAwait(false);
                return !program.IsCreated ? Result.Failure(new RequestError(RequestErrorKind.NotFound, "The program was not found."))
                    : await applicability.ValidateAsync(request.TenantId, request.Content, token).ConfigureAwait(false);
            },
            (rules, actor, at) =>
            {
                var created = rules.Create(request.ProgramId, id, identifier, request.Content, actor.MemberId, actor.Display, at);
                return created.IsSuccess ? Result.Success : Result.Failure(created.Error!);
            }, null, null, ct, AuthoredIntentDigest.Compute(authored));
    }
}
