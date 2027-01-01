using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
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
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Policies.Handlers;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Models;

/// <summary>
///     The authored fields of an email verification that its intent digest covers. The token is a bearer secret and
///     never enters a digest or a fact; it is checked against the challenge's token hash on every call instead.
/// </summary>
public sealed record CompleteEmailChallengeAuthoredIntent(Uuid ChallengeId, Uuid UserId, string EmailAddress);
