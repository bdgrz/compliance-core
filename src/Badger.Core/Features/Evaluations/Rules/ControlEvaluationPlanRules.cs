using System.Collections.ObjectModel;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Rules;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Evaluations.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Evaluations.Rules;

/// <summary>Pure plan authoring rules and immutable history composition; never retained by the native command owner.</summary>
public sealed class ControlEvaluationPlanRules
{
    const int MaximumObjectiveLength = 4000;
    readonly Uuid _tenantId;
    readonly Uuid _programId;
    readonly List<ControlEvaluationPlanVersionView> _versions = [];

    public Uuid TenantId => _tenantId;
    public Uuid ProgramId => _programId;
    public long Revision => _versions.LastOrDefault()?.Version ?? 0;
    public ControlEvaluationPlanVersionView? CurrentVersion => _versions.LastOrDefault();

    public Uuid Id { get; }

    public ControlEvaluationPlanRules(Uuid tenantId, Uuid programId, Uuid controlId) =>
        (_tenantId, _programId, Id) = (tenantId, programId, controlId);

    public IReadOnlyList<ControlEvaluationPlanVersionView> ReadVersions() => _versions.ToArray();

    public ControlEvaluationPlanVersionView? FindVersion(Uuid planVersionId) =>
        _versions.FirstOrDefault(version => version.PlanVersionId == planVersionId);

    public CommandFailure? Define(long expectedVersion, Uuid controlVersionId,
        Uuid planVersionId, string objective,
        IReadOnlyList<EvaluationProcedureStep>? steps, bool testerIndependenceRequired,
        Uuid authoredByMemberId, ActorReference author, DateTimeOffset definedAt)
    {
        ArgumentNullException.ThrowIfNull(author);
        if (controlVersionId == Uuid.Empty || planVersionId == Uuid.Empty ||
            authoredByMemberId == Uuid.Empty ||
            string.IsNullOrWhiteSpace(objective) || objective.Trim().Length > MaximumObjectiveLength)
            return CommandFailure.InvalidContent(
                "An evaluation plan version requires an objective and an attributed author.");
        if (ControlEvaluationRules.ValidateProcedure(steps) is { } invalid)
            return invalid;
        if (steps!.SelectMany(static step => step.InspectedItems).Any(item =>
                item.Kind == "control" && (item.Reference != Id.ToString() ||
                    item.Version != controlVersionId.ToString())))
            return CommandFailure.InvalidContent(
                "A control scope reference must match the plan control and exact control version.");

        var existing = FindVersion(planVersionId);
        if (existing is not null)
            return existing.ControlVersionId == controlVersionId &&
                   existing.Objective == objective.Trim() &&
                   existing.TesterIndependenceRequired == testerIndependenceRequired &&
                   existing.AuthoredByMemberId == authoredByMemberId &&
                   SameSteps(existing.Steps, Normalize(steps))
                ? null
                : CommandFailure.StateConflict(
                    "The evaluation plan version ID was already used for different content.");

        if (expectedVersion != Revision)
            return CommandFailure.ForVersion(VersionedRecordRules.StaleRevision(
                "control evaluation plan", Revision));

        _versions.Add(new ControlEvaluationPlanVersionView(_tenantId, _programId, Id,
            controlVersionId, planVersionId, Revision + 1, objective.Trim(), Normalize(steps),
            testerIndependenceRequired, authoredByMemberId, author, definedAt));
        return null;
    }

    static bool SameSteps(IReadOnlyList<EvaluationProcedureStep> left,
        ReadOnlyCollection<EvaluationProcedureStep> right) => left.Count == right.Count &&
        left.Zip(right).All(static pair => pair.First.Assertion == pair.Second.Assertion &&
            pair.First.Method == pair.Second.Method &&
            pair.First.ExpectedCondition == pair.Second.ExpectedCondition &&
            pair.First.InspectedItems.SequenceEqual(pair.Second.InspectedItems));

    static ReadOnlyCollection<EvaluationProcedureStep> Normalize(
        IReadOnlyList<EvaluationProcedureStep>? steps) => Array.AsReadOnly((steps ?? []).Select(
            static step => new EvaluationProcedureStep(step.Assertion, step.Method,
                Array.AsReadOnly(step.InspectedItems.Select(static item =>
                    new EvaluationInspectedItem(item.Kind.Trim(), item.Reference.Trim(),
                        item.Version.Trim())).ToArray()), step.ExpectedCondition.Trim())).ToArray());
}
