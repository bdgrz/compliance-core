using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Proofs.Models;
using Badger.Features.Snapshots.Models;
namespace Badger.Features.Snapshots.Readers;

/// <summary>Reads one complete publication proof; a physical pointer never replaces its logical source identity.</summary>
static class SnapshotSourcePublicationReader
{
    public static async Task<SnapshotSourcePublicationManifest> ReadAsync(IImmutableContentStore content,
        Uuid tenant, Uuid program, Uuid examination, ImmutableContentRef reference, CancellationToken ct)
    {
        if (!ValidReference(reference))
            throw new ImmutableContentIntegrityException("The source publication has another declared schema.");
        var manifest = await content.ReadJsonAsync<SnapshotSourcePublicationManifest>(tenant.ToString(), reference, ct)
            .ConfigureAwait(false);
        if (manifest.TenantId != tenant || manifest.ProgramId != program || manifest.ExaminationId != examination ||
            manifest.Sources is null || manifest.Sources.Select(source => (source.SourceType, source.RecordId,
                source.VersionId, source.Version, source.LogicalSha256)).Distinct().Count() != manifest.Sources.Count ||
            manifest.Sources.Any(source => source.Content is null || source.Content.Bytes <= 0 ||
                !Sha256(source.Content.Sha256) || string.IsNullOrWhiteSpace(source.Content.MediaType) ||
                string.IsNullOrWhiteSpace(source.Content.FileExtension)))
            throw new ImmutableContentIntegrityException("The complete publication differs from its exact source scope or byte proof.");
        return manifest;
    }

    public static bool ValidReference(ImmutableContentRef? reference) => reference is null ||
        reference.ContentId != Uuid.Empty && reference.Bytes > 0 && Sha256(reference.Sha256) &&
        reference.MediaType == ImmutableContentStoreExtensions.JsonMediaType &&
        reference.Schema == SnapshotSourcePublicationManifest.Schema;

    static bool Sha256(string value) => value is { Length: 64 } && value.All(character =>
        character is >= '0' and <= '9' or >= 'a' and <= 'f');
}
