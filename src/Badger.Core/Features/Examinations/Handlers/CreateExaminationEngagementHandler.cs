using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Examinations.Models;
using Badger.Features.Examinations.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Commands;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Readers;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Examinations.Handlers;

sealed class CreateExaminationEngagementHandler(ExaminationEngagementOperations operations,
    IAggregateReader reader, ReadinessReader readiness) : IRequestHandler<CreateExaminationEngagement>
{
    public ValueTask<Result> HandleAsync(IRequestContext<CreateExaminationEngagement> context, CancellationToken ct)
    {
        var request = context.Request;
        return operations.ExecuteAsync(context, request.TenantId, request.ProgramId, request.ExaminationId,
            request.ExaminationId, nameof(CreateExaminationEngagement), null, owner => owner.PrepareCreate(request.ProgramId),
            async (snapshot, operation, token) =>
            {
                var program = await readiness.ReadProgramAsync(request.TenantId, request.ProgramId, token).ConfigureAwait(false);
                var entries = await readiness.ReadEntryDecisionsAsync(request.TenantId, program, token).ConfigureAwait(false);
                if (entries.Count == 0 || entries[0].Outcome is not (ProgramReadiness.Approve or ProgramReadiness.ApproveWithExceptions))
                    return Result<ExaminationEngagementState>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "A Type I engagement requires an approved Type I entry decision."));
                var contacts = request.ManagementContactMemberIds ?? [];
                var invalid = await ExaminationManagementContacts.ValidateAsync(reader, request.TenantId, contacts, token)
                    .ConfigureAwait(false);
                if (invalid is not null)
                    return Result<ExaminationEngagementState>.Failure(invalid);
                var terms = new ExaminationEngagementContent(request.EngagementType, request.AuditFirm, request.PeriodStart,
                    request.PeriodEnd, request.TrustServicesCategories, request.BoundaryId, contacts);
                if (snapshot.Rules.Create(terms, ExaminationEngagement.Member(operation), operation.Actor.Display,
                        operation.AcceptedAt) is { } failure)
                    return ExaminationEngagementOperations.Failure(failure);
                return ExaminationEngagementOperations.FromRules(snapshot.Rules);
            }, ct);
    }
}
