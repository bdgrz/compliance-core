using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Events;
namespace Badger.Features.Risks.Services;

/// <summary>Verifies the original immutable method body against its native publication and owner.</summary>
public static class RiskMethodContent
{
    public const string Schema = "risk-method-version.v1";
    public const string ResultSchema = "risk-method-publication-result.v1";

    public static bool ValidNative(RiskMethodVersionPublished fact)
    {
        if (fact.TenantId == Uuid.Empty || fact.ProgramId == Uuid.Empty || fact.PublishedVersion < 1 ||
            fact.Content is not { Schema: Schema, MediaType: ImmutableContentStoreExtensions.JsonMediaType, Bytes: >= 0 } ||
            fact.Content.ContentId == Uuid.Empty || fact.Content.Sha256 is not { Length: 64 } || !fact.Content.Sha256.All(Uri.IsHexDigit) ||
            fact.FirstResponse is not { Schema: FirstResponses.Schema } ||
            fact.OperationResult is not { Schema: "mutation-result-content.v1" } ||
            fact.Operation?.Actor is not { Kind: "member" } actor || !Uuid.TryParse(actor.Id, out var member) || member == Uuid.Empty)
            return false;
        var owner = new RiskMethod(fact.TenantId, fact.ProgramId);
        var identity = (IIdentifiedRequest)new PublishRiskMethodVersion(fact.TenantId, fact.ProgramId,
            fact.PublishedVersion - 1, [], []);
        return fact.Operation.FirstOwner == owner.Stream && fact.Operation.LogicalId == identity.RequestId &&
            NativeOwnerHistory.IsOwnRoot(owner, fact.Operation, nameof(PublishRiskMethodVersion), (ulong)(fact.PublishedVersion - 1));
    }

    public static async Task<RiskMethodVersionView> ReadAsync(IImmutableContentStore content,
        RiskMethodVersionPublished fact, CancellationToken ct = default)
    {
        if (!ValidNative(fact))
            throw new ImmutableContentIntegrityException("The method source has another exact publication binding.");
        var publication = await NativeContent.ReadAsync<RiskMethodPublicationContent>(content, fact.TenantId, fact.Content, ct).ConfigureAwait(false);
        if (publication is not { Request: { } request, Version: { } version } ||
            request.TenantId != fact.TenantId || request.ProgramId != fact.ProgramId ||
            request.ExpectedVersion != fact.PublishedVersion - 1 ||
            AuthoredIntentDigest.Compute(request) != fact.Operation.AuthoredIntentSha256)
            throw new ImmutableContentIntegrityException("The publication differs from its exact original authored intent.");
        if (version.TenantId != fact.TenantId || version.ProgramId != fact.ProgramId || version.Version != fact.PublishedVersion ||
            version.MethodVersionId != Uuid.CreateVersion5(RiskMethod.IdFor(fact.TenantId, fact.ProgramId),
                version.Version.ToString(System.Globalization.CultureInfo.InvariantCulture)) ||
            version.PublishedBy != fact.Operation.Actor || version.PublishedAt != fact.Operation.AcceptedAt ||
            version.Kind != RiskMethod.QualitativeFiveByFive || version.ReassessmentInterval != RiskMethod.AnnualReassessment ||
            !ValidScale(version.LikelihoodScale) || !ValidScale(version.ImpactScale) || version.AppetiteThreshold is < 1 or > 25)
            throw new ImmutableContentIntegrityException("The immutable method differs from its native identity, original actor, time or rules.");
        var rules = new RiskMethodRules(fact.TenantId, fact.ProgramId);
        var failure = rules.Publish(fact.ProgramId, 0, request.LikelihoodScale, request.ImpactScale,
            request.AppetiteThreshold, fact.Operation.Actor, fact.Operation.AcceptedAt);
        if (failure is not null || rules.Current is not { } first)
            throw new ImmutableContentIntegrityException("The original method publication violates its business rules.");
        var expected = first with { Version = version.Version, MethodVersionId = version.MethodVersionId };
        if (AuthoredIntentDigest.Compute(expected) != AuthoredIntentDigest.Compute(version))
            throw new ImmutableContentIntegrityException("The published method does not reproduce its exact original business transition.");
        return version;
    }

    static bool ValidScale(IReadOnlyList<string>? values) => values is { Count: 5 } && values.All(value =>
        !string.IsNullOrWhiteSpace(value) && value == value.Trim() && value.Length <= 200);
}
