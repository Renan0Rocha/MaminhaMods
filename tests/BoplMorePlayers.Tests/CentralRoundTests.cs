using BoplMorePlayers.Central;
using Xunit;
using static BoplMorePlayers.Tests.VirtualMatch;

namespace BoplMorePlayers.Tests
{
    public class CentralRoundTests
    {
        private const int StepsPerSecond = 60;

        [Theory]
        [InlineData(2, 0.004, 0.005, 1)]
        [InlineData(5, 0.004, 0.005, 2)]
        [InlineData(8, 0.004, 0.005, 3)]
        [InlineData(8, 0.030, 0.050, 4)]
        public void EveryonePlaysTheSameMatchAtFullSpeed(int players, double jitter, double loss, int seed)
        {
            VirtualMatch match = NewMatch(players, seed, jitter, loss);

            match.Begin();
            match.Run(60);

            AssertSameFrames(match);
            Assert.All(match.Players, player => Assert.InRange(player.Simulated, 59 * StepsPerSecond, 60 * StepsPerSecond + 1));
        }

        [Fact]
        public void HiccupsStopOnlyWhoHasThem()
        {
            VirtualMatch match = NewMatch(5, seed: 5);
            AddHiccups(match[4], 0.12, everySeconds: 3, until: 60);

            match.Begin();
            match.Run(60);

            AssertSameFrames(match);
            Assert.InRange(match[4].Stalls.Count(stall => stall > 0.05), 15, 25);
            Assert.All(new[] { 1, 2, 3, 5 }, id => Assert.DoesNotContain(match[id].Stalls, stall => stall > 0.035));
            Assert.All(new[] { 1, 2, 3, 5 }, id => Assert.InRange(match[id].Stalls.Count, 0, 8));
        }

        [Fact]
        public void WhoHasASlowComputerDoesNotSlowTheOthers()
        {
            VirtualMatch match = NewMatch(5, seed: 6);
            match[3].FrameSeconds = 1 / 28.0;

            match.Begin();
            match.Run(60);

            AssertSameFrames(match);
            Assert.All(match.Players, player => Assert.InRange(player.Simulated, 59 * StepsPerSecond, 60 * StepsPerSecond + 1));
            Assert.All(new[] { 1, 2, 4, 5 }, id => Assert.InRange(match[id].Stalls.Count, 0, 8));
        }

        // O atraso é o preço de os comandos passarem pelo central: ida e volta (3,6 passos com 60 ms) e pouco mais.
        [Fact]
        public void CommandsTakeLittleMoreThanARoundTrip()
        {
            VirtualMatch match = NewMatch(5, seed: 7);

            match.Begin();
            match.Run(60);

            Assert.All(match.Players.Skip(1), player => Assert.InRange(player.Delays.Skip(300).Average(), 3.6, 6.8));
            Assert.InRange(match[1].Delays.Skip(300).Average(), 3.5, 4.5);
        }

        [Theory]
        [InlineData(11)]
        [InlineData(12)]
        [InlineData(13)]
        public void NoButtonPressIsLostInAHiccup(int seed)
        {
            VirtualMatch match = NewMatch(5, seed, jitter: 0.010, loss: 0.02);
            foreach (VirtualPlayer player in match.Players.Skip(1))
            {
                AddHiccups(player, 0.2, everySeconds: 4, until: 60, first: 1 + player.Id * 0.7);
            }

            match.Begin();
            match.Run(60);

            AssertSameFrames(match);

            // O último toque pode ainda estar a caminho.
            Assert.All(match.Players, player => Assert.InRange(PressesOf(player.Id, match[1].Round.Frames), player.Presses - 1, player.Presses));
        }

        [Fact]
        public void WhoDropsForSecondsCatchesUpWithoutStoppingTheOthers()
        {
            VirtualMatch match = NewMatch(5, seed: 8);
            match[2].Outages.Add((20, 26));

            match.Begin();
            match.Run(25.9);
            Assert.False(match[2].Round.IsLost(match.Now));
            int behind = match[1].Simulated - match[2].Simulated;
            match.Run(3.1);

            Assert.InRange(behind, 5 * StepsPerSecond, 7 * StepsPerSecond);
            Assert.InRange(match[1].Simulated - match[2].Simulated, 0, 15);
            AssertSameFrames(match);
            Assert.All(new[] { 1, 3, 4, 5 }, id => Assert.InRange(match[id].Stalls.Count, 0, 5));
        }

        [Fact]
        public void WhoLosesTheInternetIsLostAlone()
        {
            VirtualMatch match = NewMatch(5, seed: 9);
            match[3].Outages.Add((15, 60));

            match.Begin();
            match.Run(24);
            Assert.DoesNotContain(match.Players, player => player.Round.IsLost(match.Now));
            match.Run(4);

            Assert.True(match[3].Round.IsLost(match.Now));
            Assert.All(new[] { 1, 2, 4, 5 }, id => Assert.False(match[id].Round.IsLost(match.Now)));
            Assert.All(new[] { 1, 2, 4, 5 }, id => Assert.Equal(1, match[id].Round.HubId));
            Assert.All(new[] { 1, 2, 4, 5 }, id => Assert.InRange(match[id].Simulated, 27 * StepsPerSecond, 28 * StepsPerSecond + 1));

            // O central sabe quem caiu, para não esperar por ele na rodada seguinte; quem caiu não culpa os outros.
            Assert.Equal(new[] { 3 }, new[] { 2, 3, 4, 5 }.Where(id => match[1].Round.HasLost(id, match.Now)));
            Assert.DoesNotContain(new[] { 1, 2, 4, 5 }, id => match[3].Round.HasLost(id, match.Now));

            // O boneco de quem caiu para de andar e solta os botões.
            FrameLog frames = match[1].Round.Frames;
            Assert.Equal(0, frames.Get(frames.Count, 3).Buttons);
        }

        // Um engasgo na internet do central ainda para todo mundo, como o de qualquer um parava antes; mas ninguém sai do lugar.
        [Fact]
        public void EveryoneWaitsForTheHubAndGoesOn()
        {
            VirtualMatch match = NewMatch(5, seed: 10);
            match[1].Outages.Add((20, 22.5));

            match.Begin();
            match.Run(40);

            AssertSameFrames(match);
            Assert.All(match.Players, player => Assert.Equal(1, player.Round.HubId));
            Assert.All(match.Players, player => Assert.InRange(player.Simulated, 37 * StepsPerSecond, 38.5 * StepsPerSecond));
        }

        [Theory]
        [InlineData(21, 0.004)]
        [InlineData(22, 0.030)]
        [InlineData(23, 0.060)]
        public void WhenTheHubLeavesAnotherPlayerGoesOn(int seed, double jitter)
        {
            VirtualMatch match = NewMatch(6, seed, jitter, loss: 0.02);
            match.Begin();
            match.Run(10);

            match.Leave(1);
            match.Run(10);
            match.Leave(2);
            match.Run(10);

            Assert.All(match.Present, player => Assert.Equal(3, player.Round.HubId));
            Assert.All(match.Present, player => Assert.InRange(player.Simulated, 28 * StepsPerSecond, 31 * StepsPerSecond));
            AssertSameFrames(match);
            FrameLog frames = match[3].Round.Frames;
            Assert.All(new[] { 1, 2 }, id => Assert.Equal(0, frames.Get(frames.Count, id).Buttons));
            Assert.All(match.Present, player => Assert.True(PressesOf(player.Id, frames) >= player.Presses - 3));
        }

        // Quem assume estava com a internet engasgada e não recebeu os últimos quadros do anterior, que os outros já simularam.
        [Theory]
        [InlineData(0.15)]
        [InlineData(0.8)]
        public void TheNewHubGetsWhatItMissedFromTheOthers(double seconds)
        {
            VirtualMatch match = NewMatch(5, seed: 31);

            // Até um pouco depois da saída, para nem o que ainda estava a caminho chegar.
            match[2].Outages.Add((10 - seconds, 10.1));

            match.Begin();
            match.Run(10);
            Assert.True(match[3].Simulated > match[2].Round.Frames.Count);
            match.Leave(1, noticeSeconds: 0.02);
            match.Run(5);

            Assert.All(match.Present, player => Assert.Equal(2, player.Round.HubId));
            Assert.All(match.Present, player => Assert.InRange(player.Simulated, 13.5 * StepsPerSecond, 15 * StepsPerSecond + 1));
            AssertSameFrames(match);
        }

        // Uma queda de alguns segundos do central não o deixa de fora: os outros esperam por ele.
        [Fact]
        public void AShortDropDoesNotReplaceTheHub()
        {
            VirtualMatch match = NewMatch(5, seed: 32);
            match[1].Outages.Add((20, 27));

            match.Begin();
            match.Run(40);

            AssertSameFrames(match);
            Assert.All(match.Players, player => Assert.Equal(1, player.Round.HubId));
            Assert.All(match.Players, player => Assert.False(player.Round.IsLost(match.Now)));
            Assert.All(match.Players, player => Assert.InRange(player.Simulated, 32 * StepsPerSecond, 34 * StepsPerSecond));
        }

        // O computador do central travou ou desligou, e a Steam ainda não avisou que ele saiu. Com todos perto, quem troca antes já fala
        // do novo central com quem ainda não trocou, e é este que pode ser o novo central.
        [Theory]
        [InlineData(5, 24, 0.015, 0.004)]
        [InlineData(3, 1, 0, 0)]
        [InlineData(5, 1, 0, 0)]
        [InlineData(5, 2, 0, 0)]
        [InlineData(8, 1, 0, 0)]
        public void WhenTheHubGoesSilentTheOthersAgreeOnAnother(int players, int seed, double latency, double jitter)
        {
            VirtualMatch match = NewMatch(players, seed, jitter);
            match.Players.ForEach(player => player.Latency = latency);
            match[1].Outages.Add((20, 100));

            match.Begin();
            match.Run(35);

            Assert.All(match.Players.Skip(1), player => Assert.Equal(2, player.Round.HubId));
            Assert.All(match.Players.Skip(1), player => Assert.False(player.Round.IsLost(match.Now)));
            Assert.All(match.Players.Skip(1), player => Assert.InRange(player.Simulated, 24 * StepsPerSecond, 27.5 * StepsPerSecond));
            Assert.All(match.Players.Skip(1), player => Assert.InRange(player.Stalls.Max(), 7.5, 9.5));
            Assert.All(match.Players.Skip(2), player => Assert.Equal(0, FirstDifference(match[2], player)));

            // O antigo central parou de jogar sozinho assim que ficou sem ninguém, e desiste.
            Assert.InRange(match[1].Simulated, 20 * StepsPerSecond, 21 * StepsPerSecond);
            Assert.True(match[1].Round.IsLost(match.Now));
            Assert.DoesNotContain(match.Players.Skip(1), player => match[1].Round.HasLost(player.Id, match.Now));
        }

        // O jogador 3 deixou de ouvir o central meio segundo antes dos outros e o trocou; o central voltou antes de eles trocarem também.
        // Ele não pode ir de central em central atrás de alguém que o siga: sai sozinho, e a partida dos outros continua.
        [Fact]
        public void WhoReplacesTheHubTooEarlyLeavesAlone()
        {
            VirtualMatch match = NewMatch(5, seed: 34);
            match.Begin();
            match.Run(9.5);
            match.Cut(1, 3);
            match[1].Outages.Add((10, 17.8));
            match.Run(9.5);
            Assert.Equal(2, match[3].Round.HubId);

            match.Run(9);
            Assert.Equal(2, match[3].Round.HubId);
            Assert.True(match[3].Round.IsLost(match.Now));
            Assert.All(new[] { 1, 2, 4, 5 }, id => Assert.Equal(1, match[id].Round.HubId));
            Assert.All(new[] { 1, 2, 4, 5 }, id => Assert.False(match[id].Round.IsLost(match.Now)));
            Assert.All(new[] { 1, 2, 4, 5 }, id => Assert.InRange(match[id].Simulated, 19 * StepsPerSecond, 21 * StepsPerSecond));
            Assert.All(new[] { 2, 4, 5 }, id => Assert.Equal(0, FirstDifference(match[1], match[id])));
        }

        // A internet do central caiu enquanto ele carregava o mapa: ele não pode ficar olhando a tela parada para sempre.
        [Fact]
        public void AHubThatNeverHearsAnyoneGivesUp()
        {
            VirtualMatch match = NewMatch(4, seed: 33);
            match[1].Outages.Add((0, 100));

            match.Begin();
            match.Run(29);
            Assert.All(match.Players, player => Assert.False(player.Round.IsLost(match.Now)));
            match.Run(3);

            Assert.True(match[1].Round.IsLost(match.Now));
            Assert.Equal(0, match[1].Simulated);
        }

        // O engasgo do central para a tela de todos: na próxima rodada, o papel é de quem tem a internet firme e não está longe.
        [Fact]
        public void AHubWithABadConnectionPassesTheRoleOn()
        {
            VirtualMatch match = NewMatch(6, seed: 31);
            AddHiccups(match[1], 0.12, everySeconds: 4, until: 30);
            AddHiccups(match[2], 0.12, everySeconds: 4, until: 30, first: 6);
            match[3].Latency = 0.120;
            match[4].Jitter = 0.080;
            AddHiccups(match[5], 0.12, everySeconds: 4, until: 30, first: 5);

            match.Begin();
            match.Run(30);

            Assert.Equal(6, match[1].Round.NextHub());
        }

        [Theory]
        [InlineData(0, 0.12, 0)]
        [InlineData(0.12, 0.12, 0)]
        [InlineData(0, 0, 0)]
        [InlineData(0.09, 0, 20)]
        public void AGoodHubKeepsTheRole(double hubHiccup, double guestHiccup, double hubHiccupEvery)
        {
            // Internet boa no central; todos com a internet igualmente ruim; ninguém com problemas; um engasgo só do central.
            VirtualMatch match = NewMatch(5, seed: 32);
            if (hubHiccup > 0)
            {
                AddHiccups(match[1], hubHiccup, hubHiccupEvery == 0 ? 4 : hubHiccupEvery, until: 30, first: 10);
            }

            for (int id = 2; id <= 5 && guestHiccup > 0; id++)
            {
                AddHiccups(match[id], guestHiccup, everySeconds: 2, until: 30, first: 2 + id * 0.3);
            }

            match.Begin();
            match.Run(24);

            Assert.Equal(1, match[1].Round.NextHub());
        }

        [Fact]
        public void TheHubTellsItsOwnGapsFromTheOthers()
        {
            VirtualMatch match = NewMatch(5, seed: 33);
            AddHiccups(match[1], 0.12, everySeconds: 5, until: 30);
            AddHiccups(match[3], 0.15, everySeconds: 6, until: 30, first: 6);

            match.Begin();
            match.Run(30);

            CentralRound hub = match[1].Round;
            Assert.Equal(match[1].Hiccups.Count, hub.Silence.Count);
            Assert.InRange(hub.Silence.Worst, 0.08, 0.16);
            Assert.Equal(match[1].Hiccups.Count, hub.GapsOf(2).Count);
            Assert.Equal(match[1].Hiccups.Count + match[3].Hiccups.Count, hub.GapsOf(3).Count);
        }

        [Fact]
        public void TheRoundTripIsMeasured()
        {
            VirtualMatch match = NewMatch(3, seed: 34);
            match[3].Latency = 0.060;

            match.Begin();
            match.Run(20);

            // Ida e volta pela rede (60 e 150 ms), mais a espera pelo próximo quadro da tela do central.
            Assert.Equal(0, match[1].Round.RoundTrip);
            Assert.InRange(match[2].Round.RoundTrip, 0.060, 0.090);
            Assert.InRange(match[3].Round.RoundTrip, 0.150, 0.180);
        }

        // Só este jogador deixou de ouvir o central: os outros respondem que o ouvem bem, e ninguém troca nada.
        [Fact]
        public void OnePlayerAloneDoesNotReplaceTheHub()
        {
            VirtualMatch match = NewMatch(4, seed: 25);
            match.Begin();
            match.Run(10);
            match.Cut(1, 4);
            match.Run(12);

            Assert.All(match.Players, player => Assert.Equal(1, player.Round.HubId));
            Assert.True(match[4].Round.IsLost(match.Now));
            Assert.All(match.Players.Take(3), player => Assert.False(player.Round.IsLost(match.Now)));
            AssertSameFrames(match);
        }

        [Fact]
        public void TheRoundStartsWhenEveryoneHasLoaded()
        {
            VirtualMatch match = NewMatch(5, seed: 26);
            match[4].LoadedAt = 6;

            match.Begin();
            match.Run(5.9);
            Assert.All(match.Players, player => Assert.Equal(0, player.Simulated));
            match.Run(4.1);

            AssertSameFrames(match);
            Assert.All(match.Players, player => Assert.InRange(player.Simulated, 3 * StepsPerSecond, 4 * StepsPerSecond));
        }

        [Fact]
        public void WhoTakesTooLongToLoadCatchesUpLater()
        {
            VirtualMatch match = NewMatch(5, seed: 27);
            match[4].LoadedAt = 30;

            match.Begin();
            match.Run(29);
            Assert.InRange(match[1].Simulated, 8 * StepsPerSecond, 10 * StepsPerSecond);
            Assert.False(match[1].Round.HasLost(4, match.Now));
            match.Run(5);

            AssertSameFrames(match);
            Assert.InRange(match[1].Simulated - match[4].Simulated, 0, 15);
        }

        [Fact]
        public void TheHubDoesNotNeedToBeTheFirstPlayer()
        {
            VirtualMatch match = NewMatch(5, seed: 28);

            match.Begin(hub: 4);
            match.Run(20);
            match.Leave(4);
            match.Run(10);

            Assert.All(match.Present, player => Assert.Equal(1, player.Round.HubId));
            AssertSameFrames(match);
            Assert.All(match.Present, player => Assert.InRange(player.Simulated, 28 * StepsPerSecond, 31 * StepsPerSecond));
        }

        // Quem está segundos atrasado quando o central já foi para a rodada seguinte ainda recebe o fim da anterior.
        [Fact]
        public void AFinishedRoundIsStillServedToWhoIsBehind()
        {
            VirtualMatch match = NewMatch(3, seed: 29);
            match[3].Outages.Add((10, 14));
            match.Begin();
            match.Run(13);
            int last = match[1].Round.Frames.Count;

            match[1].Round.Finished = true;
            match[1].Paused = true;
            match.Run(4);

            Assert.Equal(last, match[1].Round.Frames.Count);
            Assert.Equal(last, match[3].Round.Frames.Count);
            Assert.Equal(last, match[3].Simulated);
            AssertSameFrames(match);
        }

        [Fact]
        public void PacketsStaySmall()
        {
            VirtualMatch match = NewMatch(8, seed: 30, loss: 0.02);
            match[5].Outages.Add((10, 18));

            match.Begin();
            match.Run(30);

            // Acima disso, a Steam divide o pacote em dois, e perder um é perder os dois.
            Assert.InRange(match.LargestPacket, 300, 1100);

            // Todos os envios dos 8 jogadores juntos.
            Assert.InRange(match.BytesSent / match.Now, 20_000, 120_000);
        }

        private static VirtualMatch NewMatch(int players, int seed, double jitter = 0.004, double loss = 0.005)
        {
            var match = new VirtualMatch(players, seed);
            foreach (VirtualPlayer player in match.Players)
            {
                player.Jitter = jitter;
                player.Loss = loss / 2;
            }

            return match;
        }

        private static void AddHiccups(VirtualPlayer player, double seconds, double everySeconds, double until, double first = 4)
        {
            for (double at = first; at < until; at += everySeconds)
            {
                player.Hiccups.Add((at, at + seconds));
            }
        }

        private static void AssertSameFrames(VirtualMatch match)
        {
            VirtualPlayer first = match.Present.First();
            Assert.All(match.Present, player => Assert.Equal(0, FirstDifference(first, player)));
        }
    }
}
