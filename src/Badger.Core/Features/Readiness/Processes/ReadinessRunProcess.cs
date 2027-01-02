using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Processes.Models;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Commands;
using Badger.Features.Readiness.Events;
using Badger.Features.Readiness.Models;
namespace Badger.Features.Readiness.Processes;

/// <summary>
///     The ordered readiness run process: compute the assessment on its own owner purely from the frozen inputs, then
///     adopt the exact computed assessment under the exact pending adoption generation the admission reserved. The
///     root is the run admission, so the complete input snapshot exists on the program readiness before anything is
///     computed. The adopting receiver builds its proofs from the recorded computation the process kept, so a crash
///     between the two receivers never loses it. A run that can never be computed rejects the process: the abort
///     receiver records the failure on the program, which releases the pending generation for a new run.
/// </summary>
static class ReadinessRunProcess
{
    public const string Compute = "compute";
    public const string Adopt = "adopt";

    public static ProcessDefinition Definition() => new(ReadinessEffects.RunProcessName,
        [nameof(ReadinessAssessmentRequested)], true,
        [
            new ProcessStageDefinition(Compute, [nameof(ComputeReadinessAssessment)],
                "Pure child computation from the frozen snapshot."),
            new ProcessStageDefinition(Adopt, [nameof(AdoptReadinessAssessment)], "Exact pending adoption generation."),
        ], [nameof(AbortReadinessRun)], Receiver);

    static async ValueTask<IRequest<ReceiverOutcome>?> Receiver(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        var record = step.Record;
        var tenant = Uuid.Parse(record.Key.Realm, System.Globalization.CultureInfo.InvariantCulture);
        var content = services.GetRequiredService<IImmutableContentStore>();
        ReadinessRunIntent intent;
        try
        {
            intent = await ReadinessContent.ReadAsync<ReadinessRunIntent>(content, tenant, record.Intent, ct)
                .ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            throw new SourceFactVerificationException($"The frozen run cannot be verified yet: {exception.Message}");
        }

        var root = record.Key.RootOperationId;
        var generation = (long)intent.AdoptionGeneration;
        switch (step.Receiver)
        {
            case nameof(ComputeReadinessAssessment):
                return new ComputeReadinessAssessment(step.CommandId, record.Source,
                    new ReadinessAssessment(tenant, intent.ProgramId, intent.AssessmentId).Stream, root, generation,
                    null, record.Intent, intent.ProgramId, intent.AssessmentId);
            case nameof(AdoptReadinessAssessment):
                {
                    var recorded = record.Facts.GetValueOrDefault(nameof(ComputeReadinessAssessment))
                        ?? throw new SourceFactVerificationException(
                            "The recorded assessment is not kept on the process yet.");
                    return new AdoptReadinessAssessment(step.CommandId, recorded,
                        new ProgramReadiness(tenant, intent.ProgramId).Stream, root, generation, null, record.Intent,
                        intent.ProgramId, intent.AssessmentId, generation, record.Source);
                }
            case nameof(AbortReadinessRun):
                return new AbortReadinessRun(step.CommandId, record.Source,
                    new ProgramReadiness(tenant, intent.ProgramId).Stream, root, generation, record.Intent,
                    intent.ProgramId, record.Note ?? "The readiness run was aborted.");
            default:
                throw new InvalidOperationException($"{step.Receiver} is not a readiness run receiver.");
        }
    }
}
