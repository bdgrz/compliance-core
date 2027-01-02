using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Operations.History;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Workforce.Models;
namespace Badger.Tests.Features.AccessReviews.Tests;

sealed class FakeAccessReviewSources : IAccessReviewSources
{
    public IReadOnlyList<PersonView> People { get; set; } = [];
    public Dictionary<Uuid, IReadOnlyList<string>> Statuses { get; } = [];
    public Dictionary<Uuid, ServiceIdentityView> Identities { get; } = [];
    public Uuid? AccessOwner { get; set; }

    /// <summary>Every member linked to the access owner, when a test needs more than one.</summary>
    public IReadOnlyList<Uuid>? AccessOwners { get; set; }

    public ValueTask<Result<IReadOnlyList<PersonView>>> ListPeopleAsync(Uuid tenantId,
        CancellationToken ct = default) =>
        ValueTask.FromResult(Result<IReadOnlyList<PersonView>>.Success(People));

    public ValueTask<Result<IReadOnlyList<string>>> RelationshipStatusesAsync(Uuid tenantId,
        Uuid personId, CancellationToken ct = default) =>
        ValueTask.FromResult(Result<IReadOnlyList<string>>.Success(
            Statuses.GetValueOrDefault(personId) ?? ["active"]));

    public ValueTask<Result<ServiceIdentityView>> GetServiceIdentityAsync(Uuid tenantId,
        Uuid serviceIdentityId, CancellationToken ct = default) =>
        ValueTask.FromResult(Identities.TryGetValue(serviceIdentityId, out var identity)
            ? Result<ServiceIdentityView>.Success(identity)
            : Result<ServiceIdentityView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The service identity was not found.")));

    public ValueTask<Result<IReadOnlyList<Uuid>>> AccessOwnerMembersAsync(Uuid tenantId, Uuid applicationId,
        CancellationToken ct = default) =>
        ValueTask.FromResult(Result<IReadOnlyList<Uuid>>.Success(AccessOwners ?? (AccessOwner is { } owner ? [owner] : [])));
}
