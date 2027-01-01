using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Models;

/// <summary>One exact immutable before/after cut and its transient terminal membership evidence.</summary>
public sealed record TypeIICalendarPrepared(TypeIICalendarAuthority Before, TypeIICalendarAuthority After,
    ImmutableContentRef Authority, IReadOnlyList<TypeIICalendarHistoryRead> History,
    TypeIICalendarHistoryNode? NewHistory, object Change);
