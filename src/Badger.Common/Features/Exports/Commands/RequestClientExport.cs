using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
namespace Badger.Features.Exports.Commands;

/// <summary>Records the request client export intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.exports.request-client-export", 1)]
public sealed record RequestClientExport(Uuid TenantId, Uuid ExportId, string Scope, string Format, string ExportKey) : IRequest, IClientManagementMutationRequest, ICallable;
