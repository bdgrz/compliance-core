using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.Applications.Models;

/// <summary>The normalized resulting content shared by revision validation and advisory comparison.</summary>
sealed record ApplicationRevisionContent(string Name, string Purpose, string? OwnerReference,
    string? Classification, Uuid? SystemOwnerPersonId, Uuid? AccessOwnerPersonId,
    bool IsRestricted, string? ApplicationKind, string? Criticality)
{
    internal static T ResolveField<T>(T value, T current, ApplicationRevisionField intent, bool governed) =>
        governed && !intent.IsSupplied && value is null ? current : value;

    public CommandFailure? Validate(bool governed)
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 200 ||
            string.IsNullOrWhiteSpace(Purpose) || Purpose.Length > 2000 ||
            OwnerReference is { Length: > 2000 } || Classification is { Length: > 200 })
            return CommandFailure.InvalidContent(
                "An application requires a name of at most 200 characters and purpose of at most 2000; owner reference and classification cannot exceed 2000 and 200 characters.");
        if (ApplicationKind is { Length: 0 or > 200 } || Criticality is { Length: 0 or > 200 } ||
            Classification is { Length: 0 } || SystemOwnerPersonId == Uuid.Empty ||
            AccessOwnerPersonId == Uuid.Empty)
            return CommandFailure.InvalidContent(
                "Classification, owners, application kind and criticality cannot be blank; kind and criticality cannot exceed 200 characters.");
        if (governed && (Classification is null || SystemOwnerPersonId is null ||
            AccessOwnerPersonId is null || ApplicationKind is null || Criticality is null))
            return CommandFailure.InvalidContent(
                "An application requires classification, system and access owners, application kind and criticality.");
        return null;
    }
}
