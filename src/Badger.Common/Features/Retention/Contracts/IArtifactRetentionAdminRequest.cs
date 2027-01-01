using Cntryl.Portia;
namespace Badger.Features.Retention.Contracts;

public interface IArtifactRetentionAdminRequest : IRequestBase
{
    Uuid TenantId { get; }
}
