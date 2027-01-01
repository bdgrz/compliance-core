using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record IndependenceRatificationRecordedContent(Uuid RequestId, long ExpectedSequence, IndependenceRuleRatificationView Ratification);
