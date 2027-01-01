using Cntryl.Portia;
using Badger.Features.Exports.Commands;
namespace Badger.Features.AccessControl.Contracts;

/// <summary>Marks personal HTTP operations limited to a currently designated partner for one client.</summary>
public interface IPersonalEngagementPartnerRequest : IRequestBase
{
    Uuid TenantId { get; }
}
