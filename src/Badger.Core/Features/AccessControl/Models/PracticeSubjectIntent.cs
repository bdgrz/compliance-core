using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessControl.Models;

/// <summary>
///     One practice subject an acceptance or staff assignment frozen at admission: a staff member or a canonical user
///     that will be reserved temporarily and committed permanently for <paramref name="Practice" />. The stream is the
///     subject's own owner stream, whose key orders the acquisition.
/// </summary>
public sealed record PracticeSubjectIntent(PracticeSubjectKind Kind, Uuid SubjectId, string Practice,
    EventStreamAddress Stream)
{
    /// <summary>Schema of the content written to the immutable store.</summary>
    public const string Schema = "practice-subject-intent.v1";

    /// <summary>The canonical sort key of the subject's stream.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string Key => PracticeSubjects.Key(Stream);
}
