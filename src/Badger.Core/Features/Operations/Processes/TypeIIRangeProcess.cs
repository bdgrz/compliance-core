using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Events;
using Badger.Features.Operations.Reactors;
using Badger.Features.Processes.Models;
namespace Badger.Features.Operations.Processes;

/// <summary>
///     The ordered Type II range process: acquire the exact old and new range on the program calendar, apply the
///     persisted opening or amendment to the period with that permit, then settle the calendar. The root is the
///     opening or amendment acceptance, so the complete intent exists on the period before the calendar is touched.
///     A cancellation or rejection recorded on the period fences a delayed apply; the matching release is dispatched
///     by <see cref="TypeIIRangeReleaseReactor" /> from that fence, never from missing state. The abort receivers are
///     dispatched by the receivers that prove them (the rejection) or by the caller (the cancellation), so the
///     factory builds no command for them.
/// </summary>
static class TypeIIRangeProcess
{
    public const string Acquire = "acquire";
    public const string Apply = "apply";
    public const string Settle = "settle";

    public static ProcessDefinition Definition() => new(TypeIIRangeEffects.ProcessName,
        [nameof(TypeIIPeriodOpeningAccepted), nameof(TypeIIPeriodAmendmentAccepted)], true,
        [
            new ProcessStageDefinition(Acquire, [nameof(AcquireTypeIIPeriodRange)],
                "Old and new range held until applied."),
            new ProcessStageDefinition(Apply, [nameof(ApplyTypeIIPeriodRange)]),
            new ProcessStageDefinition(Settle, [nameof(SettleTypeIIPeriodRange)]),
        ], [nameof(RejectTypeIIPeriodOpening), nameof(RejectTypeIIPeriodAmendment),
            nameof(CancelTypeIIPeriodAmendment)], Receiver);

    static async ValueTask<IRequest<ReceiverOutcome>?> Receiver(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        var record = step.Record;
        var realm = record.Key.Realm;
        var intent = await TypeIIRangeContent.ReadIntentAsync(services.GetRequiredService<IImmutableContentStore>(),
            realm, record.Intent, ct).ConfigureAwait(false);
        var tenant = Uuid.Parse(realm, System.Globalization.CultureInfo.InvariantCulture);
        var root = record.Key.RootOperationId;
        var calendar = new TypeIIObservationCalendar(tenant, intent.ProgramId).Stream;
        var period = new TypeIIPeriod(tenant, intent.ProgramId, intent.PeriodId).Stream;
        return step.Receiver switch
        {
            nameof(AcquireTypeIIPeriodRange) => new AcquireTypeIIPeriodRange(step.CommandId, record.Source, calendar,
                root, TypeIIRangeEffects.Generation, null, record.Intent, intent.PeriodId, intent.OldRange,
                intent.NewRange),
            nameof(ApplyTypeIIPeriodRange) => new ApplyTypeIIPeriodRange(step.CommandId,
                Produced(record, nameof(AcquireTypeIIPeriodRange)), period, root, TypeIIRangeEffects.Generation,
                null, record.Intent, intent.PeriodId),
            nameof(SettleTypeIIPeriodRange) => SettleOf(step, calendar, root, intent),
            nameof(RejectTypeIIPeriodOpening) or nameof(RejectTypeIIPeriodAmendment) or
                nameof(CancelTypeIIPeriodAmendment) => null,
            _ => throw new InvalidOperationException($"{step.Receiver} is not a Type II range receiver."),
        };
    }

    static SettleTypeIIPeriodRange? SettleOf(ProcessStep step, EventStreamAddress calendar, Uuid root,
        TypeIIRangeIntent intent)
    {
        // The period fact that ended the operation proves the settlement: the applied fact on the happy path, the
        // rejection when the acquisition was refused. With neither, nothing may be settled.
        var record = step.Record;
        var source = record.Facts.GetValueOrDefault(nameof(ApplyTypeIIPeriodRange))
            ?? record.Facts.GetValueOrDefault(nameof(RejectTypeIIPeriodOpening))
            ?? record.Facts.GetValueOrDefault(nameof(RejectTypeIIPeriodAmendment));
        return source is null
            ? null
            : new SettleTypeIIPeriodRange(step.CommandId, source, calendar, root, TypeIIRangeEffects.Generation, null,
                record.Intent, intent.PeriodId);
    }

    static NativeFactReference Produced(ProcessRecord record, string receiver) =>
        record.Facts.GetValueOrDefault(receiver)
        ?? throw new SourceFactVerificationException($"The {receiver} fact is not recorded on the process yet.");
}
