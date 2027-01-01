using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Commands;
using Badger.Features.Controls.Models;
namespace Badger.Features.Controls.Handlers;

public sealed class ReviseControlDraftHandler(ControlOperations operations,
    IControlApplicabilityReferenceValidator applicability) : IRequestHandler<ReviseControlDraft>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReviseControlDraft> context, CancellationToken ct)
    {
        var request = context.Request;
        return operations.ExecuteUnitAsync(context, request.TenantId, request.ProgramId, request.ControlId,
            request.CommandId, nameof(ReviseControlDraft), request.ExpectedRevision,
            async (snapshot, actor, at, token) =>
            {
                if (ControlDraft.ValidateContent(request.Content) is { } structural)
                    return Result.Failure(structural);
                return snapshot.Rules.HasSameCurrentContent(request.Content) ? Result.Success
                    : await applicability.ValidateAsync(request.TenantId, request.Content, token).ConfigureAwait(false);
            },
            (rules, actor, at) => ControlOperations.Outcome(rules.Revise(request.ProgramId, request.ExpectedRevision,
                request.Content, actor.MemberId, actor.Display, at)),
            (rules, actor, at) => new ControlDraftRevisedContent(request.TenantId, request.ProgramId, request.ControlId,
                rules.Revision, ControlRules.NormalizeContent(request.Content), actor.MemberId, actor.Display, at)
            { StoredActor = actor.Snapshot }, null, ct);
    }
}
