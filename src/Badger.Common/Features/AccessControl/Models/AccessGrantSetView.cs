using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record AccessGrantSetView(Uuid TenantId, long Revision, IReadOnlyList<AccessGrantView> Grants);
