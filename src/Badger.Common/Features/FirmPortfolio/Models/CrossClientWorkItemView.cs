using Cntryl.Portia;
using Badger.Features.Exports.Commands;
using Badger.Features.Work.Commands;
namespace Badger.Features.FirmPortfolio.Models;

/// <summary>The current actor's eligible work item, with its owning client scope explicit.</summary>
public sealed record CrossClientWorkItemView(Uuid TenantId, Uuid ClientTenantId,
    Uuid ProgramId, Uuid WorkItemId, string Title, string Status, DateTimeOffset? DueAt,
    string SourceKind);
