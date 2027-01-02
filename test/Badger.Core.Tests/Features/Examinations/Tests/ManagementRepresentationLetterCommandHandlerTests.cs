using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using LetterAggregate = Badger.Features.Examinations.Aggregates.ManagementRepresentationLetter;
using Badger.Features.AccessControl.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.Independence.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Commands;
using Badger.Features.Examinations.Handlers;
using Badger.Features.Examinations.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Authorizers;
using Badger.Tests;
namespace Badger.Tests.Features.Examinations.Tests;

public sealed class ManagementRepresentationLetterCommandHandlerTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 17, 21, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldRetainExactAvailableSignedArtifactGivenNamedSigner()
    {
        // Arrange
        await using var fixture = new Fixture();
        var letterId = await fixture.SeedLetterAsync();
        var signedArtifactId = await fixture.SeedArtifactAsync(EvidenceInspectionOutcome.Clean);

        // Act
        var result = await fixture.Handler().HandleAsync(Fixture.Context(fixture.SignerUserId,
            new SignManagementRepresentationLetter(fixture.TenantId, fixture.ProgramId,
                letterId, fixture.SignerMemberId, signedArtifactId, Now.AddMinutes(2))),
            CancellationToken.None);
        var saved = await fixture.Reader.HydrateAsync(new LetterAggregate(fixture.TenantId,
            fixture.ProgramId, letterId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var signature = Assert.Single(saved.Current!.Signatures);
        Assert.Equal(fixture.SignerMemberId, signature.SignerMemberId);
        Assert.Equal(signedArtifactId, signature.SignedArtifactId);
        Assert.Equal(new string('b', 64), signature.SignedArtifactSha256);
    }

    [Fact]
    public async Task ShouldRejectUnavailableSignedArtifactGivenNamedSigner()
    {
        // Arrange
        await using var fixture = new Fixture();
        var letterId = await fixture.SeedLetterAsync();
        var signedArtifactId = await fixture.SeedArtifactAsync(EvidenceInspectionOutcome.Malware);

        // Act
        var result = await fixture.Handler().HandleAsync(Fixture.Context(fixture.SignerUserId,
            new SignManagementRepresentationLetter(fixture.TenantId, fixture.ProgramId,
                letterId, fixture.SignerMemberId, signedArtifactId, Now.AddMinutes(2))),
            CancellationToken.None);
        var saved = await fixture.Reader.HydrateAsync(new LetterAggregate(fixture.TenantId,
            fixture.ProgramId, letterId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Empty(saved.Current!.Signatures);
        Assert.Equal(1, saved.Revision);
    }

    [Fact]
    public async Task ShouldAnswerRetryFromRetainedSignatureGivenArtifactNoLongerAvailable()
    {
        // Arrange
        await using var fixture = new Fixture();
        var request = new SignManagementRepresentationLetter(fixture.TenantId, fixture.ProgramId,
            await fixture.SeedLetterAsync(), fixture.SignerMemberId,
            await fixture.SeedArtifactAsync(EvidenceInspectionOutcome.Clean), Now.AddMinutes(2));
        Assert.True((await fixture.Handler().HandleAsync(Fixture.Context(fixture.SignerUserId, request),
            CancellationToken.None)).IsSuccess);
        var later = new SignManagementRepresentationLetterHandler(fixture.Executor,
            new ReaderWithoutArtifacts(fixture.Reader), new FixedTimeProvider(Now.AddMinutes(9)));

        // Act
        var retry = await later.HandleAsync(Fixture.Context(fixture.SignerUserId, request), CancellationToken.None);
        var changed = await later.HandleAsync(Fixture.Context(fixture.SignerUserId,
            request with { SignedArtifactId = Uuid.CreateVersion4() }), CancellationToken.None);
        var otherProgram = await later.HandleAsync(Fixture.Context(fixture.SignerUserId,
            request with { ProgramId = Uuid.CreateVersion4() }), CancellationToken.None);
        var saved = await fixture.Reader.HydrateAsync(new LetterAggregate(fixture.TenantId, fixture.ProgramId,
            request.LetterId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.Equal(RequestErrorKind.NotFound, otherProgram.Error?.Kind);
        Assert.Equal(2, saved.Revision);
    }

    [Fact]
    public async Task ShouldRejectDifferentPersonalActorGivenNamedSignerIdentity()
    {
        // Arrange
        await using var fixture = new Fixture();
        var letterId = await fixture.SeedLetterAsync();
        var signedArtifactId = await fixture.SeedArtifactAsync(EvidenceInspectionOutcome.Clean);

        // Act
        var result = await fixture.Handler().HandleAsync(Fixture.Context(fixture.OtherUserId,
            new SignManagementRepresentationLetter(fixture.TenantId, fixture.ProgramId,
                letterId, fixture.SignerMemberId, signedArtifactId, Now.AddMinutes(2))),
            CancellationToken.None);
        var saved = await fixture.Reader.HydrateAsync(new LetterAggregate(fixture.TenantId,
            fixture.ProgramId, letterId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Empty(saved.Current!.Signatures);
        Assert.Equal(1, saved.Revision);
    }

    sealed class Fixture : IAsyncDisposable
    {
        readonly ServiceProvider _provider;
        readonly AsyncServiceScope _scope;
        readonly TimeProvider _clock = new FixedTimeProvider(Now.AddMinutes(3));
        public Uuid TenantId { get; } = Uuid.CreateVersion4();
        public Uuid ProgramId { get; } = Uuid.CreateVersion4();
        public Uuid ExaminationId { get; } = Uuid.CreateVersion4();
        public Uuid UserId { get; } = Uuid.CreateVersion4();
        public Uuid SignerUserId { get; } = Uuid.CreateVersion4();
        public Uuid OtherUserId { get; } = Uuid.CreateVersion4();
        public Uuid SignerMemberId => RbacIds.Member(TenantId, SignerUserId);
        public IAggregateReader Reader { get; }
        public IAggregateWriter Writer { get; }
        public IAggregateExecutor Executor { get; }

        public Fixture()
        {
            var services = new ServiceCollection();
            services.AddSingleton<IEventStore>(new InMemoryEventStore());
            services.AddPortia();
            _provider = services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateScopes = true,
            });
            _scope = _provider.CreateAsyncScope();
            Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
            Writer = _scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
            Executor = _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        }

        public SignManagementRepresentationLetterHandler Handler() =>
            new(Executor, Reader, _clock);

        public async Task<Uuid> SeedLetterAsync()
        {
            var letterId = Uuid.CreateVersion4();
            var letter = new LetterAggregate(TenantId, ProgramId, letterId);
            Assert.Null(letter.Record(new ManagementRepresentationLetterContent(ExaminationId,
                    "type_i", Uuid.CreateVersion4(), 1, Uuid.CreateVersion4(), Hash('c'),
                    Uuid.CreateVersion4(), 1, Hash('d'), "auditor", "letter-reference-1",
                    Uuid.CreateVersion4(), Hash('e'), new DateOnly(2026, 10, 1),
                    [new ManagementAssertionSigner(SignerMemberId, "ceo")]),
                RbacIds.Member(TenantId, UserId), "Compliance lead", Now));
            await Writer.SaveAsync(letter, new RequestDispatchContext(RequestActor.System));
            return letterId;
        }

        public async Task<Uuid> SeedArtifactAsync(EvidenceInspectionOutcome outcome)
        {
            var artifactId = Uuid.CreateVersion4();
            var artifact = new EvidenceArtifact(TenantId, artifactId);
            Assert.True(artifact.Register(new EvidenceArtifactContent("Signed representation letter", null,
                    "document", "Management signature capture", Now.AddMinutes(1),
                    new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), "confidential"),
                Hash('b'), 256, ActorReference.ForMember(SignerMemberId, "Chief Executive"),
                Now.AddMinutes(1)).IsSuccess);
            Assert.Null(artifact.RecordInspection(outcome, Now.AddMinutes(2)));
            await Writer.SaveAsync(artifact, new RequestDispatchContext(RequestActor.System));
            return artifactId;
        }

        public static Cntryl.Portia.RequestContext<T> Context<T>(Uuid userId, T request)
            where T : IRequestBase => new(request, new RequestDispatchContext(Actor(userId),
            new HttpInvocation("POST", "/v1/examinations/representation-letters/sign",
                "/v1/examinations/representation-letters/sign", "representation-letter-test")));

        static ClaimsPrincipal Actor(Uuid userId) => new(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString()),
                new Claim("email", "executive@example.test")], "BdgrzSession"));

        static string Hash(char value) => new(value, 64);

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }

    /// <summary>Reads as if every evidence artifact had been removed since the first attempt.</summary>
    sealed class ReaderWithoutArtifacts(IAggregateReader inner) : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
            where TAggregate : Aggregate =>
            aggregate is EvidenceArtifact ? ValueTask.FromResult(aggregate) : inner.HydrateAsync(aggregate, ct);
    }

    sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
