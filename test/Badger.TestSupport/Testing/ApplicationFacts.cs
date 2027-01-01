using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Applications.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Tests.Testing;

/// <summary>Native operation provenance for application and system instance facts seeded straight into streams.</summary>
static class ApplicationFacts
{
    static readonly DateTimeOffset Accepted = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A fresh root operation owned by the application's own stream.</summary>
    public static OperationProvenance Application(Uuid tenantId, Uuid applicationId, Uuid? logicalId = null) =>
        Operation(new EventStreamAddress(tenantId.ToString(), DeclaredApplication.Area, applicationId.ToString()),
            logicalId);

    /// <summary>A fresh root operation owned by the system instance's own stream.</summary>
    public static OperationProvenance SystemInstance(Uuid tenantId, Uuid systemInstanceId, Uuid? logicalId = null) =>
        Operation(new EventStreamAddress(tenantId.ToString(), DeclaredSystemInstance.Area,
            systemInstanceId.ToString()), logicalId);

    /// <summary>A fresh root operation owned by the given aggregate's own stream.</summary>
    public static OperationProvenance For(Aggregate owner) => Operation(owner.Stream, null);

    static OperationProvenance Operation(EventStreamAddress owner, Uuid? logicalId)
    {
        var id = logicalId ?? Uuid.CreateVersion4();
        return new OperationProvenance(id, id, null, "Seed", ActorReference.ForMember(Uuid.CreateVersion4(), "Seed"),
            owner, "initial", null, "seed", Accepted, owner, owner);
    }
}
