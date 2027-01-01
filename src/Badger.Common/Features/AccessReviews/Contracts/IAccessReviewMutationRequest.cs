using Badger.Features.AccessControl.Contracts;
using Badger.Features.Exports.Commands;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessReviews.Contracts;

/// <summary>A client management record mutation, including an assigned reviewer's access decision.</summary>
public interface IAccessReviewMutationRequest : IAccessReviewRequest, IClientManagementMutationRequest;
