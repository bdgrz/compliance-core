using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Queries;

[Discriminator("bdgrz.waiver.get", 1)]
public sealed record GetWaiver(Uuid TenantId, Uuid WaiverId) : IReadOnlyRequest, IRequest<WaiverView>, ITenantAccessRequest, ICallable;
