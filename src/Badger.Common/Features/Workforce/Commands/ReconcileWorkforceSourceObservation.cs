using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Retention.Models;
namespace Badger.Features.Workforce.Commands;

/// <summary>
///     Records accepted provenance after canonical facts match, or dismisses conflicting facts with
///     an attributable note. This personal decision is HTTP-only. Never changes canonical facts or
///     platform/provider access.
/// </summary>
[Discriminator("bdgrz.workforce.source.reconcile", 1)]
public sealed record ReconcileWorkforceSourceObservation(Uuid TenantId, Uuid ObservationId,
    long ExpectedRevision, long ExpectedTargetRevision, string Outcome, string Note)
    : IRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
