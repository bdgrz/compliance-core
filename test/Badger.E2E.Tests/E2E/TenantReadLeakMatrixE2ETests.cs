using Badger.Tests.Testing;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Boundaries.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Authorizers;
using Badger.Features.Work.Commands;
namespace Badger.Tests.E2E;

/// <summary>
///     EN-01 current-surface leak matrix: two real tenants with a shared owner, additional
///     tenant members, and an outsider exercise tenant-owned pages through HTTP and MCP in both
///     host modes.
/// </summary>
[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class TenantReadLeakMatrixE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    static readonly string[] ImportReadPaths =
    [
        "/v1/application-imports/{0}",
        "/v1/application-import-rows?batch_id={0}",
        "/v1/application-import-rows?batch_id={0}&state=preview",
        "/v1/application-import-rows?batch_id={0}&state=missing",
    ];
    static readonly string[] ImportCursorTools =
    [
        "bdgrz.application_import.rows.list",
        "bdgrz.application_import.preview",
        "bdgrz.application_import.missing.preview",
    ];
    static readonly string[] ImportSourceIdsA = ["A-1", "A-2", "A-3"];
    static readonly string[] ImportSourceIdsB = ["B-1"];
    static readonly string[] ImportReadTools =
    [
        "bdgrz.application_import.get",
        "bdgrz.application_import.rows.list",
        "bdgrz.application_import.preview",
        "bdgrz.application_import.missing.preview",
    ];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ShouldScopeRbacListsSearchAndCursorsGivenTwoTenants(bool splitHosts) =>
        RunWithHostsAndServicesAsync(splitHosts, async (owner, outsider, factory, worker) =>
        {
            // Arrange
            var userId = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(owner,
                "read-matrix-owner-" + Guid.NewGuid().ToString("N") + "@example.com"),
                CultureInfo.InvariantCulture);
            await TenantInvitationTestSupport.LoginAsync(outsider,
                "read-matrix-outsider-" + Guid.NewGuid().ToString("N") + "@example.com");
            var tenantA = await CreateTenantAsync(owner, "Read matrix A");
            var tenantB = await CreateTenantAsync(owner, "Read matrix B");
            var scopeA = await SeedRbacAsync(owner, tenantA, userId, "Matrix-A");
            var scopeB = await SeedRbacAsync(owner, tenantB, userId, "Matrix-B");
            var invitedMemberA = await InviteAndAssignTeamMemberAsync(factory, worker,
                splitHosts, owner, tenantA, scopeA.AdministratorsTeamId);
            var invitedMemberB = await InviteAndAssignTeamMemberAsync(factory, worker,
                splitHosts, owner, tenantB, scopeB.AdministratorsTeamId);
            var expectedMemberIdsA = new List<string> { scopeA.MemberId, invitedMemberA.MemberId };
            var expectedMemberIdsB = new List<string> { scopeB.MemberId, invitedMemberB.MemberId };
            var memberPagesByTenant = new Dictionary<Uuid, IReadOnlyList<JsonElement>>();

            // Act and assert: names, cursors, and search results stay in their own realm.
            foreach (var scope in new[] { scopeA, scopeB })
            {
                var teamIds = await ReadTwoHttpPagesAsync(owner.ForTenant(scope.TenantId),
                    "/v1/teams?search=Matrix&limit=1", "team_id");
                var roleIds = await ReadTwoHttpPagesAsync(owner.ForTenant(scope.TenantId),
                    "/v1/roles?search=i&limit=1", "role_id");
                AssertIds(scope.TeamIds, teamIds);
                AssertIds(scope.RoleIds, roleIds);
                Assert.Empty(Ids(await ReadHttpPageAsync(owner.ForTenant(scope.TenantId),
                    $"/v1/teams?search={(scope == scopeA ? "Matrix-B" : "Matrix-A")}"), "team_id"));
                var foreignRoleIds = scope == scopeA ? scopeB.RoleIds : scopeA.RoleIds;
                Assert.Empty(roleIds.Intersect(foreignRoleIds));

                var expectedMemberIds = scope.TenantId == tenantA
                    ? expectedMemberIdsA
                    : expectedMemberIdsB;
                var members = await WaitForPageAsync(owner.ForTenant(scope.TenantId), $"/v1/teams/{scope.AdministratorsTeamId}/members",
                    page => expectedMemberIds.All(id => Ids(page, "member_id").Contains(id)));
                Assert.Contains(scope.MemberId, Ids(members, "member_id"));
                Assert.All(Ids(members, "team_id"),
                    teamId => Assert.Equal(scope.AdministratorsTeamId, teamId));
                Assert.Contains(scope.MemberId, Ids(await ReadHttpPageAsync(owner.ForTenant(scope.TenantId),
                    $"/v1/teams/{scope.AdministratorsTeamId}/members?search={scope.MemberId[..8]}"), "member_id"));
                var memberPages = await ReadAllHttpPagesAsync(owner.ForTenant(scope.TenantId), $"/v1/teams/{scope.AdministratorsTeamId}/members?limit=1");
                Assert.True(memberPages.Count >= 2);
                AssertIds(expectedMemberIds,
                    memberPages.SelectMany(page => Ids(page, "member_id")).ToArray());
                Assert.All(memberPages, page => Assert.Single(Ids(page, "member_id")));
                Assert.All(memberPages.SelectMany(page => Ids(page, "team_id")),
                    teamId => Assert.Equal(scope.AdministratorsTeamId, teamId));
                memberPagesByTenant[scope.TenantId] = memberPages;

                var permissions = await WaitForPageAsync(owner.ForTenant(scope.TenantId),
                    $"/v1/roles/{scope.AdministrationRoleId}/permissions?search=manage",
                    page => Ids(page, "permission").Length >= 2);
                var permissionPages = await ReadAllHttpPagesAsync(owner.ForTenant(scope.TenantId),
                    $"/v1/roles/{scope.AdministrationRoleId}/permissions?search=manage&limit=1");
                AssertIds(Ids(permissions, "permission"),
                    permissionPages.SelectMany(page => Ids(page, "permission")).ToArray());
                Assert.All(permissionPages.SelectMany(page => Ids(page, "role_id")),
                    roleId => Assert.Equal(scope.AdministrationRoleId, roleId));

                var roleTeams = await WaitForPageAsync(owner.ForTenant(scope.TenantId), $"/v1/roles/{scope.AdministrationRoleId}/teams",
                    page => scope.RoleTeamIds.All(id => Ids(page, "team_id").Contains(id)));
                Assert.Contains(scope.AdministratorsTeamId, Ids(roleTeams, "team_id"));
                Assert.All(Ids(roleTeams, "role_id"),
                    roleId => Assert.Equal(scope.AdministrationRoleId, roleId));
                var roleTeamPages = await ReadAllHttpPagesAsync(owner.ForTenant(scope.TenantId),
                    $"/v1/roles/{scope.AdministrationRoleId}/teams?limit=1");
                Assert.True(roleTeamPages.Count >= 2);
                AssertIds(scope.RoleTeamIds,
                    roleTeamPages.SelectMany(page => Ids(page, "team_id")).ToArray());
                Assert.All(roleTeamPages.SelectMany(page => Ids(page, "role_id")),
                    roleId => Assert.Equal(scope.AdministrationRoleId, roleId));
                Assert.Contains(scope.AdministratorsTeamId, Ids(await ReadHttpPageAsync(owner.ForTenant(scope.TenantId),
                    $"/v1/roles/{scope.AdministrationRoleId}/teams?search={scope.AdministratorsTeamId[..8]}"), "team_id"));

                // The team-keyed view of the same assignments lists the team's roles in one read.
                var teamRoles = await WaitForPageAsync(owner.ForTenant(scope.TenantId),
                    $"/v1/teams/{scope.AdministratorsTeamId}/roles",
                    page => Ids(page, "role_id").Contains(scope.AdministrationRoleId));
                Assert.All(Ids(teamRoles, "team_id"),
                    teamId => Assert.Equal(scope.AdministratorsTeamId, teamId));
            }

            var memberCursorA = memberPagesByTenant[tenantA][0].NextCursor();
            Assert.NotNull(memberCursorA);
            using (var foreignMemberCursor = await owner.ForTenant(tenantB).GetAsync($"/v1/teams/{scopeB.AdministratorsTeamId}/members?limit=1&cursor={Uri.EscapeDataString(memberCursorA)}"))
                Assert.Equal(HttpStatusCode.BadRequest, foreignMemberCursor.StatusCode);

            // Foreign parent IDs disclose no edges, even to the member who owns both tenants.
            await AssertEmptyHttpPageAsync(owner.ForTenant(tenantB), $"/v1/teams/{scopeA.AdministratorsTeamId}/members");
            await AssertEmptyHttpPageAsync(owner.ForTenant(tenantB), $"/v1/roles/{scopeA.AdministrationRoleId}/permissions");
            await AssertEmptyHttpPageAsync(owner.ForTenant(tenantB), $"/v1/roles/{scopeA.AdministrationRoleId}/teams");
            var roleTeamCursor = await ReadHttpPageAsync(owner.ForTenant(tenantA),
                $"/v1/roles/{scopeA.AdministrationRoleId}/teams?limit=1");
            var cursorAForRoleTeams = roleTeamCursor.NextCursor();
            Assert.NotNull(cursorAForRoleTeams);
            using (var foreignRoleTeamCursor = await owner.ForTenant(tenantB).GetAsync($"/v1/roles/{scopeB.AdministrationRoleId}/teams?limit=1&cursor={Uri.EscapeDataString(cursorAForRoleTeams)}"))
                Assert.Equal(HttpStatusCode.BadRequest, foreignRoleTeamCursor.StatusCode);

            await using (var mcp = await McpScenario.ConnectAsync(owner,
                             new Uri(owner.BaseAddress!, "/mcp")))
            {
                foreach (var scope in new[] { scopeA, scopeB })
                {
                    AssertIds(scope.TeamIds, await ReadTwoMcpPagesAsync(mcp,
                        "bdgrz.rbac.team.list", scope.TenantId, "team_id", "Matrix"));
                    AssertIds(scope.RoleIds, await ReadTwoMcpPagesAsync(mcp,
                        "bdgrz.rbac.role.list", scope.TenantId, "role_id", "i"));
                    var members = await ReadMcpPageAsync(mcp, "bdgrz.rbac.team-member.list",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = scope.TenantId,
                            ["team_id"] = scope.AdministratorsTeamId,
                            ["search"] = scope.MemberId[..8],
                        });
                    Assert.Contains(scope.MemberId, Ids(members, "member_id"));
                    var memberPages = await ReadAllMcpPagesAsync(mcp,
                        "bdgrz.rbac.team-member.list", new Dictionary<string, object?>
                        {
                            ["tenant_id"] = scope.TenantId,
                            ["team_id"] = scope.AdministratorsTeamId,
                            ["limit"] = 1,
                        });
                    Assert.True(memberPages.Count >= 2);
                    var expectedMemberIds = scope.TenantId == tenantA
                        ? expectedMemberIdsA
                        : expectedMemberIdsB;
                    AssertIds(expectedMemberIds,
                        memberPages.SelectMany(page => Ids(page, "member_id")).ToArray());
                    Assert.All(memberPages, page => Assert.Single(Ids(page, "member_id")));
                    Assert.All(memberPages.SelectMany(page => Ids(page, "team_id")),
                        teamId => Assert.Equal(scope.AdministratorsTeamId, teamId));
                    if (scope.TenantId == tenantA)
                    {
                        var memberCursor = memberPages[0].NextCursor();
                        Assert.NotNull(memberCursor);
                        _ = await mcp.When("bdgrz.rbac.team-member.list",
                            new Dictionary<string, object?>
                            {
                                ["tenant_id"] = tenantB.ToString(),
                                ["team_id"] = scopeB.AdministratorsTeamId,
                                ["limit"] = 1,
                                ["cursor"] = memberCursor,
                            }).ExpectFailure("Validation");
                    }
                    var permissionInput = new Dictionary<string, object?>
                    {
                        ["tenant_id"] = scope.TenantId,
                        ["role_id"] = scope.AdministrationRoleId,
                        ["search"] = "manage",
                        ["limit"] = 1,
                    };
                    var permissionPages = await ReadAllMcpPagesAsync(mcp,
                        "bdgrz.rbac.role-permission.list", permissionInput);
                    Assert.True(permissionPages.Count >= 2);
                    Assert.All(permissionPages.SelectMany(page => Ids(page, "role_id")),
                        roleId => Assert.Equal(scope.AdministrationRoleId, roleId));
                    var roleTeams = await ReadMcpPageAsync(mcp, "bdgrz.rbac.role-team.list",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = scope.TenantId,
                            ["role_id"] = scope.AdministrationRoleId,
                            ["search"] = scope.AdministratorsTeamId[..8],
                        });
                    Assert.Contains(scope.AdministratorsTeamId, Ids(roleTeams, "team_id"));
                    var roleTeamPages = await ReadAllMcpPagesAsync(mcp,
                        "bdgrz.rbac.role-team.list", new Dictionary<string, object?>
                        {
                            ["tenant_id"] = scope.TenantId,
                            ["role_id"] = scope.AdministrationRoleId,
                            ["limit"] = 1,
                        });
                    Assert.True(roleTeamPages.Count >= 2);
                    AssertIds(scope.RoleTeamIds,
                        roleTeamPages.SelectMany(page => Ids(page, "team_id")).ToArray());
                    Assert.All(roleTeamPages.SelectMany(page => Ids(page, "role_id")),
                        roleId => Assert.Equal(scope.AdministrationRoleId, roleId));
                    if (scope == scopeA)
                        _ = await mcp.When("bdgrz.rbac.role-team.list",
                            new Dictionary<string, object?>
                            {
                                ["tenant_id"] = scopeB.TenantId.ToString(),
                                ["role_id"] = scopeB.AdministrationRoleId,
                                ["limit"] = 1,
                                ["cursor"] = roleTeamPages[0].NextCursor(),
                            }).ExpectFailure("Validation");
                }
                foreach (var (tool, parentKey, parentId) in new[]
                         {
                             ("bdgrz.rbac.team-member.list", "team_id", scopeA.AdministratorsTeamId),
                             ("bdgrz.rbac.role-permission.list", "role_id", scopeA.AdministrationRoleId),
                             ("bdgrz.rbac.role-team.list", "role_id", scopeA.AdministrationRoleId),
                             ("bdgrz.rbac.team-role.list", "team_id", scopeA.AdministratorsTeamId),
                         })
                {
                    var foreign = await ReadMcpPageAsync(mcp, tool, new Dictionary<string, object?>
                    {
                        ["tenant_id"] = tenantB.ToString(),
                        [parentKey] = parentId,
                    });
                    Assert.Empty(foreign.GetProperty("items").EnumerateArray());
                }
            }

            // An unrelated authenticated user gets the same denial for every RBAC list family.
            foreach (var path in new[]
                     {
                         "/v1/teams",
                         "/v1/roles",
                         $"/v1/teams/{scopeA.AdministratorsTeamId}/members",
                         $"/v1/roles/{scopeA.AdministrationRoleId}/permissions",
                         $"/v1/roles/{scopeA.AdministrationRoleId}/teams",
                         $"/v1/teams/{scopeA.AdministratorsTeamId}/roles",
                     })
            {
                using var denied = await outsider.ForTenant(tenantA).GetAsync(path);
                Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
            }
            await using var outsiderMcp = await McpScenario.ConnectAsync(outsider,
                new Uri(outsider.BaseAddress!, "/mcp"));
            foreach (var (tool, parentKey, parentId) in new[]
                     {
                         ("bdgrz.rbac.team.list", "", ""),
                         ("bdgrz.rbac.role.list", "", ""),
                         ("bdgrz.rbac.team-member.list", "team_id", scopeA.AdministratorsTeamId),
                         ("bdgrz.rbac.role-permission.list", "role_id", scopeA.AdministrationRoleId),
                         ("bdgrz.rbac.role-team.list", "role_id", scopeA.AdministrationRoleId),
                         ("bdgrz.rbac.team-role.list", "team_id", scopeA.AdministratorsTeamId),
                     })
            {
                var input = new Dictionary<string, object?> { ["tenant_id"] = tenantA.ToString() };
                if (parentKey.Length > 0)
                    input[parentKey] = parentId;
                _ = await outsiderMcp.When(tool, input).ExpectFailure("NotFound");
            }

            // A suspended member's open work remains visible only to an administrator of
            // the owning tenant, including when the API and worker run independently.
            var boundaryId = Uuid.CreateVersion4();
            var versionId = Uuid.CreateVersion5(boundaryId, "draft-1");
            var boundary = new BoundaryRules(tenantA, boundaryId);
            Assert.True(boundary.Create(Uuid.CreateVersion4(), versionId,
                new BoundaryContent("Member work", "readiness", ["security"], []),
                userId, "Administrator", DateTimeOffset.UtcNow).IsSuccess);
            using (var scope = factory.Services.CreateScope())
                await BoundarySeeds.AppendAsync(scope.ServiceProvider.GetRequiredService<IAggregateReader>(),
                    scope.ServiceProvider.GetRequiredService<IAggregateWriter>(),
                    scope.ServiceProvider.GetRequiredService<IImmutableContentStore>(), boundary);
            using (var assigned = await owner.ForTenant(tenantA).PutAsJsonAsync($"/v1/responsibilities/{Guid.NewGuid()}", new
            {
                member_user_id = invitedMemberA.UserId,
                type = "control_owner",
                record_type = "boundary",
                record_id = boundaryId,
                version_id = versionId,
                scope_revision = 1,
                effective_from = DateTimeOffset.UtcNow.AddMinutes(-1),
                effective_until = (DateTimeOffset?)null,
                separation_of_duties_waiver_ids = Array.Empty<string>(),
            }))
                Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);

            var openWork = await MemberResponsibilityReadiness.WaitForAsync(
                worker?.Services ?? factory.Services, owner.ForTenant(tenantA),
                tenantA, boundaryId, versionId,
                Uuid.Parse(invitedMemberA.MemberId, CultureInfo.InvariantCulture), $"/v1/members/{invitedMemberA.UserId}/responsibilities");
            Assert.Equal(tenantA.ToString(), openWork[0].GetProperty("tenant_id").GetString());
            using (var foreignMember = await owner.ForTenant(tenantB).GetAsync($"/v1/members/{invitedMemberA.UserId}"))
                Assert.Equal(HttpStatusCode.NotFound, foreignMember.StatusCode);
            using (var foreignWork = await owner.ForTenant(tenantB).GetAsync($"/v1/members/{invitedMemberA.UserId}/responsibilities"))
            {
                Assert.Equal(HttpStatusCode.OK, foreignWork.StatusCode);
                Assert.Empty((await ReadJsonAsync(foreignWork)).EnumerateArray());
            }

            using (var suspended = await MembershipRequests.SuspendAsync(worker?.Services ?? factory.Services, owner,
                       tenantA, Uuid.Parse(invitedMemberA.UserId, CultureInfo.InvariantCulture), "Reassign open work."))
                Assert.Equal(HttpStatusCode.OK, suspended.StatusCode);
            var suspendedMember = await WaitForJsonAsync(owner.ForTenant(tenantA),
                $"/v1/members/{invitedMemberA.UserId}",
                result => result.GetProperty("is_suspended").GetBoolean());
            Assert.True(suspendedMember.GetProperty("is_suspended").GetBoolean());
            using (var orphaned = await owner.ForTenant(tenantA).GetAsync($"/v1/members/{invitedMemberA.UserId}/responsibilities"))
            {
                Assert.Equal(HttpStatusCode.OK, orphaned.StatusCode);
                var work = await ReadJsonAsync(orphaned);
                Assert.Equal(openWork[0].GetProperty("assignment_id").GetString(),
                    Assert.Single(work.EnumerateArray()).GetProperty("assignment_id").GetString());
            }
            using (var outsiderRead = await outsider.ForTenant(tenantA).GetAsync($"/v1/members/{invitedMemberA.UserId}/responsibilities"))
                Assert.Equal(HttpStatusCode.NotFound, outsiderRead.StatusCode);
            using (var outsiderMember = await outsider.ForTenant(tenantA).GetAsync($"/v1/members/{invitedMemberA.UserId}"))
                Assert.Equal(HttpStatusCode.NotFound, outsiderMember.StatusCode);
            await using (var mcp = await McpScenario.ConnectAsync(owner,
                             new Uri(owner.BaseAddress!, "/mcp")))
            {
                _ = await mcp.When("bdgrz.member.responsibilities.list",
                    new Dictionary<string, object?>
                    {
                        ["tenant_id"] = tenantA.ToString(),
                        ["user_id"] = invitedMemberA.UserId,
                    }).ExpectSuccess();
                _ = await mcp.When("bdgrz.tenant.member.get", new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantA.ToString(),
                    ["user_id"] = invitedMemberA.UserId,
                }).ExpectSuccess();
            }
            _ = await outsiderMcp.When("bdgrz.member.responsibilities.list",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantA.ToString(),
                    ["user_id"] = invitedMemberA.UserId,
                }).ExpectFailure("NotFound");
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ShouldScopeImportCountsRowsAndPreviewGivenTwoTenants(bool splitHosts) =>
        RunWithHostsAsync(splitHosts, async (owner, outsider) =>
        {
            // Arrange
            await TenantInvitationTestSupport.LoginAsync(owner,
                "import-matrix-owner-" + Guid.NewGuid().ToString("N") + "@example.com");
            await TenantInvitationTestSupport.LoginAsync(outsider,
                "import-matrix-outsider-" + Guid.NewGuid().ToString("N") + "@example.com");
            var tenantA = await CreateTenantAsync(owner, "Import matrix A");
            var tenantB = await CreateTenantAsync(owner, "Import matrix B");
            var batchA = await StageImportAsync(owner.ForTenant(tenantA), "A",
                [ImportRow("A-1", "A one"), ImportRow("A-2", "A two"),
                    ImportRow("A-3", " ")]);
            var batchB = await StageImportAsync(owner.ForTenant(tenantB), "B",
                [ImportRow("B-1", "B one")]);
            var projectedA = await WaitForJsonAsync(owner.ForTenant(tenantA), $"/v1/application-imports/{batchA}",
                document => document.GetProperty("row_count").GetInt32() == 3);
            var projectedB = await WaitForJsonAsync(owner.ForTenant(tenantB), $"/v1/application-imports/{batchB}",
                document => document.GetProperty("row_count").GetInt32() == 1);

            // Act and assert: the batch's counters are tenant-local.
            AssertImportCounts(projectedA, tenantA, batchA, rowCount: 3, invalidCount: 1);
            AssertImportCounts(projectedB, tenantB, batchB, rowCount: 1, invalidCount: 0);
            var httpRowsA = await ReadAllHttpPagesAsync(owner.ForTenant(tenantA), $"/v1/application-import-rows?batch_id={batchA}&limit=1");
            var cursorA = httpRowsA[0].NextCursor();
            Assert.NotNull(cursorA);
            AssertIds(["A-1", "A-2", "A-3"],
                httpRowsA.SelectMany(page => Ids(page, "source_record_id")).ToArray());
            Assert.All(httpRowsA, page => Assert.True(
                Ids(page, "source_record_id").Length <= 1));
            Assert.All(httpRowsA.SelectMany(page => page.GetProperty("items").EnumerateArray()),
                row =>
                {
                    Assert.Equal(tenantA.ToString(), row.GetProperty("tenant_id").GetString());
                    Assert.Equal(batchA, row.GetProperty("batch_id").GetString());
                });
            var rowsB = await ReadHttpPageAsync(owner.ForTenant(tenantB), $"/v1/application-import-rows?batch_id={batchB}");
            Assert.Equal("B-1", Assert.Single(Ids(rowsB, "source_record_id")));
            Assert.Null(rowsB.NextCursor());
            var previewPagesA = await ReadAllHttpPagesAsync(owner.ForTenant(tenantA),
                $"/v1/application-import-rows?batch_id={batchA}&state=preview&limit=1");
            var previewB = await ReadHttpPageAsync(owner.ForTenant(tenantB),
                $"/v1/application-import-rows?batch_id={batchB}&state=preview");
            AssertIds(ImportSourceIdsA, previewPagesA
                .SelectMany(page => Ids(page, "source_record_id")).ToArray());
            Assert.All(previewPagesA, page => Assert.True(
                Ids(page, "source_record_id").Length <= 1));
            Assert.All(previewPagesA.SelectMany(page => page.GetProperty("items").EnumerateArray()),
                row => Assert.Equal(tenantA.ToString(), row.GetProperty("tenant_id").GetString()));
            Assert.Equal("B-1", Assert.Single(Ids(previewB, "source_record_id")));

            foreach (var path in ImportReadPaths)
            {
                using var cross = await owner.ForTenant(tenantB).GetAsync(path.Replace("{0}", batchA, StringComparison.Ordinal));
                using var absent = await owner.ForTenant(tenantB).GetAsync(path.Replace("{0}", Guid.NewGuid().ToString(), StringComparison.Ordinal));
                using var outsiderRead = await outsider.ForTenant(tenantA).GetAsync(path.Replace("{0}", batchA, StringComparison.Ordinal));
                Assert.Equal(HttpStatusCode.NotFound, cross.StatusCode);
                Assert.Equal(cross.StatusCode, absent.StatusCode);
                Assert.Equal(cross.StatusCode, outsiderRead.StatusCode);
            }
            using (var foreignCursor = await owner.ForTenant(tenantB).GetAsync($"/v1/application-import-rows?batch_id={batchB}&limit=1&cursor={Uri.EscapeDataString(cursorA)}"))
                Assert.Equal(HttpStatusCode.BadRequest, foreignCursor.StatusCode);
            var previewCursorA = previewPagesA[0].NextCursor();
            Assert.NotNull(previewCursorA);
            using (var foreignPreviewCursor = await owner.ForTenant(tenantB).GetAsync($"/v1/application-import-rows?batch_id={batchB}&state=preview&limit=1&cursor={Uri.EscapeDataString(previewCursorA)}"))
                Assert.Equal(HttpStatusCode.BadRequest, foreignPreviewCursor.StatusCode);

            await using (var mcp = await McpScenario.ConnectAsync(owner,
                             new Uri(owner.BaseAddress!, "/mcp")))
            {
                foreach (var (tenant, batch, rows) in new[]
                         {
                             (tenantA, batchA, 3),
                             (tenantB, batchB, 1),
                         })
                {
                    var input = new Dictionary<string, object?>
                    {
                        ["tenant_id"] = tenant.ToString(),
                        ["batch_id"] = batch,
                    };
                    var view = await ReadMcpResultAsync(mcp, "bdgrz.application_import.get", input);
                    AssertImportCounts(view, tenant, batch, rows, rows == 3 ? 1 : 0);
                    var rowPages = await ReadAllMcpPagesAsync(mcp,
                        "bdgrz.application_import.rows.list",
                        new Dictionary<string, object?>(input) { ["limit"] = 1 });
                    var previewPages = await ReadAllMcpPagesAsync(mcp,
                        "bdgrz.application_import.preview",
                        new Dictionary<string, object?>(input) { ["limit"] = 1 });
                    var expectedIds = tenant == tenantA ? ImportSourceIdsA : ImportSourceIdsB;
                    AssertIds(expectedIds,
                        rowPages.SelectMany(page => Ids(page, "source_record_id")).ToArray());
                    AssertIds(expectedIds,
                        previewPages.SelectMany(page => Ids(page, "source_record_id")).ToArray());
                    Assert.All(rowPages, page => Assert.True(
                        Ids(page, "source_record_id").Length <= 1));
                    Assert.All(previewPages, page => Assert.True(
                        Ids(page, "source_record_id").Length <= 1));
                    Assert.All(rowPages.SelectMany(page => Ids(page, "tenant_id")),
                        id => Assert.Equal(tenant.ToString(), id));
                    Assert.All(previewPages.SelectMany(page => Ids(page, "tenant_id")),
                        id => Assert.Equal(tenant.ToString(), id));
                }
                foreach (var tool in ImportCursorTools)
                {
                    var firstPage = await ReadMcpPageAsync(mcp, tool,
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = tenantA.ToString(),
                            ["batch_id"] = batchA,
                            ["limit"] = 1,
                        });
                    var cursor = firstPage.NextCursor();
                    Assert.NotNull(cursor);
                    _ = await mcp.When(tool, new Dictionary<string, object?>
                    {
                        ["tenant_id"] = tenantB.ToString(),
                        ["batch_id"] = batchB,
                        ["limit"] = 1,
                        ["cursor"] = cursor,
                    }).ExpectFailure("Validation");
                }
                foreach (var tool in ImportReadTools)
                    _ = await mcp.When(tool, new Dictionary<string, object?>
                    {
                        ["tenant_id"] = tenantB.ToString(),
                        ["batch_id"] = batchA,
                    }).ExpectFailure("NotFound");
            }
            await using var outsiderMcp = await McpScenario.ConnectAsync(outsider,
                new Uri(outsider.BaseAddress!, "/mcp"));
            foreach (var tool in ImportReadTools)
                _ = await outsiderMcp.When(tool, new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantA.ToString(),
                    ["batch_id"] = batchA,
                }).ExpectFailure("NotFound");
        });

    Task RunWithHostsAsync(bool splitHosts, Func<HttpClient, HttpClient, Task> exercise) =>
        RunWithHostsAndServicesAsync(splitHosts,
            (owner, outsider, _, _) => exercise(owner, outsider));

    async Task RunWithHostsAndServicesAsync(bool splitHosts,
        Func<HttpClient, HttpClient, WebApplicationFactory<Program>, IHost?, Task> exercise)
    {
        var applicationName = "compliance-read-matrix-" + Guid.NewGuid().ToString("N");
        IHost? worker = null;
        if (splitHosts)
        {
            var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
            {
                EnvironmentName = "Development",
            });
            builder.Configuration["Fitz:Endpoint"] = broker.WebSocketEndpoint;
            builder.Configuration["Fitz:ApplicationName"] = applicationName;
            builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
            builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true)
                .AddWorkers();
            worker = builder.Build();
            await worker.StartAsync();
        }
        try
        {
            await using var factory = E2EAppFactory.Create(broker, applicationName);
            var previousMode = TestHostMode.Current;
            HttpClient owner;
            HttpClient outsider;
            try
            {
                TestHostMode.Set(splitHosts ? "api" : "in-process");
                owner = factory.CreateClient();
                outsider = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(previousMode);
            }
            using (owner)
            using (outsider)
                await exercise(owner, outsider, factory, worker);
        }
        finally
        {
            if (worker is not null)
            {
                await worker.StopAsync();
                worker.Dispose();
            }
        }
    }

    static async Task<TenantRbacScope> SeedRbacAsync(HttpClient owner, Uuid tenantId,
        Uuid userId, string namePrefix)
    {
        var administratorsTeam = BuiltInRbac.AdministratorsTeamId(tenantId).ToString();
        var administrationRole = BuiltInRbac.TenantAdministrationRoleId(tenantId).ToString();
        _ = await WaitForPageAsync(owner.ForTenant(tenantId), "/v1/teams",
            page => Ids(page, "team_id").Contains(administratorsTeam));
        var teamIds = new[] { Uuid.CreateVersion4().ToString(), Uuid.CreateVersion4().ToString() };
        var roleIds = new[]
        {
            BuiltInRbac.TenantAdministrationRoleId(tenantId).ToString(),
            BuiltInRbac.ComplianceManagementRoleId(tenantId).ToString(),
            BuiltInRbac.ComplianceParticipationRoleId(tenantId).ToString(),
            BuiltInRbac.ViewerRoleId(tenantId).ToString(),
        };
        for (var index = 0; index < 2; index++)
        {
            await PutUntilOkAsync(owner.ForTenant(tenantId), $"/v1/teams/{teamIds[index]}",
                new { name = namePrefix + "-team-" + index });
            await PutUntilOkAsync(owner.ForTenant(tenantId),
                $"/v1/teams/{teamIds[index]}/role-assignments/{administrationRole}", new { expected_revision = 0 });
        }
        _ = await WaitForPageAsync(owner.ForTenant(tenantId), "/v1/teams?search=Matrix",
            page => Ids(page, "team_id").Length == 2);
        _ = await WaitForPageAsync(owner.ForTenant(tenantId), "/v1/roles?search=i",
            page => roleIds.All(id => Ids(page, "role_id").Contains(id)));
        return new TenantRbacScope(tenantId, teamIds, roleIds,
            administratorsTeam, administrationRole, RbacIds.Member(tenantId, userId).ToString(),
            new[] { administratorsTeam }.Concat(teamIds).OrderBy(id => id, StringComparer.Ordinal)
                .ToArray());
    }

    static async Task<Uuid> CreateTenantAsync(HttpClient owner, string name)
    {
        using var response = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name,
            slug = "read-matrix-" + Guid.NewGuid().ToString("N")[..12],
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return Uuid.Parse((await ReadJsonAsync(response)).GetProperty("tenant_id").GetString()!,
            CultureInfo.InvariantCulture);
    }

    static async Task<string> StageImportAsync(TenantHttpClient owner, string sourceNamespace,
        object[] rows)
    {
        var body = new
        {
            submission_id = Guid.NewGuid(),
            source_key = "matrix",
            source_namespace = sourceNamespace,
            coverage = "partial",
            rows,
        };
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.PutAsJsonAsync($"/v1/application-imports/{body.submission_id}", body);
            if (response.StatusCode == HttpStatusCode.OK)
                return (await ReadJsonAsync(response)).GetProperty("batch_id").GetString()!;
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("Import staging remained unauthorized after tenant bootstrap.");
    }

    static object ImportRow(string sourceId, string name) => new
    {
        source_record_id = sourceId,
        name,
        purpose = "Leak matrix",
        owner_reference = (string?)null,
    };

    static async Task PutUntilOkAsync(TenantHttpClient client, string path, object body)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.PutAsJsonAsync(path, body);
            if (response.StatusCode == HttpStatusCode.OK)
                return;
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("RBAC management remained unauthorized after tenant bootstrap.");
    }

    static async Task<(string MemberId, string UserId)> InviteAndAssignTeamMemberAsync(
        WebApplicationFactory<Program> factory, IHost? worker, bool splitHosts,
        HttpClient owner, Uuid tenantId, string teamId)
    {
        var email = "read-matrix-member-" + Guid.NewGuid().ToString("N") + "@example.com";
        var invitationId = Uuid.CreateVersion4();
        using (var invitation = await owner.ForTenant(tenantId).PutAsJsonAsync(
                   $"/v1/invitations/{invitationId}", new
                   {
                       email_address = email,
                       affiliation = "client_personnel",
                       administrator = false,
                   }))
            Assert.Equal(HttpStatusCode.OK, invitation.StatusCode);

        using var member = CreateClient(factory, splitHosts);
        var userId = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(member, email),
            CultureInfo.InvariantCulture);
        var services = worker?.Services ?? factory.Services;
        var delivery = services.GetRequiredService<MockTenantInvitationDelivery>();
        string? token = null;
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline &&
               !delivery.TryGetLatest(tenantId, email, out token))
            await Task.Delay(250);
        Assert.NotNull(token);

        await TenantInvitationTestSupport.VerifyEmailAsync(factory, member, userId.ToString(), email,
            services.GetRequiredService<MockEmailChallengeDelivery>());
        using (var accepted = await member.ForTenant(tenantId).PutAsJsonAsync(
                   $"/v1/invitations/{invitationId}/acceptance", new
                   {
                       email_address = email,
                       token,
                   }))
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);

        var memberId = RbacIds.Member(tenantId, userId).ToString();
        var episodeId = Uuid.Empty;
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (episodeId == Uuid.Empty && DateTimeOffset.UtcNow < deadline)
        {
            await using var scope = services.CreateAsyncScope();
            var registered = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
                .HydrateAsync(Member.ForVerification(tenantId, Uuid.Parse(memberId, CultureInfo.InvariantCulture)));
            if (registered.IsRegistered)
                episodeId = registered.MembershipEpisodeId;
            else
                await Task.Delay(250);
        }
        Assert.NotEqual(Uuid.Empty, episodeId);
        await PutUntilOkAsync(owner.ForTenant(tenantId), $"/v1/teams/{teamId}/members/{memberId}", new
        {
            member_episode_id = episodeId,
            expected_assignment_revision = 0,
            expected_assignment_generation = 0,
        });
        return (memberId, userId.ToString());
    }

    static HttpClient CreateClient(WebApplicationFactory<Program> factory, bool splitHosts)
    {
        var previousMode = TestHostMode.Current;
        try
        {
            TestHostMode.Set(splitHosts ? "api" : "in-process");
            return factory.CreateClient();
        }
        finally
        {
            TestHostMode.Set(previousMode);
        }
    }

    static async Task<JsonElement> WaitForPageAsync(TenantHttpClient client, string path,
        Func<JsonElement, bool> ready) => await WaitForJsonAsync(client, path, ready);

    static async Task<JsonElement> WaitForJsonAsync(TenantHttpClient client, string path,
        Func<JsonElement, bool> ready)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var document = await ReadJsonAsync(response);
                if (ready(document))
                    return document;
            }
            else
                Assert.True(response.StatusCode is HttpStatusCode.NotFound or
                    HttpStatusCode.Forbidden or HttpStatusCode.Conflict,
                    await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("The tenant read projection did not reach the expected state: " + path);
    }

    static async Task<JsonElement> ReadHttpPageAsync(TenantHttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadJsonAsync(response);
    }

    static async Task AssertEmptyHttpPageAsync(TenantHttpClient client, string path) =>
        Assert.Empty((await ReadHttpPageAsync(client, path)).GetProperty("items").EnumerateArray());

    static async Task<IReadOnlyList<string>> ReadTwoHttpPagesAsync(TenantHttpClient client, string firstPath,
        string property)
    {
        var pages = await ReadAllHttpPagesAsync(client, firstPath);
        Assert.True(pages.Count >= 2);
        Assert.All(pages, page => Assert.True(Ids(page, property).Length <= 1));
        return pages.SelectMany(page => Ids(page, property)).ToArray();
    }

    static async Task<IReadOnlyList<string>> ReadTwoMcpPagesAsync(McpScenario mcp, string tool,
        Uuid tenantId, string property, string search)
    {
        var input = new Dictionary<string, object?>
        {
            ["tenant_id"] = tenantId.ToString(),
            ["search"] = search,
            ["limit"] = 1,
        };
        var pages = await ReadAllMcpPagesAsync(mcp, tool, input);
        Assert.True(pages.Count >= 2);
        Assert.All(pages, page => Assert.True(Ids(page, property).Length <= 1));
        return pages.SelectMany(page => Ids(page, property)).ToArray();
    }

    static async Task<IReadOnlyList<JsonElement>> ReadAllHttpPagesAsync(TenantHttpClient client,
        string firstPath)
    {
        var pages = new List<JsonElement>();
        string? cursor = null;
        do
        {
            var path = firstPath + (cursor is null ? string.Empty :
                "&cursor=" + Uri.EscapeDataString(cursor));
            var page = await ReadHttpPageAsync(client, path);
            pages.Add(page);
            Assert.True(pages.Count <= 50, "The permission cursor did not terminate.");
            cursor = page.NextCursor();
        } while (cursor is not null);
        return pages;
    }

    static async Task<IReadOnlyList<JsonElement>> ReadAllMcpPagesAsync(McpScenario mcp,
        string tool, Dictionary<string, object?> input)
    {
        var pages = new List<JsonElement>();
        string? cursor = null;
        do
        {
            if (cursor is not null)
                input["cursor"] = cursor;
            var page = await ReadMcpPageAsync(mcp, tool, input);
            pages.Add(page);
            Assert.True(pages.Count <= 50, "The permission cursor did not terminate.");
            cursor = page.NextCursor();
        } while (cursor is not null);
        return pages;
    }

    static async Task<JsonElement> ReadMcpPageAsync(McpScenario mcp, string tool,
        Dictionary<string, object?> input) => await ReadMcpResultAsync(mcp, tool, input);

    static async Task<JsonElement> ReadMcpResultAsync(McpScenario mcp, string tool,
        Dictionary<string, object?> input)
    {
        var call = await mcp.When(tool, input).ExpectSuccess();
        return Assert.IsType<JsonElement>(call.StructuredJson).GetProperty("result");
    }

    static string[] Ids(JsonElement page, string property) =>
        page.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty(property).GetString()!).ToArray();

    static void AssertIds(IReadOnlyList<string> expected, IReadOnlyList<string> actual) =>
        Assert.Equal(expected.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));

    static void AssertImportCounts(JsonElement view, Uuid tenantId, string batchId,
        int rowCount, int invalidCount)
    {
        Assert.Equal(tenantId.ToString(), view.GetProperty("tenant_id").GetString());
        Assert.Equal(batchId, view.GetProperty("batch_id").GetString());
        Assert.Equal(rowCount, view.GetProperty("row_count").GetInt32());
        Assert.Equal(invalidCount, view.GetProperty("invalid_count").GetInt32());
    }

    static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        (await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync())).RootElement.Clone();

    sealed record TenantRbacScope(Uuid TenantId, IReadOnlyList<string> TeamIds,
        IReadOnlyList<string> RoleIds, string AdministratorsTeamId, string AdministrationRoleId,
        string MemberId, IReadOnlyList<string> RoleTeamIds);
}
