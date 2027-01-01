using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.Commitments.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Events;
using Badger.Features.Commitments.Aggregates;
using Badger.Features.Commitments.Commands;
using Badger.Features.Commitments.Handlers;
using Badger.Features.Commitments.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Commitments.Tests;

public sealed class CommitmentDraftReplayTests
{
    [Fact]
    public async Task ShouldCreateLegalLargeDraftGivenEscapedStatementAndContext()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var serviceId = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var id = CommitmentDraft.IdFor(tenant, program, "service_commitment", "SC-LARGE");
        await using var provider = ProgramManagementServices.Build(new RecordingPermissionAuthorizer(allowed: true),
            portia => portia.AddRequestHandler<CreateCommitmentDraftHandler>());
        await ProgramManagementServices.SeedAsync(provider, new ProductClientServiceRules(tenant, serviceId),
            service => service.Create(program, "Service", "Purpose", "Operations", user, "Author", DateTimeOffset.UtcNow));
        var request = new CreateCommitmentDraft(id, tenant, program, serviceId, "service_commitment", "SC-LARGE",
            new string('<', 16000), new string('<', 16000), "Signed MSA");

        // Act
        // Assert
        await Dispatch(provider, ProgramManagementServices.Actor(user), request, id)
            .ExpectSuccess(new CommitmentDraftRegistration(id, "service_commitment", "SC-LARGE", 1));
    }

    [Fact]
    public async Task ShouldReplayOriginalCreateAndRejectNewDraftGivenRetiredService()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var serviceId = Uuid.CreateVersion4();
        var actorId = Uuid.CreateVersion4();
        var requestId = Uuid.CreateVersion4();
        var actor = ProgramManagementServices.Actor(actorId);
        await using var provider = ProgramManagementServices.Build(
            new RecordingPermissionAuthorizer(allowed: true),
            portia => portia.AddRequestHandler<CreateCommitmentDraftHandler>());
        await ProgramManagementServices.SeedAsync(provider, new ProductClientServiceRules(tenantId, serviceId),
            service => service.Create(programId, "Client service", "Purpose", "Operations",
                actorId, "Author", DateTimeOffset.UtcNow));
        var original = new CreateCommitmentDraft(Badger.Features.Commitments.Aggregates.CommitmentDraft.IdFor(tenantId, programId, "service_commitment", "SC-01"), tenantId, programId, serviceId,
            "service_commitment", "SC-01", "Statement", "Context", "Source A");
        var registration = new CommitmentDraftRegistration(CommitmentDraft.IdFor(tenantId,
            programId, "service_commitment", "SC-01"), "service_commitment", "SC-01", 1);
        await Dispatch(provider, actor, original, requestId).ExpectSuccess(registration);
        await ProgramManagementServices.SeedAsync(provider, new ProductClientServiceRules(tenantId, serviceId),
            service =>
            {
                Assert.Null(service.Retire(1, "Service ended", actorId, "Author",
                    DateTimeOffset.UtcNow));
                return Result.Success;
            });

        // Act
        // Assert
        await Dispatch(provider, actor, original, Uuid.CreateVersion4()).ExpectSuccess(registration);
        await Dispatch(provider, ProgramManagementServices.Actor(Uuid.CreateVersion4()), original, Uuid.CreateVersion4())
            .ExpectFailure(RequestErrorKind.Conflict);
        await Dispatch(provider, actor, original with { Identifier = "SC-02", DraftId = CommitmentDraft.IdFor(tenantId, programId, "service_commitment", "SC-02") },
            Uuid.CreateVersion4()).ExpectFailure(RequestErrorKind.NotFound);
        await Dispatch(provider, actor, original with { Statement = "Changed statement" },
            requestId).ExpectFailure(RequestErrorKind.Conflict);
        var draft = await ProgramManagementServices.HydrateAsync(provider,
            new CommitmentRules(tenantId, registration.DraftId));
        var rejectedDraft = await ProgramManagementServices.HydrateAsync(provider,
            new CommitmentRules(tenantId,
                CommitmentDraft.IdFor(tenantId, programId, "service_commitment", "SC-02")));
        Assert.Equal(1, draft.Revision);
        Assert.False(rejectedDraft.IsCreated);
    }

    static RequestExpectations<CommitmentDraftRegistration> Dispatch(IServiceProvider provider,
        ClaimsPrincipal actor, CreateCommitmentDraft request,
        Uuid requestId) => RequestScenario.For(provider)
        .GivenActor(actor)
        .GivenMetadata(new RequestMetadata(request.DraftId, requestId, null))
        .When(request)
        .ExpectAuthorized()
        .ExpectHandled();
}
