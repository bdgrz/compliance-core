using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Authorizers;
using Badger.Features.Work.Queries;
using Badger.Features.Work.Readers;
namespace Badger.Features.Work.Handlers;

/// <summary>
///     The actor's weekly digest content for this week: assigned items that are overdue or due in
///     the next seven days, read from current source state. Email delivery is not part of R2-11c's
///     in-product scope; the email preference is reported so a later sender can honor it.
/// </summary>
public sealed class GetWorkDigestHandler(WorkQueueReader queue, IAggregateReader reader)
    : IRequestHandler<GetWorkDigest, WorkDigestView>
{
    const int DueSoonDays = 7;

    public async ValueTask<Result<WorkDigestView>> HandleAsync(IRequestContext<GetWorkDigest> context,
        CancellationToken ct)
    {
        var request = context.Request;
        var actor = OperationsActor.From(context.Actor, request.TenantId);
        var read = await queue.ReadAsync(request.TenantId, request.ProgramId, actor,
            DueSoonDays, ct).ConfigureAwait(false);
        if (!read.IsSuccess)
            return Result<WorkDigestView>.Failure(read.Error);
        var snapshot = read.Value;
        var today = snapshot.Today;
        var mine = snapshot.Entries.Select(static entry => entry.Item)
            .Where(item => item.AssigneeMemberId == actor.MemberId && item.DueOn is not null)
            .ToArray();
        var weekOf = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var preference = await reader.HydrateAsync(new WorkDigestPreference(request.TenantId,
            actor.MemberId), ct).ConfigureAwait(false);
        return Result<WorkDigestView>.Success(new WorkDigestView(
            Uuid.CreateVersion5(actor.MemberId, string.Create(CultureInfo.InvariantCulture,
                $"digest:{request.ProgramId}:{weekOf:yyyy-MM-dd}")),
            weekOf, preference.Read().EmailDigestEnabled,
            mine.Where(item => item.DueOn < today).ToArray(),
            mine.Where(item => item.DueOn >= today && item.DueOn <= today.AddDays(DueSoonDays))
                .ToArray()));
    }
}
