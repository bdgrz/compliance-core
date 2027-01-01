using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.Providers.Tests;

/// <summary>Valid authored assurance inputs; tests vary one fact at a time.</summary>
static class AssuranceSamples
{
    public static readonly DateTimeOffset Now = new(2026, 10, 2, 12, 0, 0, TimeSpan.Zero);
    public static readonly ActorReference Author = ActorReference.ForMember(Uuid.CreateVersion4(), "Recorder");

    public static ProviderSourceCitation Citation(string classification = "internal", Uuid? artifactId = null) =>
        new("soc2_report", "Annual SOC 2 Type 2", "2026-06-30", "report.pdf page 4", classification, artifactId);

    public static AssuranceReportContent Report(string classification = "internal") => new("soc2_type2", "Example Assurance LLP",
        "Hosting platform and support services", new DateOnly(2026, 6, 30), new DateOnly(2025, 7, 1), "unqualified",
        "Independent service auditor's report, section I", ["Hosting", "Support"], [], ["Customer reviews access quarterly"], [],
        null, Citation(classification));

    public static ProviderReviewContent Review(Uuid? reportId = null, string conclusion = "acceptable") => new(
        new DateOnly(2026, 9, 1), new DateOnly(2027, 9, 1), "soc2_type2", conclusion, "Report reviewed against our controls.",
        reportId, conclusion == "acceptable_with_exceptions" ? ["One exception on patch timeliness"] : [],
        reportId is null ? Citation() : null);

    public static ProviderContent MaterialProvider(string name = "Example Provider") => new(name, "Supplier",
        "material", ["customer_data"], "Processes customer data");

    /// <summary>The complete view of one report revision, as the projector builds it from the fact and its content.</summary>
    public static AssuranceReportView ReportView(Uuid tenantId, Uuid providerId, Uuid reportId, long revision,
        AssuranceReportContent content, long providerRevision = 1)
    {
        content = AssuranceRules.Normalize(content);
        return new AssuranceReportView(tenantId, reportId, providerId, revision, content, providerRevision,
            content.Exceptions!.Count, content.ComplementaryControls!.Count, content.CoverageGaps!.Count, Author, Now);
    }

    /// <summary>The complete view of one recorded review, as the projector builds it from the fact and its content.</summary>
    public static ProviderReviewView ReviewView(Uuid tenantId, Uuid providerId, Uuid reviewId,
        ProviderReviewContent content, long providerRevision = 1, long? reportRevision = null) =>
        new(tenantId, reviewId, providerId, AssuranceRules.Normalize(content), providerRevision, reportRevision, Author, Now);
}
