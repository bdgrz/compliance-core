using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record AccessGrantScope(AccessGrantScopeKind Kind, Uuid Id, string? ResourceType = null);
