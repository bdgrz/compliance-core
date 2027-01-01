using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Models;

/// <summary>
///     One occurrence a generation selected: the period's expected occurrence it satisfies, the canonical
///     occurrence identity, and the reference to its frozen <see cref="ControlOccurrenceCreationIntent" />.
/// </summary>
public sealed record ControlOccurrenceSelection(Uuid ExpectedOccurrenceId, Uuid OccurrenceId,
    ImmutableContentRef Intent);
