using Cntryl.Portia;
namespace Badger.Features.Programs.Contracts;

public interface IProgramManagementRequest : IRequestBase
{
    Uuid TenantId { get; }
}
