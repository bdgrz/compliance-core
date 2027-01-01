using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.SourceUse.Models;

readonly record struct SourceUseSlot(Uuid Root, EventStreamAddress FirstOwner, ulong SourceGeneration, string Purpose)
{
    public static SourceUseSlot Of(EventStreamAddress owner, ReservationKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Target != owner)
            throw new ArgumentException("The key names another target owner.", nameof(key));
        return new(key.RootOperationId, key.FirstOwner, key.SourceGeneration, key.Purpose);
    }

    public static SourceUseSlot Of(EventStreamAddress owner, SourceUsePurpose purpose, ISourceUseFact fact)
    {
        ArgumentNullException.ThrowIfNull(fact);
        return Of(owner, purpose, fact.Operation, fact.Generation, fact.Owner);
    }

    public static SourceUseSlot Of(EventStreamAddress owner, SourceUsePurpose purpose, OperationProvenance operation,
        long generation, EventStreamAddress? factOwner = null)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (factOwner is not null && factOwner != owner || operation.Owner != owner || generation < 0 ||
            operation.RootOperationId == Uuid.Empty)
            throw new InvalidOperationException("A source use fact belongs to its own owner stream and root operation.");
        return new(operation.RootOperationId, operation.FirstOwner ?? operation.Owner, (ulong)generation,
            SourceUseReservations.PurposeName(purpose));
    }
}
