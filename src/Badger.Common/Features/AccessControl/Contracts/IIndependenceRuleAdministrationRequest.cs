using Cntryl.Portia;
using Badger.Features.Exports.Commands;
namespace Badger.Features.AccessControl.Contracts;

/// <summary>Platform-authored draft rules; never client business-record authority or firm ratification.</summary>
public interface IIndependenceRuleAdministrationRequest : IRequestBase;
