using Cntryl.Portia;
namespace Badger.Features.Workforce.Models;

/// <summary>A person exactly as accepted when a roster snapshot was frozen.</summary>
public sealed record FrozenPerson(Uuid PersonId, long Revision, string DisplayName,
    string? WorkEmail);
