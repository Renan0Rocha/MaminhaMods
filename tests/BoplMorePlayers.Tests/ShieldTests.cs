using BoplFixedMath;
using BoplMorePlayers.Guard;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class ShieldTests
    {
        [Theory]
        [InlineData(1, 0, true)]
        [InlineData(1, 1, true)]
        [InlineData(100, 173, true)]
        [InlineData(100, 174, false)]
        [InlineData(1, -2, false)]
        [InlineData(0, 1, false)]
        [InlineData(-1, 0, false)]
        [InlineData(0, 0, false)]
        public void CoversOnlyTheAimedSector(int x, int y, bool blocked)
        {
            Assert.Equal(blocked, ShieldState.Covers(Vec2.right, new Vec2((Fix)x, (Fix)y)));
            Assert.Equal(blocked, ShieldState.Covers(Vec2.up, new Vec2((Fix)(-y), (Fix)x)));
        }

        [Fact]
        public void FastShotsUseTravelDirectionAndStationaryObjectsUseTheirPosition()
        {
            var guard = new ShieldState(Vec2.up, Vec2.right);
            Assert.True(guard.Block(ShieldState.FromShot(Vec2.left, Vec2.left * (Fix)75), out _));
            Assert.False(guard.Block(ShieldState.FromShot(Vec2.right, Vec2.right * (Fix)75), out _));
            Assert.False(guard.Block(ShieldState.FromShot(Vec2.left, Vec2.zero), out _));
            Assert.True(guard.Block(ShieldState.FromShot(Vec2.right, Vec2.zero), out _));
        }

        [Fact]
        public void AimTracksTurnsAndFreezesDuringTimeStop()
        {
            var guard = new ShieldState(Vec2.right, Vec2.zero);
            guard.Step(Fix.Zero, Vec2.left);
            Assert.True(guard.Block(Vec2.right, out _));
            guard.Step(Fix.One, Vec2.up);
            guard.Step((Fix).5f, Vec2.zero);
            Assert.False(guard.Block(Vec2.right, out _));
            Assert.True(guard.Block(Vec2.up, out _));
            guard.Step((Fix).5f, Vec2.up);
            Assert.False(guard.Block(Vec2.up, out _));
        }

        [Fact]
        public void ContinuousLaserDoesNotSpamAudioOrProtectTheBack()
        {
            var guard = new ShieldState(Vec2.right, Vec2.left);
            Assert.True(guard.Block(Vec2.left, out bool first));
            Assert.True(first);
            Assert.False(guard.Block(Vec2.right, out _));
            guard.Step((Fix).05f, Vec2.left);
            Assert.True(guard.Block(Vec2.left, out bool repeat));
            Assert.False(repeat);
            guard.Step((Fix).15f, Vec2.left);
            Assert.True(guard.Block(Vec2.left, out bool next));
            Assert.True(next);
        }

        [Theory]
        [InlineData(.25f, 0)]
        [InlineData(.42f, 1)]
        [InlineData(.18f, 2)]
        public void EffectsAreAudibleWithoutClipping(float duration, int kind)
        {
            var samples = ShieldSamples.Render(duration, kind);
            Assert.InRange(samples.Max(Math.Abs), .18f, .99f);
            Assert.InRange(samples.Average(x => x * x), .001f, .12f);
            Assert.Equal(0, samples[0]);
            Assert.InRange(Math.Abs(samples[^1]), 0f, .0001f);
        }
    }
}
