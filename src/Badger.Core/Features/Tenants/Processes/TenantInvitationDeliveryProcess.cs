using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Applications.Reactors;
using Badger.Features.Processes.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Events;
using Badger.Features.Content.Persistence;
namespace Badger.Features.Tenants.Processes;

/// <summary>
///     The delivery process of one invitation, keyed by the invitation's root operation. Its root is the invitation
///     fact; the send stage performs the external effect for one immutable payload with a stable attempt identity,
///     and the record stage applies exactly one typed outcome command selected by the result the attempt stored. The
///     attempts live in the delivery record, never in the invitation's event stream.
/// </summary>
public static class TenantInvitationDeliveryProcess
{
    /// <summary>The catalog name of the process.</summary>
    public const string Name = "TenantInvitationDeliveryProcess";

    /// <summary>The registered definition; it equals the catalog entry exactly.</summary>
    public static ProcessDefinition Definition { get; } = new(Name, [nameof(TenantMemberInvited)], true,
        [
            new ProcessStageDefinition("send", [TenantInvitationDeliveryReceivers.SendTenantInvitation],
                "One immutable payload and one attempt identity; a resumed open attempt becomes unknown without resending."),
            new ProcessStageDefinition("record",
            [
                TenantInvitationDeliveryReceivers.RecordTenantInvitationDeliverySent,
                TenantInvitationDeliveryReceivers.RecordTenantInvitationDeliveryFailed,
                TenantInvitationDeliveryReceivers.RecordTenantInvitationDeliveryUnknown,
            ], "Exactly one typed outcome receiver is selected from the stored provider result."),
        ],
        [],
        CreateReceiverAsync);

    static async ValueTask<IRequest<ReceiverOutcome>?> CreateReceiverAsync(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        var content = services.GetRequiredService<IImmutableContentStore>();
        var realm = step.Record.Key.Realm;
        var payload = await content.ReadJsonAsync<TenantInvitationDeliveryPayload>(realm, step.Record.Intent, ct)
            .ConfigureAwait(false);
        var (proof, _, _) = await SourceFactProofs.BuildAsync<TenantMemberInvited>(
            services.GetRequiredService<ISourceFactResolver>(), content, realm, step.Record.Source, ct)
            .ConfigureAwait(false);
        if (step.Receiver == TenantInvitationDeliveryReceivers.SendTenantInvitation)
            return new SendTenantInvitation(step.CommandId, proof, payload.TenantId, payload.InvitationId,
                step.Record.Intent);

        var record = await services.GetRequiredService<ITenantInvitationDeliveryStore>()
            .ReadAsync(payload.TenantId, payload.InvitationId, ct).ConfigureAwait(false);
        var attempt = record?.Attempt(TenantInvitationDeliveryRecord.AttemptIdFor(payload.InvitationId));
        if (attempt is not { ResultAt: { } at } || attempt.Result == TenantInvitationDeliveryAttempt.InFlight)
            throw new SourceFactVerificationException("The delivery attempt has no stored result to record yet.");
        return (step.Receiver, attempt.Result) switch
        {
            (TenantInvitationDeliveryReceivers.RecordTenantInvitationDeliverySent,
                TenantInvitationDeliveryAttempt.Accepted) => new RecordTenantInvitationDeliverySent(step.CommandId,
                proof, payload.TenantId, payload.InvitationId, attempt.AttemptId, at),
            (TenantInvitationDeliveryReceivers.RecordTenantInvitationDeliveryFailed,
                TenantInvitationDeliveryAttempt.Rejected) => new RecordTenantInvitationDeliveryFailed(step.CommandId,
                proof, payload.TenantId, payload.InvitationId, attempt.AttemptId,
                attempt.FailureCode ?? "delivery_failed", at),
            (TenantInvitationDeliveryReceivers.RecordTenantInvitationDeliveryUnknown,
                TenantInvitationDeliveryAttempt.Unknown) => new RecordTenantInvitationDeliveryUnknown(step.CommandId,
                proof, payload.TenantId, payload.InvitationId, attempt.AttemptId,
                attempt.FailureCode ?? "provider_outcome_unknown", at),
            _ => null,
        };
    }
}
