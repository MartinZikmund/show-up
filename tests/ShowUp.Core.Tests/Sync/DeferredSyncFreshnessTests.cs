using AwesomeAssertions;
using ShowUp.Core.Sync;
using ShowUp.Core.Tests.Tracking;

namespace ShowUp.Core.Tests.Sync;

[TestClass]
public sealed class DeferredSyncFreshnessTests
{
    [TestMethod]
    public void Created_DoesNotResolveUntilAsked()
    {
        int resolved = 0;
        FakeSyncFreshness real = new() { LastPassStartedAt = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero) };

        DeferredSyncFreshness deferred = new(() =>
        {
            resolved++;
            return real;
        });

        resolved.Should().Be(0, "building it mustn't build sync (that closed a dependency cycle)");
        deferred.Applies.Should().BeTrue();
        deferred.LastPassStartedAt.Should().Be(real.LastPassStartedAt);
        resolved.Should().Be(1);
    }
}
