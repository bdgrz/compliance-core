using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Readiness.Rules;
namespace Badger.Features.Readiness.Models;

/// <summary>The selected as-of revision of a technology record referenced by the program boundary.</summary>
public sealed record ReadinessTechnologyInventoryInput(string SubjectType, Uuid RecordId,
    long? Revision, string? Lifecycle, DateTimeOffset? LastChangedAt,
    DateOnly? EffectiveFrom = null);
