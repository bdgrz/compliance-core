using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.Evidence.Projections;

/// <summary>Internal exact registration binding; the opaque payload digest supplies no access or disclosure authority.</summary>
sealed record EvidenceArtifactMetadataSnapshot(EvidenceArtifactMetadataView Metadata,
    Uuid RegistrationEventId, string RegistrationPayloadSha256, DateTimeOffset? AvailabilityRecordedAt);
