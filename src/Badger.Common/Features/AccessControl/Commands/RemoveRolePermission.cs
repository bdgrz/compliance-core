using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
namespace Badger.Features.AccessControl.Commands;

/// <summary>Removes a permission from a role.</summary>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix",
    Justification = "RemoveRolePermission uses the canonical RBAC relationship term.")]
[Discriminator("bdgrz.rbac.role-permission.remove", 2)]
public sealed record RemoveRolePermission(Uuid TenantId, Uuid RoleId, string Permission,
    ulong ExpectedRevision)
    : IRequest, IClientRbacMutationRequest, ICallable, IIdentifiedRequest
{
    [JsonIgnore]
    public Uuid OperationId => Uuid.CreateVersion5(RoleId, string.Create(CultureInfo.InvariantCulture,
        $"role-permission:remove\n{TenantId}\n{Permission?.Trim().ToLowerInvariant()}\n{ExpectedRevision}"));

    Uuid IIdentifiedRequest.RequestId => OperationId;
}
