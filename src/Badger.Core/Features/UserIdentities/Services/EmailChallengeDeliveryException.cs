using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.UserIdentities.Services;

/// <summary>
///     A challenge message was not accepted by the relay. <see cref="Certainty" /> says whether that is known: only an
///     explicit relay rejection proves non-acceptance, so any other exception a delivery throws is treated as
///     <see cref="EmailChallengeFailureCertainty.Unknown" />. The message is generic: relay replies can echo recipients.
/// </summary>
public sealed class EmailChallengeDeliveryException(string certainty, string failureCode)
    : Exception("Email challenge delivery failed.")
{
    /// <summary>One of <see cref="EmailChallengeFailureCertainty" />.</summary>
    public string Certainty { get; } = EmailChallengeFailureCertainty.IsDefined(certainty)
        ? certainty
        : throw new ArgumentOutOfRangeException(nameof(certainty));

    /// <summary>The redacted failure category.</summary>
    public string FailureCode { get; } = failureCode;
}
