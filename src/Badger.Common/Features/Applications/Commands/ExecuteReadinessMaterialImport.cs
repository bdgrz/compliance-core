using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
namespace Badger.Features.Applications.Commands;

/// <summary>Records the execute readiness material import intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.imports.execute-readiness-material-import", 1)]
public sealed record ExecuteReadinessMaterialImport(Uuid TenantId, Uuid ImportId, string ExecutionKey) : IRequest, IClientManagementMutationRequest;
