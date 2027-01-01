using Cntryl.Portia;
using Badger.Features.Work.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Work.Projections;

static class CriterionApplicabilityWorkItemDirectorySchema
{
    public static readonly KvDirectory<AccountableWorkItemProjectionRevision, string> Revisions =
        new("projection_revisions",
            ComplianceCoreJsonContext.Default.AccountableWorkItemProjectionRevision,
            static revision => revision.ProjectorName,
            static projectorName => [projectorName], []);

    public static readonly KvDirectoryIndex<CriterionApplicabilityWorkState> StatesByProgram = new(
        "by_program", 1, static state => [state.ProgramId.ToString(), state.LineId.ToString()]);

    public static readonly KvDirectory<CriterionApplicabilityWorkState, string> Decisions = new(
        "decisions", ComplianceCoreJsonContext.Default.CriterionApplicabilityWorkState,
        static state => DecisionKey(state.ProgramId, state.LineId),
        static key => [key], [StatesByProgram]);

    public static readonly KvDirectoryIndex<AccountableWorkItemView> ByProgram = new(
        "by_program", 1, static item =>
            [item.ProgramId.ToString(), item.WorkItemId.ToString()]);

    public static readonly KvDirectory<AccountableWorkItemView, Uuid> WorkItems = new(
        "accountable_work_items", ComplianceCoreJsonContext.Default.AccountableWorkItemView,
        static item => item.WorkItemId,
        static workItemId => [workItemId.ToString()], [ByProgram]);

    public static string DecisionKey(Uuid programId, Uuid lineId) =>
        $"{programId}\n{lineId}";
}
