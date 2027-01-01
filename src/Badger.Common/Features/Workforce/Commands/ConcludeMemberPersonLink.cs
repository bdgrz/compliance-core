using Badger.Features.NativeOperations.Models;
using Badger.Features.Workforce.Contracts;
using Cntryl.Portia;

namespace Badger.Features.Workforce.Commands;

[Discriminator("bdgrz.workforce.person.member.conclude", 1)]
public sealed record ConcludeMemberPersonLink(Uuid CommandId, Uuid TenantId, NativeFactReference Source,
    ulong SourcePosition, bool Released) : IRequest, IWorkforceRequest;
