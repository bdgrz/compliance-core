using Badger.Features.AccessControl.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.History;

/// <summary>Verified bytes supplied as transient membership/absence evidence to one calendar preparation.</summary>
public sealed record TypeIICalendarHistoryRead(ImmutableContentRef Reference, TypeIICalendarHistoryNode Node);
