using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.ControlMappings.Models;

/// <summary>The exact current proposal identity and proposing member.</summary>
public sealed record MappingLineSlot(Uuid ProposalId, int VersionNumber, Uuid ProposerMemberId);
