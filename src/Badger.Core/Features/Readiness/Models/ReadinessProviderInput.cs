using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Models;
namespace Badger.Features.Readiness.Models;

/// <summary>Provider facts, reviews and source gaps available to one as-of readiness run.</summary>
public sealed record ReadinessProviderInput(ProviderView Provider,
    IReadOnlyList<AssuranceReportView> Reports, IReadOnlyList<ProviderReviewView> Reviews,
    IReadOnlyList<ProviderCoverageGapView>? CoverageGaps = null);
