using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Events;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Rules;

/// <summary>
///     Verifies a receiver's frozen range intent: it is read from verified immutable content and the accepted opening
///     or amendment carrying exactly that intent is found on the authoritative period owner. Nothing a command states
///     is trusted until the owner confirms it; a fact that is not visible yet is transient.
/// </summary>
sealed class TypeIIRangeVerifier(IAggregateReader reader, IImmutableContentStore content)
{
    public async ValueTask<TypeIIRangeChange> VerifyAsync(string realm, ImmutableContentRef intentReference,
        Uuid operationId, Uuid periodId, Uuid selectedCommandId, CancellationToken ct, Uuid selectedSourceId = default)
    {
        ArgumentNullException.ThrowIfNull(intentReference);
        Uuid tenantId;
        try
        {
            tenantId = Uuid.Parse(realm, CultureInfo.InvariantCulture);
        }
        catch (FormatException)
        {
            return TypeIIRangeChange.Failed(Permanent("The receiver names a stream outside a tenant realm."));
        }

        TypeIIRangeIntent intent;
        try
        {
            intent = await TypeIIRangeContent.ReadIntentAsync(content, realm, intentReference, ct)
                .ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return TypeIIRangeChange.Failed(new RequestError(RequestErrorKind.Conflict, "The frozen range intent cannot be verified.", exception is ImmutableContentUnavailableException));
        }

        if (operationId == Uuid.Empty || periodId == Uuid.Empty || intent.Header.RootOperationId != operationId ||
            intent.PeriodId != periodId || !intent.NewRange.IsValid ||
            intent.OldRange is { IsValid: false } ||
            (intent.OperationKind == TypeIIRangeOperationKind.Opening
                ? intent.PriorGrant is not null || intent.OldRange is not null
                : intent.PriorGrant is null || intent.OldRange is null))
            return TypeIIRangeChange.Failed(Permanent("The command differs from the frozen range intent."));

        var period = await reader.HydrateAsync(new TypeIIPeriod(tenantId, intent.ProgramId, intent.PeriodId,
            selectedCommandId, operationId, selectedSourceId), ct).ConfigureAwait(false);
        if (period.ProgramId != intent.ProgramId)
            return TypeIIRangeChange.Failed(Permanent("The frozen range intent belongs to another program owner."));
        if (period.AcceptedFor(operationId) is not { } accepted)
            return TypeIIRangeChange.Failed(Transient("The accepted opening or amendment is not visible yet."));
        if (TypeIIPeriod.IntentOf(accepted) != intentReference ||
            (accepted is TypeIIPeriodOpeningAccepted) != (intent.OperationKind == TypeIIRangeOperationKind.Opening))
            return TypeIIRangeChange.Failed(Permanent("The source is not the accepted operation of this intent."));
        var revision = accepted switch
        {
            TypeIIPeriodOpeningAccepted opening => opening.Revision,
            TypeIIPeriodAmendmentAccepted amendment => amendment.Revision,
            _ => throw new InvalidOperationException("An accepted operation is an opening or an amendment."),
        };
        return new TypeIIRangeChange(tenantId, period, accepted, revision, intent, null);
    }

    static RequestError Permanent(string message) => new(RequestErrorKind.Conflict, message, false);

    static RequestError Transient(string message) => new(RequestErrorKind.Conflict, message, true);
}
