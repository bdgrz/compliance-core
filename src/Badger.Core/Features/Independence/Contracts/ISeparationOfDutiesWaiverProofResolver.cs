using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Independence.Contracts;

/// <summary>Produces and verifies immutable proofs of exact-scope separation-of-duties waivers.</summary>
public interface ISeparationOfDutiesWaiverProofResolver
{
    /// <summary>
    /// Builds the proof for exactly this scope at <paramref name="at"/>. A waiver that does not authorize it is
    /// <see cref="RequestErrorKind.Forbidden"/>; a malformed scope is <see cref="RequestErrorKind.Validation"/>.
    /// </summary>
    ValueTask<Result<SeparationOfDutiesWaiverProof>> ResolveAsync(SeparationOfDutiesWaiverProofScope scope,
        DateTimeOffset at, CancellationToken ct = default);

    /// <summary>
    /// Re-reads the waiver and its approval fact and succeeds only when every proof field reproduces the stored
    /// waiver and <paramref name="at"/> lies inside the half-open validity interval.
    /// </summary>
    ValueTask<Result> VerifyAsync(SeparationOfDutiesWaiverProof proof, DateTimeOffset at,
        CancellationToken ct = default);
}
