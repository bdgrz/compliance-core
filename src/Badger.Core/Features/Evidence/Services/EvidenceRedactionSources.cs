using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Projections;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.Evidence.Services;

sealed class EvidenceRedactionSources(EvidenceArtifactReadAccess access, EvidenceArtifactMetadataRead read)
{
    public async ValueTask<Result<EvidenceRedactionSourcePair>> CaptureAsync(IRequestContext context, Uuid tenantId,
        Uuid originalId, Uuid derivedId, CancellationToken ct)
    {
        var allowed = await RequireAccessAsync(context, tenantId, originalId, derivedId, ct).ConfigureAwait(false);
        if (!allowed.IsSuccess)
            return Result<EvidenceRedactionSourcePair>.Failure(allowed.Error!);
        var original = await read.GetCapturedAsync(tenantId, originalId, ct).ConfigureAwait(false);
        if (!original.IsSuccess)
            return Result<EvidenceRedactionSourcePair>.Failure(original.Error);
        var derived = await read.GetCapturedAsync(tenantId, derivedId, ct).ConfigureAwait(false);
        return derived.IsSuccess ? Result<EvidenceRedactionSourcePair>.Success(new(original.Value, derived.Value)) :
            Result<EvidenceRedactionSourcePair>.Failure(derived.Error);
    }

    public async ValueTask<Result> RequireAccessAsync(IRequestContext context, Uuid tenantId,
        Uuid originalId, Uuid derivedId, CancellationToken ct)
    {
        foreach (var id in new[] { originalId, derivedId })
        {
            var allowed = await access.RequireAsync(context, tenantId, id, ct).ConfigureAwait(false);
            if (!allowed.IsSuccess)
                return allowed;
        }
        return Result.Success;
    }

    public async ValueTask<Result> CheckAsync(IRequestContext context, EvidenceRedactionSourcePair pair, CancellationToken ct)
    {
        foreach (var snapshot in new[] { pair.Original, pair.Derived })
        {
            var metadata = snapshot.Metadata;
            var allowed = await access.RequireAsync(context, metadata.TenantId, metadata.ArtifactId, ct).ConfigureAwait(false);
            if (!allowed.IsSuccess)
                return allowed;
            var current = await read.CheckAsync(metadata, ct).ConfigureAwait(false);
            if (!current.IsSuccess)
                return current;
        }
        return Result.Success;
    }

    internal static EvidenceRedactionSourceCapsule Identity(EvidenceArtifactMetadataSnapshot source)
    {
        var view = source.Metadata;
        var identity = new EvidenceRedactionSourceCapsule(view.TenantId, view.ArtifactId, source.RegistrationEventId,
            source.RegistrationPayloadSha256, view.ContentSha256, view.ContentLength, view.RegisteredAt, "");
        return identity with { IdentitySha256 = EvidenceRedaction.IdentityDigest(identity) };
    }
}
