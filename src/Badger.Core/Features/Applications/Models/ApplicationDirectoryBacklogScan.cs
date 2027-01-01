using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceUse.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
namespace Badger.Features.Applications.Models;

/// <summary>The first matching pending event, or whether the bounded scan stopped early.</summary>
public readonly record struct ApplicationDirectoryBacklogScan(DomainEvent? Match, bool Exceeded)
{
    /// <summary>The projection may already hold every matching event.</summary>
    public bool Clear => Match is null && !Exceeded;
}
