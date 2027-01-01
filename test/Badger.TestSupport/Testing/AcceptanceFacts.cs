using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Badger.Tests.Testing.PersonalDecisionFacts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Reactors;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Retention.Commands;
using Badger.Features.SourceUse.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
namespace Badger.Tests.Testing;

/// <summary>
///     Seeds the paired personal decisions through the real owners and processes, and drives admitted acceptances and
///     staff assignments through their ordered process, as the reactor and sweep do.
/// </summary>
static class AcceptanceFacts
{
    /// <summary>Records and materializes the paired management acknowledgement and, for a conditional history, the partner evaluation.</summary>
    public static async Task PairedDecisionsAsync(IndependenceHost host, Uuid engagement, PartnerSetup partner,
        long engagementRevision = 1, bool evaluate = true)
    {
        var acknowledge = await AcknowledgementAsync(host, engagement, engagementRevision);
        Assert.True((await host.HttpAsync(acknowledge)).IsSuccess);
        var acknowledged = await PersonalDecisionFacts.RunAsync(host.Provider, host.Tenant, engagement, acknowledge.AcknowledgementId);
        Assert.Equal(ProcessState.Completed, acknowledged.State);
        if (!evaluate)
            return;
        var evaluation = await EvaluationAsync(host, engagement, partner, engagementRevision);
        Assert.True((await host.HttpAsync(evaluation, partner.Actor)).IsSuccess);
        var evaluated = await PersonalDecisionFacts.RunAsync(host.Provider, host.Tenant, engagement, evaluation.EvaluationId);
        Assert.Equal(ProcessState.Completed, evaluated.State);
    }

    public static ProcessKey KeyOf(Uuid operation, NativeFactReference source) =>
        ProcessKey.ForRoot(EngagementAcceptanceEffects.ProcessName, operation, source);

    /// <summary>The admitted acceptance or assignment of an engagement, or a failure when it is not admitted.</summary>
    public static Task<EngagementAcceptanceRecord> OperationAsync(IndependenceHost host, Uuid engagement, Uuid operation) =>
        OperationAsync(host.Provider, host.Tenant, engagement, operation);

    /// <summary>The admitted acceptance or assignment of an engagement in any composition.</summary>
    public static async Task<EngagementAcceptanceRecord> OperationAsync(IServiceProvider provider, Uuid tenant,
        Uuid engagement, Uuid operation)
    {
        await using var scope = provider.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new ServiceEngagementIndependence(tenant, engagement, selectedRootId: operation)))
            .OperationOf(operation) ?? throw new InvalidOperationException("Admit first.");
    }

    /// <summary>The canonical acquisition keys of the frozen manifests of an admitted operation, as the reactor derives them.</summary>
    public static Task<IReadOnlyList<string>> TargetsAsync(IndependenceHost host, Uuid engagement, Uuid operation) =>
        TargetsAsync(host.Provider, host.Tenant, engagement, operation);

    /// <summary>The canonical acquisition keys of an admitted operation in any composition.</summary>
    public static async Task<IReadOnlyList<string>> TargetsAsync(IServiceProvider provider, Uuid tenant, Uuid engagement,
        Uuid operation)
    {
        var admitted = await OperationAsync(provider, tenant, engagement, operation);
        await using var scope = provider.CreateAsyncScope();
        var content = scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var intent = await content.ReadJsonAsync<EngagementIndependenceIntent>(tenant.ToString(), admitted.Intent);
        return EngagementAcceptanceProcess.Targets(
            await content.ReadSelectionAsync<SourceUseRequirement>(tenant.ToString(), intent.SourceUses),
            await content.ReadSelectionAsync<PracticeSubjectIntent>(tenant.ToString(), intent.Subjects));
    }

    /// <summary>Creates (if absent) the process record of an admitted operation without dispatching any receiver.</summary>
    public static Task<ProcessRecord> StartAsync(IndependenceHost host, Uuid engagement, Uuid operation) =>
        StartAsync(host.Provider, host.Tenant, engagement, operation);

    /// <summary>Creates (if absent) the process record of an admitted operation in any composition.</summary>
    public static async Task<ProcessRecord> StartAsync(IServiceProvider provider, Uuid tenant, Uuid engagement,
        Uuid operation)
    {
        var admitted = await OperationAsync(provider, tenant, engagement, operation);
        var targets = await TargetsAsync(provider, tenant, engagement, operation);
        await using var scope = provider.CreateAsyncScope();
        var stream = new ServiceEngagementIndependence(tenant, engagement).Stream;
        return await scope.ServiceProvider.GetRequiredService<IProcessRecordStore>().CreateIfAbsentAsync(
            ProcessRecord.Start(KeyOf(operation, NativeFactReference.Of(stream, admitted.Requested)), NativeFactReference.Of(stream, admitted.Requested),
                admitted.RequestedOperation.Operation.Episode, admitted.Intent, targets, DateTimeOffset.UtcNow));
    }

    /// <summary>Starts (if absent) and drives the process of an admitted operation until it ends or waits.</summary>
    public static Task<ProcessRecord> RunAsync(IndependenceHost host, Uuid engagement, Uuid operation) =>
        RunAsync(host.Provider, host.Tenant, engagement, operation);

    /// <summary>Starts (if absent) and drives the process of an admitted operation in any composition.</summary>
    public static async Task<ProcessRecord> RunAsync(IServiceProvider provider, Uuid tenant, Uuid engagement,
        Uuid operation)
    {
        var started = await StartAsync(provider, tenant, engagement, operation);
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ProcessDriver>().RunAsync(started.Key, "test-worker",
            new RequestDispatchContext(RequestActor.System), CancellationToken.None);
    }

    /// <summary>Requests an abort of the process of an admitted operation, as an operator or the sweep would.</summary>
    public static async Task<ProcessRecord> AbortAsync(IndependenceHost host, Uuid engagement, Uuid operation)
    {
        var started = await StartAsync(host, engagement, operation);
        await using var scope = host.Provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ProcessDriver>().AbortAsync(started.Key);
    }

    /// <summary>Builds the receiver command of one step of the process, as the driver would for that record.</summary>
    public static async Task<IRequest<ReceiverOutcome>?> BuildAsync(IndependenceHost host, ProcessRecord record,
        string receiver, string? target = null)
    {
        await using var scope = host.Provider.CreateAsyncScope();
        var definition = scope.ServiceProvider.GetRequiredService<ProcessCatalog>().Get(record.Key.ProcessKind);
        var stage = receiver is nameof(RejectServiceEngagementAcceptance) or nameof(RejectServiceEngagementStaffAssignment)
            ? "abort"
            : definition.Stages.Single(item => item.Receivers.Contains(receiver)).Stage;
        var step = new ProcessStep(record, stage, receiver, target,
            EngagementAcceptanceEffects.ReceiverCommandId(record.Source.EventId, receiver, target, record.Episode));
        return await definition.CreateReceiver(step, scope.ServiceProvider, CancellationToken.None);
    }

    /// <summary>Creates the draft of an engagement led by a new staff member, without recording any service.</summary>
    public static async Task<Uuid> CreateEngagementAsync(IndependenceHost host, string practice = "attest")
    {
        var lead = await host.RegisterStaffAsync(practice);
        var engagement = Uuid.CreateVersion4();
        var created = await host.SendAsync(new CreateServiceEngagement(host.Tenant, engagement, 0,
            IndependenceHost.Draft(lead)));
        Assert.True(created.IsSuccess, created.Error?.Message);
        return engagement;
    }

    /// <summary>
    ///     Creates an open-ended attest or advisory engagement and records the conditionally compatible readiness
    ///     service, so a partner evaluation is required for an attest acceptance.
    /// </summary>
    public static async Task<Uuid> SeedOpenEngagementAsync(IndependenceHost host, string practice = "attest")
    {
        var lead = await host.RegisterStaffAsync(practice);
        var engagement = Uuid.CreateVersion4();
        var created = await host.SendAsync(new CreateServiceEngagement(host.Tenant, engagement, 0,
            IndependenceHost.OpenDraft(lead)));
        Assert.True(created.IsSuccess, created.Error?.Message);
        var recorded = await host.SendAsync(new RecordNonattestService(host.Tenant, Uuid.CreateVersion4(), 0,
            ReadinessService()));
        Assert.True(recorded.IsSuccess, recorded.Error?.Message);
        return engagement;
    }

    /// <summary>Accepts an open-ended engagement through its paired decisions and process; returns the accepting partner.</summary>
    public static async Task<(Uuid Engagement, PartnerSetup Partner, Uuid Operation)> AcceptedAsync(
        IndependenceHost host, string practice = "attest")
    {
        var partner = await SeedPartnerAsync(host, null, practice);
        var engagement = await SeedOpenEngagementAsync(host, practice);
        await PairedDecisionsAsync(host, engagement, partner, evaluate: practice == "attest");
        var command = AcceptCommand(host, engagement);
        Assert.True((await host.HttpAsync(command, partner.Actor)).IsSuccess);
        var record = await RunAsync(host, engagement, command.CommandId);
        Assert.Equal(ProcessState.Completed, record.State);
        return (engagement, partner, command.CommandId);
    }

    /// <summary>
    ///     Runs the root reactor of the acceptance process over the committed facts of the host's client, as the
    ///     production worker does: it starts the process from each admission and drives it under the reactor principal.
    /// </summary>
    public static async Task RunRootReactorAsync(IndependenceHost host)
    {
        Assert.Single(host.Scope.ServiceProvider.GetServices<WorkloadRegistration>(),
            item => item.Name == EngagementAcceptanceReactor.WorkloadName);
        await host.Fixture.RunProcessorUntilIdleAsync<EngagementAcceptanceReactor>(
            new TenantId(host.Tenant.ToString()));
    }

    /// <summary>The process record of an operation, or null when no process was started for it.</summary>
    public static async Task<ProcessRecord?> RecordOfAsync(IndependenceHost host, Uuid engagement, Uuid operation)
    {
        await using var scope = host.Provider.CreateAsyncScope();
        var admitted = await OperationAsync(host, engagement, operation);
        var source = NativeFactReference.Of(new ServiceEngagementIndependence(host.Tenant, engagement).Stream,
            admitted.Requested);
        return await scope.ServiceProvider.GetRequiredService<IProcessRecordStore>().ReadAsync(KeyOf(operation, source));
    }

    /// <summary>The acceptance command for the exact current revision of the engagement.</summary>
    public static AcceptServiceEngagement AcceptCommand(IndependenceHost host, Uuid engagement, long revision = 1) =>
        new(Uuid.CreateVersion4(), host.Tenant, engagement, revision);

    /// <summary>
    ///     Seeds ratified rules, a current engagement partner and an attest engagement with its complete paired
    ///     decisions, so the next step is the acceptance itself.
    /// </summary>
    public static async Task<(Uuid Engagement, PartnerSetup Partner)> ReadyAsync(IndependenceHost host,
        string practice = "attest", IndependenceRuleContent? rules = null)
    {
        var partner = await SeedPartnerAsync(host, rules, practice);
        var (engagement, _) = await SeedEngagementAsync(host, practice);
        await PairedDecisionsAsync(host, engagement, partner, evaluate: practice == "attest");
        return (engagement, partner);
    }

    /// <summary>Dispatches a receiver command as the trusted system caller.</summary>
    public static Task<Result<ReceiverOutcome>> SendAsync(IndependenceHost host, IRequest<ReceiverOutcome> command) =>
        SendReceiverAsync(host.Provider, command);

    public static ClaimsPrincipal Actor(PartnerSetup partner) => partner.Actor;
}
