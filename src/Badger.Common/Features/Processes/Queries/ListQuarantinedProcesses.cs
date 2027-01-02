using Badger.Features.Processes.Models;
using Badger.Features.Tenants.Contracts;
using Cntryl.Portia;

namespace Badger.Features.Processes.Queries;

/// <summary>
///     Lists quarantined processes one kind at a time. Without a kind, the cursor walks every registered kind, so a
///     page can be empty and still carry a cursor.
/// </summary>
[Discriminator("bdgrz.process.quarantine.list", 1)]
public sealed record ListQuarantinedProcesses(string? ProcessKind = null, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<QuarantinedProcessView>>, ICallable, IPlatformOperatorRequest;
