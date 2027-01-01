using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessReviews.Models;

/// <summary>
///     One item of one bulk decision batch admitted before a completion sealed the campaign. The completion intent
///     freezes the complete set; the completion holds an item only after every batch that selects it settled.
/// </summary>
public sealed record AccessReviewAdmittedBatchSelection(Uuid DecisionBatchId, Uuid ItemId, NativeFactReference Admission);
