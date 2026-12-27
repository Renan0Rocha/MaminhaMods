using System.Linq;
using BoplMorePlayers.Match;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class ChecksumLedgerTests
    {
        private const ulong Friend = 76561198000000002UL;
        private const ulong OtherFriend = 76561198000000005UL;

        [Fact]
        public void ComparesWhenLocalArrivesFirst()
        {
            var ledger = new ChecksumLedger(capacity: 8);
            ledger.BeginRound(seed: 42);

            Assert.Empty(ledger.AddLocal(tick: 60, checksum: 0xAAAA));
            ChecksumComparison? comparison = ledger.AddRemote(Friend, seed: 42, tick: 60, checksum: 0xAAAA);

            Assert.True(comparison.HasValue);
            Assert.True(comparison.Value.Matches);
            Assert.Equal(1, ledger.Tallies[Friend].Comparisons);
            Assert.Equal(0, ledger.Tallies[Friend].Mismatches);
        }

        [Fact]
        public void ComparesWhenRemoteArrivesFirst()
        {
            var ledger = new ChecksumLedger(capacity: 8);
            ledger.BeginRound(seed: 42);

            Assert.Null(ledger.AddRemote(Friend, seed: 42, tick: 120, checksum: 0xBBBB));
            ChecksumComparison comparison = ledger.AddLocal(tick: 120, checksum: 0xCCCC).Single();

            Assert.False(comparison.Matches);
            Assert.Equal(0xCCCCUL, comparison.Local);
            Assert.Equal(0xBBBBUL, comparison.Remote);
            Assert.Equal(1, ledger.Tallies[Friend].Mismatches);
        }

        [Fact]
        public void KeepsATallyPerPlayer()
        {
            var ledger = new ChecksumLedger(capacity: 8);
            ledger.BeginRound(seed: 7);
            ledger.AddLocal(60, 1);
            ledger.AddLocal(120, 2);

            ledger.AddRemote(Friend, 7, 60, 1);
            ledger.AddRemote(Friend, 7, 120, 2);
            ledger.AddRemote(OtherFriend, 7, 60, 1);
            ledger.AddRemote(OtherFriend, 7, 120, 999);

            Assert.Equal(2, ledger.Tallies[Friend].Comparisons);
            Assert.Equal(0, ledger.Tallies[Friend].Mismatches);
            Assert.Equal(2, ledger.Tallies[OtherFriend].Comparisons);
            Assert.Equal(1, ledger.Tallies[OtherFriend].Mismatches);
        }

        [Fact]
        public void SameTickFromAnotherRoundIsNotCompared()
        {
            var ledger = new ChecksumLedger(capacity: 8);
            ledger.BeginRound(seed: 1);
            ledger.AddLocal(60, 0x1111);

            Assert.Null(ledger.AddRemote(Friend, seed: 2, tick: 60, checksum: 0x2222));
            Assert.Empty(ledger.Tallies);
        }

        [Fact]
        public void RemoteFromTheNextRoundWaitsForThatRound()
        {
            var ledger = new ChecksumLedger(capacity: 8);
            ledger.BeginRound(seed: 1);
            ledger.AddLocal(60, 0x1111);

            ledger.AddRemote(Friend, seed: 2, tick: 60, checksum: 0x2222);
            ledger.BeginRound(seed: 2);
            ChecksumComparison comparison = ledger.AddLocal(60, 0x2222).Single();

            Assert.True(comparison.Matches);
            Assert.Equal((uint)2, ledger.CurrentSeed);
        }

        [Fact]
        public void BeginRoundResetsTalliesAndDropsOldRemotes()
        {
            var ledger = new ChecksumLedger(capacity: 8);
            ledger.BeginRound(seed: 1);
            ledger.AddLocal(60, 5);
            ledger.AddRemote(Friend, 1, 60, 5);
            ledger.AddRemote(Friend, 1, 120, 6);

            ledger.BeginRound(seed: 3);
            ledger.BeginRound(seed: 1);

            Assert.Empty(ledger.Tallies);
            Assert.Equal(0, ledger.LocalSamples);
            Assert.Empty(ledger.AddLocal(120, 6));
        }

        [Fact]
        public void EvictedLocalFramesAreNotCompared()
        {
            var ledger = new ChecksumLedger(capacity: 2);
            ledger.BeginRound(seed: 9);
            ledger.AddLocal(60, 1);
            ledger.AddLocal(120, 2);
            ledger.AddLocal(180, 3);

            Assert.Null(ledger.AddRemote(Friend, 9, 60, 1));
            Assert.True(ledger.AddRemote(Friend, 9, 180, 3).Value.Matches);
            Assert.Equal(3, ledger.LocalSamples);
        }
    }
}
