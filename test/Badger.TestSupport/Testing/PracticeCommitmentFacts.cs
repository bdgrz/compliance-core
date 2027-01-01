using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Services;
namespace Badger.Tests.Testing;

/// <summary>
///     Seeds the permanent practice walls of a person straight onto the practice commitment owners, exactly as the
///     acceptance process leaves them: a temporary reservation, the permanent commitment and the settlement of the
///     reservation, for both the staff member and the canonical user.
/// </summary>
static class PracticeCommitmentFacts
{
    static readonly ImmutableContentRef Placeholder = new(Uuid.Parse("00000000-0000-4000-8000-0000000000f4",
        System.Globalization.CultureInfo.InvariantCulture), new string('d', 64), 2, "application/json",
        "engagement-independence-intent.v1");

    /// <summary>Commits the staff member and the canonical user to the practice of one engagement.</summary>
    public static async Task CommitAsync(IServiceProvider provider, Uuid tenantId, Uuid engagementId, Uuid operationId,
        FirmStaffMemberView staff, ActorReference actor, DateTimeOffset at)
    {
        await CommitSubjectAsync(provider, tenantId, PracticeSubjectKind.Staff, staff.StaffMemberId, staff.Practice,
            engagementId, operationId, actor, at);
        await CommitSubjectAsync(provider, tenantId, PracticeSubjectKind.CanonicalUser, staff.UserId, staff.Practice,
            engagementId, operationId, actor, at);
    }

    /// <summary>Reserves, commits and settles one subject for the practice of one engagement.</summary>
    public static async Task CommitSubjectAsync(IServiceProvider provider, Uuid tenantId, PracticeSubjectKind kind,
        Uuid subjectId, string practice, Uuid engagementId, Uuid operationId, ActorReference actor, DateTimeOffset at)
    {
        await using var scope = provider.CreateAsyncScope();
        var executor = scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        var stream = PracticeSubjects.Stream(tenantId, kind, subjectId);
        OperationProvenance Child(string commandKind) => new(Uuid.CreateVersion4(), operationId, null, commandKind,
            actor, stream, "initial", 1, new string('a', 64), at, stream, stream, stream);
        var key = new ReservationKey(operationId, stream, 1, stream, "actual_staff_assignment");
        var reserve = Child(nameof(ReservePracticeIndependence));
        var commit = Child(nameof(CommitPracticeIndependence));
        var settle = Child(nameof(SettlePracticeIndependenceReservation));
        var reserved = await executor.ExecuteAsync(new PracticeIndependenceCommitment(tenantId, kind, subjectId,
            reserve.LogicalId, practice, engagementId).ForSourceUses(key), owner => AggregateOutcome.Commit(owner.Reserve(
            reserve, Placeholder, 1)), new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        Assert.True(reserved.IsSuccess, reserved.Error?.Message);
        var committed = await executor.ExecuteAsync(new PracticeIndependenceCommitment(tenantId, kind, subjectId,
            commit.LogicalId, selectedReservation: key).ForSourceUses(key), owner => AggregateOutcome.Commit(owner.Commit(
            commit, Placeholder, 1, practice, engagementId)), new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        Assert.True(committed.IsSuccess, committed.Error?.Message);
        var settled = await executor.ExecuteAsync(new PracticeIndependenceCommitment(tenantId, kind, subjectId,
            settle.LogicalId).ForSourceUses(key), owner => AggregateOutcome.Commit(owner.SettleReservation(
            settle, Placeholder, 1)), new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        Assert.True(settled.IsSuccess, settled.Error?.Message);
    }
}
