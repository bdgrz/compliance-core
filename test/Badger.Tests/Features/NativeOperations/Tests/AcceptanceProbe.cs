using Cntryl.Portia;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.NativeOperations.Tests;

/// <summary>Minimal first owner whose single native fact is the admission; edits advance its revision.</summary>
sealed class AcceptanceProbe : Aggregate
{
    public const string Realm = "tenant-a";

    public AcceptanceProbe(Uuid probeId, Uuid selectedLogicalId = default)
        : base(probeId, StreamOf(probeId))
    {
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<ProbeAdmitted>(Apply);
        On<ProbeEdited>(Apply);
    }

    public NativeAcceptance Acceptance { get; }

    public string? Payload { get; private set; }

    public int Admissions { get; private set; }

    public static EventStreamAddress StreamOf(Uuid probeId) => new(Realm, "probes", probeId.ToString());

    public Result Admit(OperationProvenance operation, ImmutableContentRef firstResponse, string payload,
        ulong expectedRevision)
    {
        if (Version != expectedRevision)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict, "The probe revision changed.", false));
        RaiseEvent(new ProbeAdmitted(Id, payload, operation, firstResponse));
        return Result.Success;
    }

    public Result Edit(string payload)
    {
        RaiseEvent(new ProbeEdited(Id, payload));
        return Result.Success;
    }

    void Apply(ProbeAdmitted ev)
    {
        Acceptance.Observe(ev);
        Payload = ev.Payload;
        Admissions++;
    }

    void Apply(ProbeEdited ev) => Payload = ev.Payload;
}
