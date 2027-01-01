using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.Operations.Models;

/// <summary>Exact effective interval and receipt cutoff sealed with complete native source history.</summary>
public sealed record TypeIIPeriodCloseSourceEnvelope(DurableIntentHeader Header, DateOnly EffectiveFrom,
    DateOnly EffectiveThrough, DateTimeOffset RecordedThrough, string Family,
    IReadOnlyList<TypeIIPeriodCloseNativeSource> Records,
    IReadOnlyList<TypeIIPeriodCloseOccurrenceMatch> OccurrenceMatches);
