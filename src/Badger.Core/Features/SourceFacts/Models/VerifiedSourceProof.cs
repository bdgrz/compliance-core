using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.SourceFacts.Models;

/// <summary>
/// Server-internal proof that a concrete native event was re-read and matched. Only this assembly can construct it,
/// so a request cannot manufacture one.
/// </summary>
/// <typeparam name="TFacts">The verified facts carried by the proof.</typeparam>
public sealed record VerifiedSourceProof<TFacts>
{
    internal VerifiedSourceProof(EventStreamAddress source, Uuid eventId, ulong physicalPosition,
        ulong ownerRevision, string payloadSha256, TFacts facts, ulong globalPosition, ulong realmPosition)
    {
        Source = source;
        EventId = eventId;
        PhysicalPosition = physicalPosition;
        OwnerRevision = ownerRevision;
        PayloadSha256 = payloadSha256;
        Facts = facts;
        GlobalPosition = globalPosition;
        RealmPosition = realmPosition;
    }

    /// <summary>The native stream.</summary>
    public EventStreamAddress Source { get; }

    /// <summary>The event id.</summary>
    public Uuid EventId { get; }

    /// <summary>The resource offset.</summary>
    public ulong PhysicalPosition { get; }

    /// <summary>The metadata replay version, distinct from any public logical revision.</summary>
    public ulong OwnerRevision { get; }

    /// <summary>SHA-256 over the concrete serialized payload.</summary>
    public string PayloadSha256 { get; }

    /// <summary>The verified facts.</summary>
    public TFacts Facts { get; }

    /// <summary>The global offset.</summary>
    public ulong GlobalPosition { get; }

    /// <summary>The realm offset.</summary>
    public ulong RealmPosition { get; }
}
