using Cntryl.Portia;
namespace Badger.Tests;

[Discriminator("bdgrz.test.authorization.unprotected", 1)]
sealed record UnprotectedCompositionRequest : IRequest;
