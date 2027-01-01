using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Queries;

/// <summary>Reads one team by id.</summary>
[Discriminator("bdgrz.rbac.team.get", 1)]
public sealed record GetTeam(Uuid TenantId, Uuid TeamId) : IReadOnlyRequest, IRequest<TeamView>, ITenantAccessRequest, ICallable;
