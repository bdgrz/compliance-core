using System.Security.Claims;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Testing;

/// <summary>A direct request context whose logical id is the request's own identity when it has one.</summary>
sealed class InventoryRequestContext<TRequest>(TRequest request, ClaimsPrincipal actor)
    : IRequestContext<TRequest> where TRequest : notnull
{
    readonly Uuid _requestId = request is IIdentifiedRequest identified ? identified.RequestId : Uuid.CreateVersion4();

    public TRequest Request => request;
    public ClaimsPrincipal Actor => actor;
    public Uuid ExecutionId { get; } = Uuid.CreateVersion4();
    public Uuid RequestId => _requestId;
    public Uuid CorrelationId => _requestId;
    public Uuid? CausationId => null;
    public Uuid CauseId => _requestId;
    public DateTimeOffset StartedAt { get; } = ApplicationInventoryHost.Now;
    public RequestInvocation Invocation { get; } = new DirectInvocation();
}
