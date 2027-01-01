using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Cntryl.Fitz.Extensions;
using Cntryl.Portia;

namespace Badger.Features.Tenants.Queries;

/// <summary>Lists active platform operators. The directory may lag the source streams.</summary>
[Discriminator("bdgrz.platform.operator.list", 1)]
public sealed record ListPlatformOperators(int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<PlatformOperatorDirectoryEntry>>, ICallable, IPlatformOperatorRequest;
