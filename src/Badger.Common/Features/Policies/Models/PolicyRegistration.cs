using Cntryl.Portia;
namespace Badger.Features.Policies.Models;

public sealed record PolicyRegistration(Uuid PolicyId, string Identifier, long Revision);
