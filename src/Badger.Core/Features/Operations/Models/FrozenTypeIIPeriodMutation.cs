using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Models;

/// <summary>Transient prepared append; full views never enter the command owner's retained state.</summary>
public sealed record FrozenTypeIIPeriodMutation(TypeIIPeriodView? Before, TypeIIPeriodView After,
    object RuleMutation, ImmutableContentRef CurrentContent, ImmutableContentRef? Change);
