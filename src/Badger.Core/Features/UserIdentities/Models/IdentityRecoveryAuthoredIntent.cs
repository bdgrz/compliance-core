using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Policies.Handlers;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Features.UserIdentities.Models;

/// <summary>
///     The authored fields of a recovery completion that its intent digest covers. The token is a bearer secret and
///     never enters a digest; the replacement is bound by the provider and subject the caller proved.
/// </summary>
public sealed record IdentityRecoveryAuthoredIntent(string EmailAddress, Uuid ChallengeId, Uuid OldIdentityId,
    string ReplacementProvider, string ReplacementSubject);
