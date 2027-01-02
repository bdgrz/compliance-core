using Badger.Features.AccessControl.Services;
using System.Net.Http.Json;
using Badger.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.E2E;

/// <summary>Sends membership changes with the member episode and revision that the member owner currently holds.</summary>
static class MembershipRequests
{
    /// <summary>Assigns a member to a team once the member is registered.</summary>
    public static async Task<HttpResponseMessage> AssignTeamMemberAsync(IServiceProvider services,
        HttpClient administrator, Uuid tenantId, Uuid teamId, Uuid memberId)
    {
        var member = await WaitForRegistrationAsync(services, tenantId, memberId);
        var assignment = await ReadAssignmentAsync(services, tenantId, teamId, memberId);
        return await administrator.ForTenant(tenantId).PutAsJsonAsync($"/v1/teams/{teamId}/members/{memberId}", new
        {
            member_episode_id = member.EpisodeId,
            expected_assignment_revision = assignment.Revision,
            expected_assignment_generation = assignment.Generation,
        });
    }

    public static async Task<HttpResponseMessage> RemoveTeamMemberAsync(IServiceProvider services,
        HttpClient administrator, Uuid tenantId, Uuid teamId, Uuid memberId)
    {
        var member = await ReadAsync(services, tenantId, memberId);
        var assignment = await ReadAssignmentAsync(services, tenantId, teamId, memberId);
        return await administrator.ForTenant(tenantId).DeleteAsync($"/v1/teams/{teamId}/members/{memberId}" +
            $"?member_episode_id={member.EpisodeId}&expected_assignment_revision={assignment.Revision}" +
            $"&expected_assignment_generation={assignment.Generation}");
    }

    public static async Task<HttpResponseMessage> SuspendAsync(IServiceProvider services, HttpClient administrator,
        Uuid tenantId, Uuid userId, string reason)
    {
        var member = await ReadAsync(services, tenantId, RbacIds.Member(tenantId, userId));
        return await administrator.ForTenant(tenantId).PutAsJsonAsync(
            $"/v1/members/{userId}/suspensions/{Uuid.CreateVersion4()}", new
            {
                reason,
                member_episode_id = member.EpisodeId,
                expected_member_revision = member.Revision,
            });
    }

    public static async Task<HttpResponseMessage> ReinstateAsync(IServiceProvider services, HttpClient administrator,
        Uuid tenantId, Uuid userId)
    {
        var member = await ReadAsync(services, tenantId, RbacIds.Member(tenantId, userId));
        return await administrator.ForTenant(tenantId).PutAsJsonAsync(
            $"/v1/members/by-user/{userId}/reinstatements/{Uuid.CreateVersion4()}", new
            {
                member_episode_id = member.EpisodeId,
                expected_member_revision = member.Revision,
            });
    }

    public static async Task<(Uuid EpisodeId, long Revision)> ReadAsync(IServiceProvider services, Uuid tenantId,
        Uuid memberId)
    {
        await using var scope = services.CreateAsyncScope();
        var member = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(Member.ForVerification(tenantId, memberId), CancellationToken.None);
        return (member.MembershipEpisodeId, (long)member.Version);
    }

    /// <summary>Reads the revision and generation that the assignment owner expects from the next change.</summary>
    public static async Task<(long Revision, long Generation)> ReadAssignmentAsync(IServiceProvider services,
        Uuid tenantId, Uuid teamId, Uuid memberId)
    {
        await using var scope = services.CreateAsyncScope();
        var assignment = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new TeamMember(tenantId, teamId, memberId), CancellationToken.None);
        return ((long)assignment.AssignmentRevision, (long)assignment.AssignmentGeneration);
    }

    // Accepting an invitation registers the member in a reaction, after the response.
    static async Task<(Uuid EpisodeId, long Revision)> WaitForRegistrationAsync(IServiceProvider services,
        Uuid tenantId, Uuid memberId)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var member = await ReadAsync(services, tenantId, memberId);
            if (member.EpisodeId != Uuid.Empty)
                return member;
            await Task.Delay(250);
        }
        throw new TimeoutException($"Member {memberId} in tenant {tenantId} was not registered.");
    }
}
