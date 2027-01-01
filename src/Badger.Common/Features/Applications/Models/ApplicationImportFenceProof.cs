using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
namespace Badger.Features.Applications.Models;

/// <summary>The native fence fact of one target, as listed by a cancellation's fence manifest.</summary>
public sealed record ApplicationImportFenceProof(Uuid ApplicationId, Uuid EventId, ulong EventVersion);
