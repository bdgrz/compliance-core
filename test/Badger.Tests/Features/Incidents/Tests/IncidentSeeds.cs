using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Models;
using Badger.Features.Incidents.Persistence;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Incidents.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.Incidents.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Incidents.Tests;

/// <summary>Publishes pure fixture rules through the same compact native append and immutable proof seams as production.</summary>
static class IncidentSeeds
{
    public static async ValueTask<ComplianceIncident> WriteAsync(IAggregateWriter writer, IImmutableContentStore content, ComplianceIncidentRules source)
    {
        var owner = await OwnerAsync(content, source);
        await writer.SaveAsync(owner, new RequestDispatchContext(RequestActor.System));
        source.ClearPendingChanges();
        return owner;
    }
    public static async ValueTask<ComplianceIncident> OwnerAsync(IImmutableContentStore content, ComplianceIncidentRules source)
    {
        var owner = new ComplianceIncident(source.TenantId, source.ProgramId, source.Id);
        var cursor = new ComplianceIncidentRules(source.TenantId, source.ProgramId, source.Id);
        await AppendAsync(owner, cursor, null, source.AppliedChanges, content);
        return owner;
    }
    public static async ValueTask<ComplianceIncident> AppendAsync(IAggregateWriter writer, ComplianceIncidentReader reader, IImmutableContentStore content, ComplianceIncidentRules source)
    {
        var snapshot = await reader.ReadAsync(source.TenantId, source.ProgramId, source.Id);
        await AppendAsync(snapshot.Owner, snapshot.Rules, snapshot.Authority, source.PendingChanges.ToArray(), content);
        await writer.SaveAsync(snapshot.Owner, new RequestDispatchContext(RequestActor.System));
        source.ClearPendingChanges();
        return snapshot.Owner;
    }
    static async ValueTask AppendAsync(ComplianceIncident owner, ComplianceIncidentRules cursor, ComplianceIncidentCurrentAuthority? prior,
        IReadOnlyList<object> changes, IImmutableContentStore content)
    {
        foreach (var value in changes)
        {
            var before = cursor.Current;
            cursor.ClearPendingChanges();
            cursor.RaiseEvent(value);
            var state = cursor.Current!;
            var kind = value switch
            {
                ComplianceIncidentRecordedBody => nameof(RecordComplianceIncident),
                ComplianceIncidentRevisedBody => nameof(ReviseComplianceIncident),
                ComplianceIncidentImpactAssessedBody => nameof(AssessComplianceIncident),
                ComplianceIncidentSystemDescriptionDecisionRecordedBody => nameof(RecordComplianceIncidentSystemDescriptionDecision),
                IncidentResolutionRecordedBody => nameof(RecordComplianceIncidentResolution),
                _ => throw new InvalidOperationException("Another incident fixture mutation kind."),
            };
            var command = before is null ? owner.Id : Uuid.CreateVersion5(owner.Id, $"seed:{owner.NativeSequence + 1}:{kind}");
            var actor = kind == nameof(RecordComplianceIncidentSystemDescriptionDecision)
                ? ActorReference.ForSystemProcess("system", "system") : ActorReference.ForMember(state.ActorMemberId, state.ActorDisplay);
            var op = OwnerProvenance.For(owner, command, kind, actor, owner.Id.ToString(), before is null || kind == nameof(RecordComplianceIncidentSystemDescriptionDecision)
                ? null : unchecked((ulong)before.Revision), AuthoredIntentDigest.Compute(state), state.UpdatedAt) with
            { FirstOwner = owner.Stream };
            var frozen = await ComplianceIncidentContentStore.FreezeAsync(content, before, prior, owner.Header, cursor, kind, CancellationToken.None);
            var response = await NativeContent.FreezeUnitAsync(content, owner.TenantId);
            var first = await FirstResponses.FreezeAsync(content, owner.TenantId.ToString(), response.Response);
            var result = owner.Append(ComplianceIncidentContentStore.Fact(frozen, owner.NativeSequence + 1, op, first, response.Result), frozen, owner.NativeSequence, owner.CommittedStreamPosition);
            Assert.True(result.IsSuccess, result.Error?.Message);
            prior = frozen.Authority;
        }
    }
}
