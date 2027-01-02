using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.Controls.Readers;
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Handlers;
using Badger.Features.Evaluations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Evaluations.Tests;

public sealed class EvaluationPlanNativeRecoveryTests
{
    [Fact]
    public async Task ShouldRecoverOriginalAcceptedResultGivenEqualWinnerBeforePreparationContentFailure()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var request = new DefineControlEvaluationPlan(fixture.TenantId, fixture.ProgramId, fixture.ControlId,
            fixture.ControlVersionId, 0, "Review exact source",
            [new EvaluationProcedureStep("design", "inspection",
                [new EvaluationInspectedItem("control", fixture.ControlId.ToString(), fixture.ControlVersionId.ToString())],
                "The exact source is implemented.")], false);
        ControlEvaluationPlanVersionView? winner = null;
        var content = new CommitThenFailContent(fixture.Content, async () =>
        {
            winner = (await fixture.AsAsync(fixture.LeadUserId, request)).Value;
        });
        await using var scope = fixture.Provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var reader = services.GetRequiredService<IAggregateReader>();
        var operations = new NativeOperationExecutor(reader, services.GetRequiredService<IAggregateExecutor>(), content);
        var handler = new DefineControlEvaluationPlanHandler(operations, services.GetRequiredService<ControlReader>(),
            services.GetRequiredService<OperatingAuthority>(), content, TimeProvider.System);
        var context = new InventoryRequestContext<DefineControlEvaluationPlan>(request,
            ProgramManagementServices.Actor(fixture.LeadUserId));

        // Act
        var result = await handler.HandleAsync(context, CancellationToken.None);
        var owner = await reader.HydrateAsync(new ControlEvaluationPlan(fixture.TenantId, fixture.ProgramId, fixture.ControlId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(content.Failed);
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.NotNull(winner);
        Assert.Equal(JsonSerializer.Serialize(winner, ComplianceCoreJsonContext.Default.ControlEvaluationPlanVersionView),
            JsonSerializer.Serialize(result.Value!.Value, ComplianceCoreJsonContext.Default.ControlEvaluationPlanVersionView));
        Assert.Equal(1, owner.Revision);
    }

    sealed class CommitThenFailContent(IImmutableContentStore inner, Func<Task> commitWinner) : IImmutableContentStore
    {
        public bool Failed { get; private set; }
        public async Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema,
            string mediaType, ReadOnlyMemory<byte> bytes, CancellationToken ct = default)
        {
            if (!Failed)
            {
                Failed = true;
                await commitWinner();
                throw new ImmutableContentUnavailableException("Content became unavailable after the equal winner committed.");
            }
            return await inner.WriteVerifiedAsync(realm, contentId, schema, mediaType, bytes, ct);
        }
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default) => inner.ReadVerifiedAsync(realm, reference, ct);
    }
}
