using Badger.Features.AccessControl.Processes;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Work.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Controls.Models;

/// <summary>All verified immutable references published before a Control owner's native accepting append.</summary>
public sealed record FrozenControlMutation(ControlAuthorityHeader Header, ImmutableContentRef Change,
    ImmutableContentRef Authority);
