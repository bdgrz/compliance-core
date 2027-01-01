using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Contracts;

/// <summary>Durable CAS store of the technical delivery state of email challenges, keyed by challenge.</summary>
public interface IEmailChallengeDeliveryLedger
{
    /// <summary>Reads the delivery record, or null when no attempt was ever opened.</summary>
    Task<EmailChallengeDeliveryRecord?> ReadAsync(Uuid challengeId, CancellationToken ct = default);

    /// <summary>
    ///     Opens the next attempt durably, before the relay is called. A delivered, failed or already open record is
    ///     returned unchanged, so a resumed step names the attempt it already opened.
    /// </summary>
    Task<EmailChallengeDeliveryRecord> OpenAttemptAsync(Uuid challengeId, string purpose, DateTimeOffset now,
        CancellationToken ct = default);

    /// <summary>Applies the outcome of one attempt by CAS and returns the decision and the stored record.</summary>
    Task<EmailChallengeOutcomeDecision> RecordOutcomeAsync(Uuid challengeId, Uuid attemptId, string outcome,
        string? failureCode, Uuid commandId, DateTimeOffset at, CancellationToken ct = default);
}
