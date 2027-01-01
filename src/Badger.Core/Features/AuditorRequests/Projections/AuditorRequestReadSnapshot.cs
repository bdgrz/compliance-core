using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Models;
namespace Badger.Features.AuditorRequests.Projections;

/// <summary>Complete verified read composition; historical collections never become aggregate command authority.</summary>
public sealed record AuditorRequestReadSnapshot(AuditorRequest Owner, AuditorRequestHistorySnapshot History,
    AuditorRequestView? View);
