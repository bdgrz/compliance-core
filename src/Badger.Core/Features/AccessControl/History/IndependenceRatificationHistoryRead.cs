using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.History;

/// <summary>Transient verified membership/absence evidence; never retained by the command owner.</summary>
public sealed record IndependenceRatificationHistoryRead(ImmutableContentRef Reference, IndependenceRatificationContent Content);
