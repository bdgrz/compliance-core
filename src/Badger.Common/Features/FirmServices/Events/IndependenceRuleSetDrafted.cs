using Cntryl.Portia;
using Badger.Features.FirmServices.Models;
namespace Badger.Features.FirmServices.Events;

/// <summary>A retained independence rule version decision.</summary>
[Discriminator("bdgrz.firm-services.rule-set.drafted", 1)]
public sealed record IndependenceRuleSetDrafted(long Version, long Revision, IndependenceRuleSetTerms Terms, FirmServiceReceipt Receipt) : DomainEvent;
