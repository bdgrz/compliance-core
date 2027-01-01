using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Models;
namespace Badger.Features.Work.Queries;

/// <summary>Reads the acting member's weekly email digest preference.</summary>
[Discriminator("bdgrz.work.digest_preference.get", 1)]
public sealed record GetWorkDigestPreference(Uuid TenantId)
    : IReadOnlyRequest, IRequest<WorkDigestPreferenceView>, ITenantAccessRequest, ICallable;
