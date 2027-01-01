using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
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
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Events;
using Badger.Features.Work.Authorizers;
using Badger.Features.Content.Persistence;
namespace Badger.Features.UserIdentities.Processes;

/// <summary>
///     The ordered identity recovery process. Its root is the claim of the recovery challenge on the email address.
///     Both identity slots are protected in canonical key order before the swap is accepted; an accepted swap
///     registers the replacement, revokes the old identity and completes forward, and the settle stage releases
///     the protections, completes the original email challenge and sends the independent notice. A definite
///     conflict before acceptance rejects the preparation through the abort receiver and settles the same
///     protections so nothing stays held.
/// </summary>
public static class IdentityRecoveryProcess
{
    /// <summary>The catalog name of the process.</summary>
    public const string Name = "IdentityRecoveryProcess";

    /// <summary>The registered definition; it equals the catalog entry exactly.</summary>
    public static ProcessDefinition Definition { get; } = new(Name,
        [nameof(IdentityRecoveryChallengeClaimed)],
        true,
        [
            new ProcessStageDefinition("prepare", [IdentityRecoveryReceivers.MaterializeIdentityRecoveryPreparation]),
            new ProcessStageDefinition("protect", [IdentityRecoveryReceivers.ProtectRecoveryIdentity],
                "Old and replacement slots in canonical key order."),
            new ProcessStageDefinition("accept", [IdentityRecoveryReceivers.AcceptProtectedIdentityRecovery],
                "Irreversible; no cancellation afterwards."),
            new ProcessStageDefinition("register", [IdentityRecoveryReceivers.RegisterRecoveredIdentity]),
            new ProcessStageDefinition("revoke", [IdentityRecoveryReceivers.RevokeRecoveredOldIdentity],
                "Only with authoritative replacement proof."),
            new ProcessStageDefinition("complete", [IdentityRecoveryReceivers.CompleteAcceptedIdentityRecovery]),
            new ProcessStageDefinition("settle",
            [
                IdentityRecoveryReceivers.SettleRecoveryIdentityProtection,
                IdentityRecoveryReceivers.CompleteEmailRecoveryChallenge,
                IdentityRecoveryReceivers.SendIdentityRecoveryNotice,
            ], "Independent; the notice cannot hold completion hostage."),
        ],
        [IdentityRecoveryReceivers.RejectIdentityRecoveryPreparation],
        CreateReceiverAsync);

    static async ValueTask<IRequest<ReceiverOutcome>?> CreateReceiverAsync(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        var content = services.GetRequiredService<IImmutableContentStore>();
        var intent = await content.ReadJsonAsync<IdentityRecoveryIntent>(step.Record.Key.Realm, step.Record.Intent, ct)
            .ConfigureAwait(false);
        return await IdentityRecoveryEffects.CreateAsync(step, intent, services.GetRequiredService<ISourceFactResolver>(),
            content, services.GetRequiredService<IAggregateReader>(), services.GetRequiredService<IDomainEventReader>(), ct).ConfigureAwait(false);
    }
}
