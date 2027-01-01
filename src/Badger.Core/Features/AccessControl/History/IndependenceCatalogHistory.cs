using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.History;

public static class IndependenceCatalogHistory
{
    public static bool ProvesAbsent(ImmutableContentRef? head, long sequence,
        IReadOnlyList<IndependenceRatificationHistoryRead> history, Uuid ratificationId)
    {
        var reference = head;
        var expected = sequence;
        long? version = null;
        foreach (var entry in history)
        {
            var value = entry.Content;
            if (reference is null || reference != entry.Reference || !IndependenceCatalogContent.ValidRatification(value) || value.Sequence != expected ||
                version is { } later && value.Ratification.RuleVersion >= later || !IndependenceCatalogContent.Matches(reference, value, IndependenceCatalogContent.RatificationSchema))
                throw new ImmutableContentIntegrityException("The ratification history proof differs from its exact monotonic native cut.");
            if (value.Ratification.RatificationId == ratificationId)
                return false;
            reference = value.Previous;
            expected--;
            version = value.Ratification.RuleVersion;
        }
        if (reference is not null || expected != 0)
            throw new ImmutableContentIntegrityException("The historical ratification identity absence has not been proven.");
        return true;
    }
}
