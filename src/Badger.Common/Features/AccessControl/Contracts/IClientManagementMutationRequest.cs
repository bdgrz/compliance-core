using Cntryl.Portia;
using Badger.Features.Exports.Commands;
namespace Badger.Features.AccessControl.Contracts;

/// <summary>Explicitly identifies authoring or approval of a client's management record.</summary>
public interface IClientManagementMutationRequest : IRequestBase
{
    Uuid TenantId { get; }
}
