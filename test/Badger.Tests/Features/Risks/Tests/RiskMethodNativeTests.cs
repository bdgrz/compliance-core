using Badger.Execution.Persistence;
using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Handlers;
using Badger.Features.Risks.Queries;
using Badger.Features.Risks.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskMethodNativeTests
{
    [Fact]
    public async Task ShouldReadEveryImmutablePublicationGivenManyLaterNativeVersions()
    {
        // Arrange
        await using var fixture = await RiskMethodPublicationTests.Fixture.CreateAsync();
        RiskMethodVersionView? original = null;
        for (var version = 0; version < 128; version++)
        {
            var published = await fixture.Handler.HandleAsync(fixture.Context(fixture.Request(version, 12)), CancellationToken.None);
            Assert.True(published.IsSuccess, published.Error?.Message);
            original ??= published.Value!.Value;
            fixture.Clock.Now = fixture.Clock.Now.AddMinutes(1);
        }
        var reader = new RiskMethodReader(fixture.Reader, fixture.Events, fixture.Content);

        // Act
        var owner = await fixture.Reader.HydrateAsync(new RiskMethod(fixture.Tenant, fixture.Program), TestContext.Current.CancellationToken);
        var history = await reader.ReadAsync(fixture.Tenant, fixture.Program, TestContext.Current.CancellationToken);
        var replay = await fixture.Handler.HandleAsync(fixture.Context(fixture.Request(0, 12)), CancellationToken.None);

        // Assert
        Assert.Equal(128, owner.PublishedVersion);
        Assert.Equal(128, history.Versions.Count);
        Assert.Equal(original!.MethodVersionId, history.GetVersion(1)!.MethodVersionId);
        Assert.Equal(original.MethodVersionId, replay.Value!.Value.MethodVersionId);
        Assert.True(DomainEventPayload.Size(owner.Latest!) < 16 * 1024);
        Assert.Equal(history.Facts[^1].Content, owner.Latest!.Content);
        Assert.Equal(history.Versions[^1].MethodVersionId, (await reader.CurrentAsync(fixture.Tenant, fixture.Program, TestContext.Current.CancellationToken))!.MethodVersionId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldClassifyCurrentReadFailureGivenMissingOrCorruptImmutableMethod(bool unavailable)
    {
        // Arrange
        await using var fixture = await RiskMethodPublicationTests.Fixture.CreateAsync();
        Assert.True((await fixture.Handler.HandleAsync(fixture.Context(fixture.Request(0, 12)), CancellationToken.None)).IsSuccess);
        var reader = new RiskMethodReader(fixture.Reader, fixture.Events, new FailedContent(fixture.Content, unavailable));
        var handler = new GetRiskMethodHandler(reader);

        // Act
        var result = await handler.HandleAsync(new RequestContext<GetRiskMethod>(new GetRiskMethod(fixture.Tenant, fixture.Program),
            new System.Security.Claims.ClaimsPrincipal()), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(unavailable, result.Error!.IsTransient);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldRejectForgedImmutablePublicationGivenDifferentOriginalIntentOrScope(bool wrongIntent)
    {
        // Arrange
        await using var fixture = await RiskMethodPublicationTests.Fixture.CreateAsync();
        Assert.True((await fixture.Handler.HandleAsync(fixture.Context(fixture.Request(0, 12)), CancellationToken.None)).IsSuccess);
        var owner = await fixture.Reader.HydrateAsync(new RiskMethod(fixture.Tenant, fixture.Program), TestContext.Current.CancellationToken);
        var fact = owner.Latest!;
        var body = await NativeContent.ReadAsync<RiskMethodPublicationContent>(fixture.Content, fixture.Tenant, fact.Content, TestContext.Current.CancellationToken);
        var forged = wrongIntent ? body with { Request = body.Request with { AppetiteThreshold = 13 } }
            : body with { Version = body.Version with { ProgramId = Uuid.CreateVersion4() } };
        var reference = await NativeContent.WriteAsync(fixture.Content, fixture.Tenant, RiskMethodContent.Schema, forged, TestContext.Current.CancellationToken);

        // Act
        var failure = await Assert.ThrowsAsync<ImmutableContentIntegrityException>(() =>
            RiskMethodContent.ReadAsync(fixture.Content, fact with { Content = reference }, TestContext.Current.CancellationToken));

        // Assert
        Assert.NotEmpty(failure.Message);
        Assert.Equal(1, (await fixture.Reader.HydrateAsync(new RiskMethod(fixture.Tenant, fixture.Program), TestContext.Current.CancellationToken)).PublishedVersion);
    }

    [Fact]
    public async Task ShouldReadPublishedMethodGivenOriginalWhitespaceAndLaterClock()
    {
        // Arrange
        await using var fixture = await RiskMethodPublicationTests.Fixture.CreateAsync();
        var request = fixture.Request(0, 12) with { LikelihoodScale = [" Rare ", " Unlikely ", " Possible ", " Likely ", " Certain "] };
        var published = await fixture.Handler.HandleAsync(fixture.Context(request), CancellationToken.None);
        Assert.True(published.IsSuccess, published.Error?.Message);
        fixture.Clock.Now = fixture.Clock.Now.AddYears(1);

        // Act
        var read = await new RiskMethodReader(fixture.Reader, fixture.Events, fixture.Content).ReadAsync(fixture.Tenant, fixture.Program, TestContext.Current.CancellationToken);
        var replay = await fixture.Handler.HandleAsync(fixture.Context(request), CancellationToken.None);

        // Assert
        Assert.Equal("Rare", read.Current!.LikelihoodScale[0]);
        Assert.Equal(published.Value!.Value.PublishedAt, replay.Value!.Value.PublishedAt);
        Assert.Equal(AuthoredIntentDigest.Compute(request), read.Facts[0].Operation.AuthoredIntentSha256);
        Assert.Equal(read.Facts[0].Operation.Owner, read.Facts[0].Operation.FirstOwner);
    }

    sealed class FailedContent(IImmutableContentStore inner, bool unavailable) : IImmutableContentStore
    {
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid id, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) => inner.WriteVerifiedAsync(realm, id, schema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference, CancellationToken ct = default) =>
            throw (unavailable ? new ImmutableContentUnavailableException("The method is unavailable.")
                : new ImmutableContentIntegrityException("The method is corrupt."));
    }
}
