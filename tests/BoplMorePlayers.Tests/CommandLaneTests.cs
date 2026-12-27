using BoplMorePlayers.Central;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class CommandLaneTests
    {
        private const ushort None = 0;
        private const ushort Jump = PlayerCommand.Jump;
        private const ushort Bow = PlayerCommand.Ability1;
        private const ushort Right = PlayerCommand.D;

        [Fact]
        public void UsesTheNewestCommandWhenButtonsDidNotChange()
        {
            CommandLane lane = Lane(Right, Right, Right, Right);

            Assert.Equal(Right, lane.Next(keep: 0).Buttons);
            Assert.Equal(4u, lane.LastUsed);
            Assert.Equal(0, lane.Waiting);
        }

        // Dois toques seguidos, uma soltura e um passo para o lado chegam juntos depois de um engasgo: todos valem, na ordem.
        [Fact]
        public void EveryChangeOfButtonsIsUsedInOrder()
        {
            CommandLane lane = Lane(None, None, Jump, Jump, None, Jump, None, None, Right, None, Bow, Bow, None);

            var used = new List<ushort>();
            for (int step = 0; step < 13; step++)
            {
                used.Add(lane.Next(keep: 0).Buttons);
            }

            IEnumerable<ushort> changes = used.Where((buttons, i) => i == 0 || buttons != used[i - 1]);
            Assert.Equal(new[] { None, Jump, None, Jump, None, Right, None, Bow, None }, changes);
        }

        // Segurar o arco por 20 passos não pode virar um toque só porque os comandos chegaram juntos.
        [Fact]
        public void HoldingAnAbilityShrinksAtMostByHalf()
        {
            CommandLane lane = Lane(Enumerable.Repeat(Bow, 20).Append(None).ToArray());

            int held = 0;
            while (lane.Next(keep: 0).Buttons == Bow)
            {
                held++;
            }

            Assert.Equal(10, held);
        }

        [Fact]
        public void RepeatsTheLastCommandThenStandsStillThenReleases()
        {
            var lane = new CommandLane();
            lane.Add(1, new PlayerCommand(90, Right | Bow));
            lane.Next(keep: 0);

            List<PlayerCommand> used = Enumerable.Range(0, 200).Select(_ => lane.Next(keep: 0)).ToList();

            Assert.Equal(Right | Bow, used[10].Buttons);
            Assert.Equal(90, used[10].Angle);
            Assert.Equal(Bow, used[60].Buttons);
            Assert.Equal(0, used[60].Angle);
            Assert.Equal(None, used[150].Buttons);
            Assert.Equal(1, lane.Gaps.Count);
            Assert.Equal(200 / 60.0, lane.Gaps.Worst, 6);
        }

        // No começo da rodada, enquanto o primeiro comando de alguém não chega, não há falha nenhuma na internet dele.
        [Fact]
        public void NothingIsMissingBeforeTheFirstCommand()
        {
            var lane = new CommandLane();

            Assert.All(Enumerable.Range(0, 200), _ => Assert.Equal(None, lane.Next(keep: 0).Buttons));
            Assert.Equal(0, lane.Gaps.Count);

            lane.Add(1, new PlayerCommand(0, Jump));
            Assert.Equal(Jump, lane.Next(keep: 0).Buttons);
        }

        [Fact]
        public void StandingStillKeepsTheMouseAim()
        {
            var lane = new CommandLane { UsesKeyboard = true };
            lane.Add(1, new PlayerCommand(90, Right));
            lane.Next(keep: 0);

            // O Last do LINQ sozinho chamaria só o último Next.
            PlayerCommand used = Enumerable.Range(0, 60).Select(_ => lane.Next(keep: 0)).ToList().Last();

            Assert.Equal(90, used.Angle);
            Assert.Equal(None, used.Buttons);
        }

        [Fact]
        public void KeepsCommandsWaitingWhenAsked()
        {
            CommandLane lane = Lane(None, None, None);

            Assert.Equal(None, lane.Next(keep: 3).Buttons);
            lane.Add(4, new PlayerCommand(0, Jump));
            lane.Next(keep: 3);
            Assert.Equal(1u, lane.LastUsed);

            for (uint number = 5; number <= 7; number++)
            {
                lane.Add(number, new PlayerCommand(0, Jump));
                Assert.Equal(number == 7 ? Jump : None, lane.Next(keep: 3).Buttons);
            }

            Assert.Equal(0, lane.Gaps.Count);
        }

        [Fact]
        public void IgnoresRepeatedAndOldCommands()
        {
            CommandLane lane = Lane(None, Jump);
            lane.Add(1, new PlayerCommand(0, Right));
            lane.Add(2, new PlayerCommand(0, Right));

            Assert.Equal(2, lane.Waiting);
            Assert.Equal(2u, lane.LastReceived);
        }

        private static CommandLane Lane(params ushort[] buttons)
        {
            var lane = new CommandLane();
            for (int i = 0; i < buttons.Length; i++)
            {
                lane.Add((uint)i + 1, new PlayerCommand(0, buttons[i]));
            }

            return lane;
        }
    }
}
