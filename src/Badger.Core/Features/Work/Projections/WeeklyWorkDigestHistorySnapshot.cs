using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
namespace Badger.Features.Work.Projections;

/// <summary>The complete verified weekly read history, separate from its bounded command owner.</summary>
public sealed record WeeklyWorkDigestHistorySnapshot(IReadOnlyList<DomainEvent> Facts, WeeklyWorkDigestView View);
