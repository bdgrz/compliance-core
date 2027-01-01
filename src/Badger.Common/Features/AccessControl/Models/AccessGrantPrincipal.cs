using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record AccessGrantPrincipal(AccessGrantPrincipalKind Kind, Uuid Id);
