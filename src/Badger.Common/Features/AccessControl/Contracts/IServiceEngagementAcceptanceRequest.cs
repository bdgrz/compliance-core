using Cntryl.Portia;
using Badger.Features.Exports.Commands;
namespace Badger.Features.AccessControl.Contracts;

/// <summary>Acceptance is a firm professional operation, separate from client administration.</summary>
public interface IServiceEngagementAcceptanceRequest : IRequestBase
{
    Uuid TenantId { get; }
}
