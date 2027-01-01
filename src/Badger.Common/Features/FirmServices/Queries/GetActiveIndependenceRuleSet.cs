using Cntryl.Portia;
using Badger.Features.FirmServices.Models;
namespace Badger.Features.FirmServices.Queries;

/// <summary>Reads the highest ratified rule-set version.</summary>
[Discriminator("bdgrz.firm-services.rule-set.active", 1)]
public sealed record GetActiveIndependenceRuleSet() : IRequest<IndependenceRuleSetView>, ICallable;
