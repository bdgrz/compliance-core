using Cntryl.Portia;
namespace Badger.Features.Controls.Models;

public sealed record ControlRegistration(Uuid ControlId, string Identifier, long Revision);
