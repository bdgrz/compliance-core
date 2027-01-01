using Badger.Features.Evidence.Projections;
namespace Badger.Features.Evidence.Models;

sealed record EvidenceRedactionSourcePair(EvidenceArtifactMetadataSnapshot Original, EvidenceArtifactMetadataSnapshot Derived);
