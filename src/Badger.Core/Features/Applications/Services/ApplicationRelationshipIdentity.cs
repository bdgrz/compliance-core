using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Applications.Services;

static class ApplicationRelationshipIdentity
{
    public const string DependsOn = "depends_on";
    public const string Replaces = "replaces";

    public static bool IsImpactDigest(string? digest) => digest is { Length: 64 } &&
        digest.All(static character => character is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F');

    public static bool IsSupported(string relationshipType) =>
        relationshipType is DependsOn or Replaces;

    public static Uuid Id(Uuid sourceApplicationId, string relationshipType,
        Uuid targetApplicationId) => Uuid.CreateVersion5(sourceApplicationId,
        $"application-relationship:{relationshipType}:{targetApplicationId}");
}
