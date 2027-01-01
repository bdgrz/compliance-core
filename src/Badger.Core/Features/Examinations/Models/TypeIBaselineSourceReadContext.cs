using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Examinations.Models;

/// <summary>Request authority and earlier source references available to one family reader.</summary>
public sealed record TypeIBaselineSourceReadContext(Uuid RequesterUserId,
    IReadOnlyList<TypeIBaselineSourceReference> PreviouslyCapturedSources)
{
    /// <summary>Optional server-frozen receipt cutoff for a close; the engagement date remains the effective cutoff.</summary>
    public DateTimeOffset? RecordedThrough { get; init; }
    public RecordedSourceReceiptCut? ReceiptCut { get; init; }
    public RecordedSourceReceiptCut RequireReceipts(Uuid tenant)
    {
        if (RecordedThrough is not { } through || ReceiptCut is not { } cut)
            throw new ImmutableContentUnavailableException("The exact closing source broker receipt selection is not configured.");
        if (cut.TenantId != tenant || cut.RecordedThrough != through)
            throw new ImmutableContentIntegrityException("The closing source broker receipt selection has another exact tenant or cutoff.");
        return cut;
    }
    public ValueTask<bool> IncludesAsync(EventStreamAddress stream, DomainEvent fact, CancellationToken ct) => RecordedThrough is null
        ? ValueTask.FromResult(true) : RequireReceipts(ReceiptCut?.TenantId ?? Uuid.Empty).IncludesAsync(stream, fact, ct);
}
