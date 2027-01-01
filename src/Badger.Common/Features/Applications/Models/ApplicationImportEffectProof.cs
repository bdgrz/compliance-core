using Cntryl.Portia;
namespace Badger.Features.Applications.Models;

public sealed record ApplicationImportEffectProof(Uuid RowId, Uuid ApplicationId,
    Uuid EventId, ulong EventVersion);
