using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Exports.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Events;
using Badger.Features.UserIdentities.Handlers;
using Badger.Features.Work.Authorizers;
using Badger.Features.Workforce.Models;
namespace Badger.Tests.Features.UserIdentities.Tests;

/// <summary>The email address routes: caller-chosen identities, native facts and exact HTTP retries.</summary>
[Trait("Category", "WebIntegration")]
public sealed class EmailChallengeTransportTests
{
    const string Email = "challenge-transport@example.com";

    [Fact]
    public async Task ShouldAcceptReserveIssueAndVerifyOnceGivenExactHttpRetries()
    {
        // Arrange
        await using var factory = ProviderHttpMcpTests.CreateFactory();
        using var client = factory.CreateClient();
        using var login = await client.PostAsJsonAsync("/v1/developer-user-sessions", new { email_address = Email }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var session = await client.GetAsync("/auth/session", cancellationToken: TestContext.Current.CancellationToken);
        var userId = Uuid.Parse((await session.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: TestContext.Current.CancellationToken)).GetProperty("id").GetString()!,
            System.Globalization.CultureInfo.InvariantCulture);
        var reserve = Uuid.CreateVersion4();
        var challenge = Uuid.CreateVersion4();
        var verification = $"/v1/email-challenges/{challenge}/verification";

        // Act
        var reserved = await PutTwiceAsync($"/v1/users/{userId}/email-address-reservations/{reserve}", new { email_address = Email, expected_revision = -1 });
        var issued = await PutTwiceAsync($"/v1/email-challenges/{challenge}", new { user_id = userId.ToString(), email_address = Email });
        var issuedFact = (await FactsAsync(factory)).OfType<EmailChallengeIssued>().Single();
        var token = factory.Services.GetRequiredService<EmailChallengeTokenKeys>()
            .Derive(issuedFact.TokenKeyId, challenge, userId, Email, issuedFact.ExpiresAt);
        var verified = await PutTwiceAsync(verification, new { user_id = userId.ToString(), email_address = Email, token });
        using var wrongToken = await client.PutAsJsonAsync(verification, new { user_id = userId.ToString(), email_address = Email, token = new string('0', 64) }, cancellationToken: TestContext.Current.CancellationToken);
        using var status = await client.GetAsync($"/v1/email-challenges?user_id={userId}&email_address={Uri.EscapeDataString(Email)}", cancellationToken: TestContext.Current.CancellationToken);
        var facts = await FactsAsync(factory);

        // Assert
        Assert.All(new[] { reserved, issued, verified }, code => Assert.Equal(HttpStatusCode.OK, code));
        Assert.False(wrongToken.IsSuccessStatusCode);
        Assert.Equal("verified", (await status.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: TestContext.Current.CancellationToken)).GetProperty("delivery_status").GetString());
        Assert.Collection(facts,
            fact => Assert.Equal(reserve, Assert.IsType<EmailAddressReserved>(fact).Operation.LogicalId),
            fact => Assert.Equal(challenge, Assert.IsType<EmailChallengeIssued>(fact).Operation.LogicalId),
            fact => Assert.Equal(challenge, Assert.IsType<EmailAddressVerified>(fact).Operation.LogicalId));
        Assert.DoesNotContain(token, string.Join('\n', facts.Select(fact =>
            JsonSerializer.Serialize(fact, fact.GetType(), ComplianceCoreJsonMetadata.Default.Options))), StringComparison.Ordinal);

        async Task<HttpStatusCode> PutTwiceAsync(string route, object body)
        {
            using var first = await client.PutAsJsonAsync(route, body);
            using var retry = await client.PutAsJsonAsync(route, body);
            Assert.Equal(first.StatusCode, retry.StatusCode);
            return first.StatusCode;
        }
    }

    static async Task<List<DomainEvent>> FactsAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory)
    {
        var facts = new List<DomainEvent>();
        try
        {
            await foreach (var record in factory.Services.GetRequiredService<IEventStore>()
                               .ReadAsync(new EmailAddress(Email).Stream, 0))
                facts.Add(record.Event);
        }
        catch (InvalidOperationException)
        {
            // An unknown stream reads as empty.
        }

        return facts;
    }
}
