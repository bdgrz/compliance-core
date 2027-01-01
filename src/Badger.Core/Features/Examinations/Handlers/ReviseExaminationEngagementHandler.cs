using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Examinations.Models;
using Badger.Features.Examinations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Commands;
namespace Badger.Features.Examinations.Handlers;

sealed class ReviseExaminationEngagementHandler(ExaminationEngagementOperations operations, IAggregateReader reader)
    : IRequestHandler<ReviseExaminationEngagement>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReviseExaminationEngagement> context, CancellationToken ct)
    {
        var request = context.Request;
        return operations.ExecuteAsync(context, request.TenantId, request.ProgramId, request.ExaminationId,
            request.CommandId, nameof(ReviseExaminationEngagement), request.ExpectedRevision,
            owner => owner.PrepareWrite(request.ProgramId, request.ExpectedRevision, requireFrozen: false),
            async (snapshot, operation, token) =>
            {
                var current = snapshot.View!;
                var contacts = request.ManagementContactMemberIds ?? current.ManagementContactMemberIds;
                var invalid = await ExaminationManagementContacts.ValidateAsync(reader, request.TenantId, contacts, token)
                    .ConfigureAwait(false);
                if (invalid is not null)
                    return Result<ExaminationEngagementState>.Failure(invalid);
                var terms = new ExaminationEngagementContent(current.EngagementType, request.AuditFirm, request.PeriodStart,
                    request.PeriodEnd, request.TrustServicesCategories, current.BoundaryId, contacts);
                if (snapshot.Rules.Revise(request.ExpectedRevision, terms, ExaminationEngagement.Member(operation),
                        operation.Actor.Display, operation.AcceptedAt) is { } failure)
                    return ExaminationEngagementOperations.Failure(failure);
                return ExaminationEngagementOperations.FromRules(snapshot.Rules);
            }, ct);
    }
}
