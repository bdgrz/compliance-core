using Cntryl.Portia;
using Badger.Features.Retention.Models;
namespace Badger.Features.Retention.Projections;

public sealed record ArtifactRetentionSourceSnapshot(ArtifactRetentionSource Source, ulong Position,
    DateOnly? PeriodStart = null, DateOnly? PeriodEnd = null);
