using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Applications.Models;

/// <summary>The projected, ordered scope history of one system instance.</summary>
public sealed record AccessReviewScopeRecord(Uuid TenantId, Uuid ApplicationId,
    Uuid SystemInstanceId, IReadOnlyList<AccessReviewScopeDecisionView> Decisions);
