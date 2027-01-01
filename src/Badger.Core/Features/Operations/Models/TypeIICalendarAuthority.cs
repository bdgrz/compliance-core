using Cntryl.Portia;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Models;

/// <summary>Only current live ranges, plus an immutable terminal-history head.</summary>
public sealed record TypeIICalendarAuthority(Uuid TenantId, Uuid ProgramId, long Revision, long ReservationGeneration,
    long TerminalCount, ImmutableContentRef? ReleasedHistory, IReadOnlyList<TypeIICalendarReservationContent> Live);
