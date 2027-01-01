using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Reactors;
namespace Badger.Features.UserIdentities.Models;

/// <summary>
///     The catalog reactor names of the identity recovery process and the receiver each one maps to. Only
///     <see cref="IdentityRecoveryAcceptanceReactor" /> subscribes to a stream: it starts the process record from the
///     claimed challenge. Every other name is a stage receiver the process record dispatches after the stage before
///     it, so no further subscription exists; each name resolves to its receiver through <see cref="ReceiverOf" />.
/// </summary>
public static class IdentityRecoveryReactors
{
    public const string Acceptance = nameof(IdentityRecoveryAcceptanceReactor);
    public const string Continuation = "IdentityRecoveryContinuationReactor";
    public const string ProtectedAcceptance = "ProtectedIdentityRecoveryAcceptanceReactor";
    public const string Replacement = "IdentityRecoveryReplacementReactor";
    public const string OldRevocation = "IdentityRecoveryOldRevocationReactor";
    public const string Completion = "IdentityRecoveryCompletionReactor";
    public const string ProtectionRelease = "IdentityRecoveryProtectionReleaseReactor";
    public const string EmailCompletion = "IdentityRecoveryEmailCompletionReactor";
    public const string CompletionNotice = "IdentityRecoveryCompletionNoticeReactor";

    /// <summary>The catalog receiver a reactor name maps to.</summary>
    public static string ReceiverOf(string reactor) => reactor switch
    {
        Acceptance => IdentityRecoveryReceivers.MaterializeIdentityRecoveryPreparation,
        Continuation => IdentityRecoveryReceivers.ProtectRecoveryIdentity,
        ProtectedAcceptance => IdentityRecoveryReceivers.AcceptProtectedIdentityRecovery,
        Replacement => IdentityRecoveryReceivers.RegisterRecoveredIdentity,
        OldRevocation => IdentityRecoveryReceivers.RevokeRecoveredOldIdentity,
        Completion => IdentityRecoveryReceivers.CompleteAcceptedIdentityRecovery,
        ProtectionRelease => IdentityRecoveryReceivers.SettleRecoveryIdentityProtection,
        EmailCompletion => IdentityRecoveryReceivers.CompleteEmailRecoveryChallenge,
        CompletionNotice => IdentityRecoveryReceivers.SendIdentityRecoveryNotice,
        _ => throw new ArgumentOutOfRangeException(nameof(reactor)),
    };
}
