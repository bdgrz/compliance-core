using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Controls.Models;

/// <summary>A workforce-person owner and the actor snapshot that recorded the designation.</summary>
public sealed record ControlPersonOwnerDesignationView(Uuid PersonId, Uuid DesignationId,
    string Rationale, ActorReference Actor, DateTimeOffset DesignatedAt);
