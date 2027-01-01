using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
namespace Badger.Features.Commitments.Readers;

/// <summary>Lets other contexts verify a commitment reference against the authoritative stream.</summary>
public interface ICommitmentReferenceReader
{
    ValueTask<bool> IsRecordedAsync(Uuid tenantId, Uuid draftId, CancellationToken ct = default);
}
