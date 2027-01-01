using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.Processes.Models;
namespace Badger.Features.AccessControl.Processes;

/// <summary>
///     The ordered professional-duty change process: acquire the exact active staff use (recording only), claim the
///     signed assertion identity permanently, apply the change, then settle the staff use. The abort receiver rejects
///     a change that can never apply. For a revocation the factory returns null for the acquire and settle steps, so
///     the driver skips them: revocation does not require active staff and holds no use.
/// </summary>
static class ProfessionalDutyChangeProcess
{
    public const string Acquire = "acquire";
    public const string Claim = "claim";
    public const string Apply = "apply";
    public const string Settle = "settle";

    public static ProcessDefinition Definition() => new(ProfessionalDutyEffects.ProcessName,
        [nameof(ProfessionalDutyChangeAccepted)], true,
        [
            new ProcessStageDefinition(Acquire, [nameof(AuthorizeFirmStaffProfessionalDutyUse)],
                "Recording only; revocation skips this stage."),
            new ProcessStageDefinition(Claim, [nameof(ClaimProfessionalAssertionIdentity)],
                "Permanent; never released."),
            new ProcessStageDefinition(Apply, [nameof(ApplyProfessionalDutyChange)]),
            new ProcessStageDefinition(Settle, [nameof(SettleFirmStaffProfessionalDutyUse)]),
        ], [nameof(RejectProfessionalDutyChange)], Receiver);

    /// <summary>The single frozen target carries the change kind, so a revocation skips the staff stages.</summary>
    static ValueTask<IRequest<ReceiverOutcome>?> Receiver(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        var record = step.Record;
        var target = ProfessionalDutyTarget.Parse(record.Targets.Single());
        var designation = record.Source.Stream;
        var root = record.Key.RootOperationId;
        var staff = target.IsRecording ? new FirmStaffRecord(target.StaffMemberId).Stream : null;
        return ValueTask.FromResult<IRequest<ReceiverOutcome>?>(step.Receiver switch
        {
            nameof(AuthorizeFirmStaffProfessionalDutyUse) => staff is null
                ? null
                : new AuthorizeFirmStaffProfessionalDutyUse(step.CommandId, record.Source, staff, root,
                    ProfessionalDutyEffects.Generation, null, record.Intent, target.StaffMemberId,
                    target.ContentEventId, target.ContentRevision, target.DesignationId),
            nameof(ClaimProfessionalAssertionIdentity) => new ClaimProfessionalAssertionIdentity(step.CommandId,
                record.Source, new ProfessionalAssertionIdentityClaim(target.AssertionId).Stream, root,
                ProfessionalDutyEffects.Generation, null, record.Intent, target.AssertionId, target.DesignationId,
                target.AssertionSha256, null),
            nameof(ApplyProfessionalDutyChange) => new ApplyProfessionalDutyChange(step.CommandId, record.Source,
                designation, root, ProfessionalDutyEffects.Generation, null, record.Intent, target.DesignationId,
                target.AssertionId, null),
            nameof(SettleFirmStaffProfessionalDutyUse) => staff is null
                ? null
                : new SettleFirmStaffProfessionalDutyUse(step.CommandId, record.Source, staff, root,
                    ProfessionalDutyEffects.Generation, null, record.Intent, target.StaffMemberId,
                    target.DesignationId,
                    record.State == ProcessState.Aborting
                        ? Badger.Features.SourceUse.Models.SourceUseSettlementDisposition.Canceled
                        : Badger.Features.SourceUse.Models.SourceUseSettlementDisposition.IrreversibleDecision),
            nameof(RejectProfessionalDutyChange) => new RejectProfessionalDutyChange(step.CommandId, root,
                designation, ProfessionalDutyEffects.Generation, 0, record.Intent),
            _ => throw new InvalidOperationException($"{step.Receiver} is not a professional-duty receiver."),
        });
    }
}
