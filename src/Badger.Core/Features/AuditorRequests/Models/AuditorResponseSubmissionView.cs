using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.AuditorRequests.Models;

/// <summary>The attributable submission of one exact draft version of a response.</summary>
public sealed record AuditorResponseSubmissionView(int Version, string SubmissionNote, Uuid ActorMemberId,
    string ActorDisplay, DateTimeOffset SubmittedAt);
