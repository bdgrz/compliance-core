using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Tests.Testing;

/// <summary>
///     Records every send of an invitation. It can fail the first send as a provider rejection, return an unknown
///     outcome, or cancel the worker right after the first send is accepted to simulate a lost stored result.
/// </summary>
sealed class RecordingInvitationDelivery : ITenantInvitationDelivery
{
    public List<(Uuid AttemptId, Uuid TenantId, string EmailAddress, string Token)> Sends { get; } = [];

    public bool FailFirst { get; init; }

    public bool UnknownFirst { get; init; }

    public CancellationTokenSource? CancelAfterFirstSend { get; set; }

    public ValueTask SendAsync(Uuid attemptId, Uuid tenantId, string emailAddress, string token, CancellationToken ct)
    {
        Sends.Add((attemptId, tenantId, emailAddress, token));
        if (FailFirst && Sends.Count == 1)
            throw new InvalidOperationException($"provider secret {token} for {emailAddress}");
        if (UnknownFirst && Sends.Count == 1)
            throw new TenantInvitationDeliveryException(TenantInvitationDeliveryAttempt.Unknown,
                "provider_outcome_unknown");
        if (CancelAfterFirstSend is { } cancellation && Sends.Count == 1)
        {
            cancellation.Cancel();
            ct.ThrowIfCancellationRequested();
        }

        return ValueTask.CompletedTask;
    }
}
