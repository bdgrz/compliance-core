using Cntryl.Portia;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.History;

/// <summary>One settled reservation linked to the previous verified immutable terminal cut.</summary>
public sealed record TypeIICalendarHistoryNode(Uuid TenantId, Uuid ProgramId, long Revision, long TerminalCount,
    ImmutableContentRef? Previous, IReadOnlyList<TypeIICalendarReservationContent> Closed);
