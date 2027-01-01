using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Rules;

public sealed record IndependenceServiceRule(string ServiceType,
    IndependenceServiceClassification Classification,
    IndependenceServiceClassification ManagementFunctionsClassification);
