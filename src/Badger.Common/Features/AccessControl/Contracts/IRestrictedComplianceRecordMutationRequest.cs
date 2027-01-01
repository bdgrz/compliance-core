using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AccessControl.Contracts;

/// <summary>Marks change and incident mutations that must honor restricted-record editing rules.</summary>
public interface IRestrictedComplianceRecordMutationRequest :
    IRequestBase, IProgramScopedRequest, IClientManagementMutationRequest
{
    new Uuid TenantId { get; }
}
