using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

sealed record PermissionGrant(Uuid MemberId, string Permission);
