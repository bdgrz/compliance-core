using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Applications.Readers;

/// <summary>
///     Starts fixed-cut reads of declared applications. A response that can show import or bulk provisional effects
///     reads every application it composes at one captured global frontier, so a batch that publishes between two
///     targets is either visible to all of them or to none, and never leaks a later publication into a later page of
///     the same logical read.
/// </summary>
public sealed class ApplicationPublicationReader(IAuthoritativeSnapshotReader snapshots)
{
    /// <summary>Captures the global frontier every read of the returned cut shares.</summary>
    public async Task<ApplicationPublicationCut> BeginAsync(CancellationToken ct = default)
    {
        var capture = await snapshots.CaptureAsync(ct).ConfigureAwait(false);
        return new ApplicationPublicationCut(snapshots, capture.Cut);
    }

    /// <summary>
    ///     Continues a logical read at the watermark its first page captured. The anchor is captured again and must
    ///     not be older than that watermark; the selectors are then read at the original frontier, never at the
    ///     newer one, and a later publication stays invisible.
    /// </summary>
    public async Task<ApplicationPublicationCut> ResumeAsync(ulong watermark, CancellationToken ct = default)
    {
        var capture = await snapshots.CaptureAsync(ct).ConfigureAwait(false);
        if (capture.Cut.GlobalWatermarkExclusive < watermark)
            throw new SourceFactVerificationException("The anchor frontier is older than the continued cut.");
        return new ApplicationPublicationCut(snapshots, capture.Cut with { GlobalWatermarkExclusive = watermark });
    }

    /// <summary>Begins a read, or resumes the cut carried by a cursor.</summary>
    public Task<ApplicationPublicationCut> OpenAsync(ulong? watermark, CancellationToken ct = default) =>
        watermark is { } carried ? ResumeAsync(carried, ct) : BeginAsync(ct);
}
