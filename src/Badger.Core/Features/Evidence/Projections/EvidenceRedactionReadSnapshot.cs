using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Aggregates;
namespace Badger.Features.Evidence.Projections;

sealed record EvidenceRedactionReadSnapshot(EvidenceRedaction Redaction, EvidenceRedactionSourcePair Sources,
    EvidenceRedactionHistorySnapshot History);
