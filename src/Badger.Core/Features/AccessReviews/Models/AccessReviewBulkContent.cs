using Cntryl.Portia;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.AccessReviews.Models;

/// <summary>The authoritative permanent proof mismatch that cancels a bulk decision batch.</summary>
public sealed record AccessReviewBulkFailure(string Reason, Uuid? ItemId, NativeFactReference? Evidence);
