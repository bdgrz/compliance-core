using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.Work.Models;

/// <summary>One finalized current/selected native and physical append cut, never a lifetime replay collection.</summary>
sealed record WeeklyDigestPreparation(ulong NativeRevision, ulong PhysicalPosition,
    WeeklyDigestMutationContent Change);
