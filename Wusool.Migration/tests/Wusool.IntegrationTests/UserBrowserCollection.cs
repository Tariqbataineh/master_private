namespace Wusool.IntegrationTests;
// Real Chrome/Kestrel cases require exclusive resources: CPU-heavy Identity fixtures
// running concurrently can exhaust the browser login/launch deadlines.
[CollectionDefinition("User Portal browser resources",DisableParallelization=true)]
public sealed class UserBrowserCollection { }
