using BoplMorePlayers.Network;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class ModPresenceTests
    {
        [Fact]
        public void WaitsTheGracePeriodBeforeDecidingSomeoneHasNoMod()
        {
            Assert.False(ModPresence.IsMissingMod(connectedSince: 100f, lastHelloAt: null, now: 119.9f));
            Assert.True(ModPresence.IsMissingMod(connectedSince: 100f, lastHelloAt: null, now: 120f));
        }

        [Fact]
        public void HelloDuringThisConnectionMeansTheyHaveTheMod()
        {
            Assert.False(ModPresence.IsMissingMod(connectedSince: 100f, lastHelloAt: 101f, now: 500f));
        }

        [Fact]
        public void HelloSlightlyBeforeTheConnectionWasSeenStillCounts()
        {
            Assert.False(ModPresence.IsMissingMod(connectedSince: 100f, lastHelloAt: 95f, now: 500f));
        }

        [Fact]
        public void HelloFromAnOldConnectionDoesNotCount()
        {
            Assert.True(ModPresence.IsMissingMod(connectedSince: 1000f, lastHelloAt: 100f, now: 1030f));
        }
    }
}
