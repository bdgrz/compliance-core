using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.History;
using Badger.Features.Work.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Events;
namespace Badger.Features.Work.Readers;

/// <summary>Checks the complete actual preference prefix before a read, retry or scalar append.</summary>
public sealed class WorkPreferenceAggregateReader(IAggregateReader inner, IDomainEventReader events) : IAggregateReader
{
    public async ValueTask<T> HydrateAsync<T>(T aggregate, CancellationToken ct = default) where T : Aggregate
    {
        var owner = await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
        if (owner is not WorkDigestPreference preference)
            return owner;
        var facts = await NativeOwnerHistory.ReadAsync<DomainEvent>(events, preference, ct).ConfigureAwait(false);
        var view = new WorkDigestPreferenceView(true, null) { TimeZoneId = "UTC" };
        var logical = new HashSet<Uuid>();
        var digest = WorkPreferenceReplayCut.Empty;
        var metadata = WorkPreferenceReplayCut.Empty;
        var known = WorkPreferenceReplayCut.Empty;
        var nativeStarted = false;
        foreach (var fact in facts)
        {
            digest = WorkPreferenceReplayCut.Append(digest, fact);
            metadata = WorkPreferenceReplayCut.Append(metadata, fact, true);
            if (fact.Metadata.AggregateVersion <= preference.ReplayCut.KnownThroughVersion)
                known = WorkPreferenceReplayCut.Append(known, fact, true);
            switch (fact)
            {
                case WorkDigestPreferenceChanged legacy when !nativeStarted:
                    if (legacy.TenantId != preference.TenantId || legacy.MemberId != preference.Id ||
                        !WorkDigestSchedule.IsValidTimeZone(legacy.TimeZoneId))
                        throw Invalid();
                    view = new WorkDigestPreferenceView(legacy.EmailDigestEnabled, legacy.ChangedAt)
                    { TimeZoneId = WorkDigestSchedule.NormalizeTimeZoneId(legacy.TimeZoneId) };
                    break;
                case WorkDigestPreferenceRecorded native:
                    nativeStarted = true;
                    if (native.Operation is null || native.Preference is null || native.TenantId != preference.TenantId || native.MemberId != preference.Id ||
                        !WorkDigestSchedule.IsValidTimeZone(native.AuthoredTimeZoneId) ||
                        !logical.Add(native.Operation.LogicalId) || native.Operation.Actor.Kind != "member" ||
                        native.Operation.Actor.Id != preference.Id.ToString() ||
                        !NativeOwnerHistory.IsOwnRoot(preference, native.Operation, nameof(SetWorkDigestPreference), null) ||
                        native.Operation.AuthoredIntentSha256 != AuthoredIntentDigest.Compute(new SetWorkDigestPreference(
                            native.Operation.LogicalId, preference.TenantId, native.EmailDigestEnabled, native.AuthoredTimeZoneId)) ||
                        native.FirstResponse is null || native.OperationResult is not { Schema: "mutation-result-content.v1" })
                        throw Invalid();
                    var next = WorkDigestPreference.Decide(view, native.EmailDigestEnabled, native.AuthoredTimeZoneId, native.Operation.AcceptedAt);
                    if (next != native.Preference || native.NoChange != (next == view))
                        throw Invalid();
                    if (native.Operation.LogicalId == preference.Acceptance.SelectedLogicalId &&
                        (preference.Acceptance.SelectedFact is not { } selected || !selected.Equals(native) || selected.Metadata != native.Metadata))
                        throw Invalid();
                    view = next;
                    break;
                default:
                    throw Invalid();
            }
        }
        if (view != preference.Read())
            throw Invalid();
        preference.ReplayCut.Confirm(preference, digest, metadata, known);
        return owner;
    }
    static ImmutableContentIntegrityException Invalid() => new("The preference differs from its complete actual owner prefix.");
}
