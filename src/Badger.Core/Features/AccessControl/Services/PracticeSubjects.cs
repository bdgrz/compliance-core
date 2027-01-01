using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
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
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessControl.Services;

/// <summary>Stream names of the permanent practice subjects.</summary>
public static class PracticeSubjects
{
    /// <summary>The wire name of a subject kind.</summary>
    public static string Wire(PracticeSubjectKind kind) => kind switch
    {
        PracticeSubjectKind.Staff => "staff",
        PracticeSubjectKind.CanonicalUser => "canonical_user",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>The stream resource of one subject: its kind and identity, so the two kinds never share a key.</summary>
    public static string Resource(PracticeSubjectKind kind, Uuid subjectId) =>
        $"{Wire(kind)}:{subjectId.ToString()}";

    /// <summary>The stream of one subject of one client.</summary>
    public static EventStreamAddress Stream(Uuid tenantId, PracticeSubjectKind kind, Uuid subjectId) =>
        new(tenantId.ToString(), PracticeIndependenceCommitment.Area, Resource(kind, subjectId));

    /// <summary>The canonical sort key of one stream: its realm, area and resource.</summary>
    public static string Key(EventStreamAddress stream) => $"{stream.Realm}/{stream.Area}/{stream.Resource}";

    /// <summary>Parses the kind and identity out of a subject stream resource, or null when it is not one.</summary>
    public static (PracticeSubjectKind Kind, Uuid SubjectId)? Parse(string resource)
    {
        var separator = resource.IndexOf(':', StringComparison.Ordinal);
        if (separator < 0 || !Uuid.TryParse(resource[(separator + 1)..], CultureInfo.InvariantCulture, out var id))
            return null;
        return resource[..separator] switch
        {
            "staff" => (PracticeSubjectKind.Staff, id),
            "canonical_user" => (PracticeSubjectKind.CanonicalUser, id),
            _ => null,
        };
    }
}
