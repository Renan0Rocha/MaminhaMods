using BoplFixedMath;
using BoplMorePlayers.Guard;
using BoplMorePlayers.Maps;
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

        [Fact]
        public void OpensAndClosesThroughTheSameFrames()
        {
            const int Lifetime = ShieldState.Duration * 60;
            int[] frames = Enumerable.Range(0, Lifetime).Select(age => ShieldArt.Frame(age, Lifetime - age, -1)).ToArray();

            Assert.Equal(new[] { 0, 0, 0, 1, 1, 1, 2, 2, 2 }, frames.Take(ShieldArt.OpeningTicks));
            Assert.Equal(frames, frames.Reverse().Select((frame, i) => frame < 3 ? frame : frames[i]));
            Assert.Equal(new[] { 3, 4 }, frames.Skip(ShieldArt.OpeningTicks).SkipLast(ShieldArt.OpeningTicks).Distinct().Order());
        }

        [Fact]
        public void TurnsWhiteForAMomentWhenHit()
        {
            int white = ShieldArt.Poses.Length - 1;
            Assert.True(ShieldArt.Poses[white].Struck);
            Assert.Equal(new[] { true, true, true, true, false }, Enumerable.Range(0, 5).Select(ago => ShieldArt.Frame(40, 80, ago) == white));
        }

        [Fact]
        public void NoFrameIsCutByTheEdgeOfThePicture()
        {
            foreach (ShieldArt.Pose pose in ShieldArt.Poses)
            {
                Picture plate = ShieldArt.Plate(pose);
                Assert.DoesNotContain(Drawn(plate), at => at.X == 0 || at.Y == 0 || at.X == plate.Width - 1 || at.Y == plate.Height - 1);
            }
        }

        // O jogo desenha o círculo do time com um pedaço fixo da folha em que o ícone está. O ícone cabe nele, como os do jogo.
        [Fact]
        public void TheIconComesWithTheTeamCircleAndFitsInIt()
        {
            Picture sheet = ShieldArt.IconSheet();
            double icon = Farthest(at => at.X < ShieldArt.IconWidth && at.Y < ShieldArt.IconHeight, ShieldArt.IconWidth / 2.0, ShieldArt.IconHeight / 2.0);
            double circle = Farthest(at => at.Y >= ShieldArt.IconHeight, 0.0828 * sheet.Width, 0.931 * sheet.Height);
            Assert.InRange(circle / sheet.Width, 0.05, 0.053);
            Assert.InRange(icon / circle, 0.75, 1);

            double Farthest(Func<(int X, int Y), bool> part, double x, double y) =>
                Drawn(sheet).Where(part).Max(at => Math.Sqrt(Math.Pow(at.X + 0.5 - x, 2) + Math.Pow(at.Y + 0.5 - y, 2)));
        }

        private static IEnumerable<(int X, int Y)> Drawn(Picture picture) =>
            from y in Enumerable.Range(0, picture.Height)
            from x in Enumerable.Range(0, picture.Width)
            where picture.Pixels[(y * picture.Width + x) * 4 + 3] > 0
            select (x, y);
    }
}
