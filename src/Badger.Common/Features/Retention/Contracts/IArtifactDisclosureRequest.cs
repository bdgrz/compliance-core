using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Retention.Contracts;

/// <summary>A disclosure mutation bound to one exact evidence artifact.</summary>
public interface IArtifactDisclosureRequest : IClientManagementMutationRequest
{
    Uuid ArtifactId { get; }
}
