using Cntryl.Portia;
namespace Badger.Features.AuditorRequests.Models;

/// <summary>Who discarded an undelivered response, when and why.</summary>
public sealed record AuditorResponseDiscardView(string Reason, Uuid ActorMemberId, string ActorDisplay,
    DateTimeOffset DiscardedAt);
