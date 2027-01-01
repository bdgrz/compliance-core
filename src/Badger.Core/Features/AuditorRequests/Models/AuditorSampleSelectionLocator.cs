using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.AuditorRequests.Models;

/// <summary>Read-only discovery of one admitted local selection; never mutation or disclosure authority.</summary>
public sealed record AuditorSampleSelectionLocator(Uuid TenantId, Uuid ProgramId, Uuid AuditorRequestId,
    Uuid SampleSelectionId, DateTimeOffset AdmittedAt);
