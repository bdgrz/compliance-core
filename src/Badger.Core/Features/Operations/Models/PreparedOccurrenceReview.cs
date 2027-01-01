using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.Operations.Models;

/// <summary>The fresh exact occurrence and optional independent-review waiver checked only after native retry resolution.</summary>
sealed record PreparedOccurrenceReview(ControlOccurrenceView Current, SeparationOfDutiesWaiver? Waiver);
