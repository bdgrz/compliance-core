using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Commands;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Applications.Handlers;

/// <summary>
///     Declares an application as the root native acceptance of its client-chosen identity on the application's own
///     stream. An exact retry replays the original registration after any later change; a changed creation, actor or
///     reserved identity conflicts without an append.
/// </summary>
public sealed class DeclareApplicationHandler(NativeOperationExecutor operations, IAggregateReader reader,
    IImmutableContentStore content, TimeProvider clock, RestrictedApplicationVisibility visibility,
    ApplicationGovernedDeclarationGate? gate = null)
    : IRequestHandler<DeclareApplication, ApplicationRegistration>
{
    const string CommandKind = "DeclareApplication";

    public async ValueTask<Result<ApplicationRegistration>> HandleAsync(
        IRequestContext<DeclareApplication> context, CancellationToken ct)
    {
        var (memberId, display) = ApplicationActor.From(context);
        var request = context.Request;
        if (request.ApplicationId == Uuid.Empty || request.TenantId == Uuid.Empty)
            return Invalid("An application declaration requires its application and tenant identity.");
        if (request.SystemOwnerPersonId == Uuid.Empty || request.AccessOwnerPersonId == Uuid.Empty)
            return Invalid("Application owners must identify recorded workforce people in this tenant.");
        var governed = gate?.IsEnabled ?? false;
        var current = await reader.HydrateAsync(Owner(request), ct).ConfigureAwait(false);
        // Restricted existence is never disclosed to a caller who may not read the application, whether the
        // application is found now or appears between this read and the append.
        var canReadRestricted = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId) &&
                                await visibility.HasRestrictedApplicationPermissionAsync(request.TenantId, userId,
                                    request.ApplicationId, ct).ConfigureAwait(false);
        if (Hidden(current, canReadRestricted))
            return Result<ApplicationRegistration>.Failure(NotFound);

        var provenance = ApplicationInventoryOperations.Provenance(request.ApplicationId, CommandKind,
            current.Stream, memberId, null, AuthoredIntentDigest.Compute(Canonical(request)), clock.GetUtcNow());
        var binding = AcceptedOperationBinding.Of(provenance);
        FirstResponseDescriptor? response = null;
        if (current.Acceptance.Decide(binding) == NativeAcceptanceDecision.None)
        {
            var owners = await ApplicationOwnerReferences.ValidateAsync(reader, request.TenantId,
                request.SystemOwnerPersonId, request.AccessOwnerPersonId, ct).ConfigureAwait(false);
            if (owners is not null)
                return Result<ApplicationRegistration>.Failure(owners);
            response = await ApplicationInventoryOperations.RegistrationAsync(content, request.TenantId,
                ApplicationInventoryOperations.ApplicationRegistrationSchema,
                new ApplicationRegistration(request.ApplicationId), ct).ConfigureAwait(false);
        }

        var outcome = await operations.ExecuteAsync(new NativeOperation<DeclaredApplication>(binding,
            () => Owner(request), app => app.Acceptance,
            app => Hidden(app, canReadRestricted)
                ? Result<FirstResponseDescriptor>.Failure(NotFound)
                : ApplicationInventoryOperations.Prepared(app.PrepareDeclare(request.Name, request.Purpose,
                    request.OwnerReference, request.Classification, request.SystemOwnerPersonId,
                    request.AccessOwnerPersonId, request.ApplicationKind, request.Criticality, governed), response),
            (DeclaredApplication app, ImmutableContentRef frozen) => Hidden(app, canReadRestricted)
                ? Result.Failure(NotFound)
                : app.Declare(provenance, frozen, request.Name,
                    request.Purpose, request.OwnerReference, memberId, display, provenance.AcceptedAt,
                    request.Classification, request.SystemOwnerPersonId, request.AccessOwnerPersonId,
                    request.IsRestricted, request.ApplicationKind, request.Criticality, governed)), context, ct)
            .ConfigureAwait(false);
        return await ApplicationImportContent.ResponseAsync<ApplicationRegistration>(content, request.TenantId,
            outcome, ct).ConfigureAwait(false);
    }

    /// <summary>The authored intent as the owner reads it: text is trimmed and blank optional text is absent.</summary>
    static DeclareApplication Canonical(DeclareApplication request) => request with
    {
        Name = request.Name?.Trim()!,
        Purpose = request.Purpose?.Trim()!,
        OwnerReference = ApplicationInventoryOperations.Optional(request.OwnerReference),
        Classification = ApplicationInventoryOperations.Optional(request.Classification),
        ApplicationKind = ApplicationInventoryOperations.Optional(request.ApplicationKind),
        Criticality = ApplicationInventoryOperations.Optional(request.Criticality),
    };

    static RequestError NotFound { get; } = new(RequestErrorKind.NotFound, "The application was not found.");

    static bool Hidden(DeclaredApplication app, bool canReadRestricted) =>
        app.IsCreated && app.IsRestricted && !canReadRestricted;

    static DeclaredApplication Owner(DeclareApplication request) =>
        new(request.TenantId, request.ApplicationId, request.ApplicationId);

    static Result<ApplicationRegistration> Invalid(string message) =>
        Result<ApplicationRegistration>.Failure(new RequestError(RequestErrorKind.Validation, message));
}
