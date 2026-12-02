using Cntryl.Portia;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Processes;
using Bdgrz.Compliance.Features.AccessControl.Rules;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.AuditorRequests.Models;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NamedRecords.Processes;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.PolicyDistribution.Processes;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Providers.History;
using Bdgrz.Compliance.Features.Providers.Rules;
using Bdgrz.Compliance.Features.Readiness.Models;
using Bdgrz.Compliance.Features.Remediation.Rules;
using Bdgrz.Compliance.Features.Risks.Models;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SourceFacts.Rules;
using Bdgrz.Compliance.Features.Tenants.Contracts;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Features.Examinations.Aggregates;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.UserIdentities.Aggregates;
namespace Bdgrz.Compliance.Tests.Testing;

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
