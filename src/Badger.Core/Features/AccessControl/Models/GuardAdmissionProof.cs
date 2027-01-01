using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
namespace Badger.Features.AccessControl.Models;

/// <summary>A guard fact that re-read and verified against its proof, with the frozen intent it names.</summary>
public sealed record GuardAdmissionProof(ITenantManagerGuardFact Fact, AdministratorTransitionIntent Intent,
    Uuid FactEventId);
