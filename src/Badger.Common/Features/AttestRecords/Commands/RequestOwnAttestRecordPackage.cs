using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AttestRecords.Models;
namespace Badger.Features.AttestRecords.Commands;

/// <summary>Records the request own attest record package intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.attest-records.request-own-attest-record-package", 1)]
public sealed record RequestOwnAttestRecordPackage(Uuid TenantId, Uuid EngagementId, Uuid PackageId, string PackageKey) : IRequest, IClientManagementMutationRequest, ICallable;
