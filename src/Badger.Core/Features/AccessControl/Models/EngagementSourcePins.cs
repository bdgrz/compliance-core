using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.UserIdentities.Handlers;
namespace Badger.Features.AccessControl.Models;

/// <summary>
///     Pins the exact sources an engagement operation relies on, each as a <see cref="SourceUseRequirement" /> that its
///     own use receiver holds before the operation is authorized. A pin that no longer matches the evidence the caller
///     verified means a source changed while the operation was prepared, and the caller reloads and retries.
/// </summary>
sealed class EngagementSourcePins(IAggregateReader reader, IImmutableContentStore content,
    IndependenceRuleCatalogReader ruleSources, IndependenceRuleRatificationReader ratificationSources)
{
    /// <summary>The pin of one staff record at the exact revision the caller verified, or null when it moved.</summary>
    public async ValueTask<SourceUseRequirement?> StaffAsync(Uuid staffMemberId, long expectedRevision,
        CancellationToken ct)
    {
        var staff = await reader.HydrateAsync(new FirmStaffRecord(staffMemberId), ct).ConfigureAwait(false);
        return staff.Latest is { } latest && (long)latest.Revision == expectedRevision
            ? new SourceUseRequirement(staff.Stream, NativeFactReference.Of(staff.Stream, latest), latest.Revision,
                SourceUsePurpose.EngagementPersonalDecision, latest.StaffContent)
            : null;
    }

    /// <summary>The pins of the partner's staff record and engagement-partner designation, or null when either moved.</summary>
    public async ValueTask<IReadOnlyList<SourceUseRequirement>?> PartnerAsync(Uuid tenantId, Uuid userId,
        CurrentProfessionalDuty duty, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(duty);
        var staff = await StaffAsync(duty.Staff.StaffMemberId, duty.Staff.Revision, ct).ConfigureAwait(false);
        var designation = await reader.HydrateAsync(new FirmProfessionalDutyDesignation(userId,
            FirmProfessionalDuty.EngagementPartner, tenantId), ct).ConfigureAwait(false);
        if (staff is null || designation.Latest is not DomainEvent latestDuty ||
            designation.LatestContent is not { } dutyContent ||
            (long)designation.Revision != duty.Designation.Revision)
            return null;
        return
        [
            staff,
            new SourceUseRequirement(designation.Stream, NativeFactReference.Of(designation.Stream, latestDuty),
                designation.Revision, SourceUsePurpose.EngagementPersonalDecision, dutyContent),
        ];
    }

    /// <summary>The pins of the draft rule catalog and the ratification catalog of the active ratified rules, or null when they moved.</summary>
    public async ValueTask<IReadOnlyList<SourceUseRequirement>?> RulesAsync(IndependenceRuleVersionView rules,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var catalog = (await ruleSources.ReadAsync(ct).ConfigureAwait(false)).Owner;
        var currentRatification = await ratificationSources.ReadAsync(ct).ConfigureAwait(false);
        var ratifications = currentRatification.Owner;
        var ratification = currentRatification.Active;
        if (catalog.LatestRevision is not { } latestRules || ratifications.LatestRatification is not { } latestRatification ||
            ratification is null || ratification.RuleVersion != rules.Version || rules.Ratification != ratification)
            return null;
        var rulesContent = await content.WriteJsonAsync(EngagementPersonalDecisionEffects.PlatformRealm,
            Uuid.CreateVersion4(), EngagementPersonalDecisionEffects.RatifiedRulesSchema,
            IndependenceRecordValidation.Freeze(rules), ct).ConfigureAwait(false);
        var ratificationContent = await content.WriteJsonAsync(EngagementPersonalDecisionEffects.PlatformRealm,
            Uuid.CreateVersion4(), EngagementPersonalDecisionEffects.RatificationSchema, ratification, ct)
            .ConfigureAwait(false);
        return
        [
            new SourceUseRequirement(catalog.Stream, NativeFactReference.Of(catalog.Stream, latestRules),
                (ulong)catalog.Sequence, SourceUsePurpose.EngagementPersonalDecision, rulesContent),
            new SourceUseRequirement(ratifications.Stream, NativeFactReference.Of(ratifications.Stream, latestRatification),
                (ulong)ratifications.Sequence, SourceUsePurpose.EngagementPersonalDecision, ratificationContent),
        ];
    }
}
