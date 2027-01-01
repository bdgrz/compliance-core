using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Work.Models;

/// <summary>One exact finalized physical/native and selected-week cut, before any immutable candidate writes.</summary>
sealed record WorkDigestRetryPreparation(ulong Revision, ulong PhysicalPosition,
    WorkDigestDispatchStatusView Before, DateTimeOffset RetryDeadline, WorkDigestDispatchStatusView Result);
