using System.Globalization;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AuditorRequests.Processes;

/// <summary>
///     Shared construction of the auditor request receivers of <c>IndependentChildMaterialization</c>. A record belongs to
///     a receiver only when its source is a request stream and its frozen intent names that child kind, so the other
///     kinds listed by the shared definition are never built from an auditor admission.
/// </summary>
static class AuditorChildMaterializationReceivers
{
    /// <summary>The frozen admission of a record when it is a child admission of <paramref name="kind" />, else null.</summary>
    public static async ValueTask<ChildAdmissionIntent?> AdmissionAsync(ProcessStep step, AdmittedChildKind kind,
        IServiceProvider services, CancellationToken ct)
    {
        var record = step.Record;
        if (step.Target is null || record.Source.Stream.Area != AuditorRequest.Area ||
            record.Intent.Schema != ChildAdmissionIntent.Schema)
            return null;
        var tenant = Uuid.Parse(record.Key.Realm, CultureInfo.InvariantCulture);
        try
        {
            var intent = await AuditorContent.ReadAsync<ChildAdmissionIntent>(
                services.GetRequiredService<IImmutableContentStore>(), tenant, record.Intent, ct).ConfigureAwait(false);
            return intent.ChildKind == kind ? intent : null;
        }
        catch (ImmutableContentUnavailableException exception)
        {
            throw new SourceFactVerificationException($"The frozen admission cannot be verified yet: {exception.Message}");
        }
    }

    /// <summary>Reads the authored content of an admission, or waits when it cannot be verified yet.</summary>
    public static async ValueTask<T> AuthoredAsync<T>(ProcessStep step, ChildAdmissionIntent intent,
        IServiceProvider services, CancellationToken ct) where T : notnull
    {
        try
        {
            return await AuditorContent.ReadAsync<T>(services.GetRequiredService<IImmutableContentStore>(),
                Uuid.Parse(step.Record.Key.Realm, CultureInfo.InvariantCulture), intent.CanonicalAuthoredContent, ct)
                .ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            throw new SourceFactVerificationException($"The frozen admission cannot be verified yet: {exception.Message}");
        }
    }
}
