using BoplMorePlayers.Match;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class EarlyOrderTests
    {
        private const ulong Ana = 1;
        private const ulong Bruno = 2;
        private const ulong Carla = 3;
        private const ulong Room = 7;
        private const double Patience = 20.0;

        private readonly EarlyOrder early = new EarlyOrder(Patience);
        private readonly List<string> followed = new List<string>();

        private ulong owner = Ana;
        private double now = 100.0;

        [Fact]
        public void AnOrderFromTheOwnerIsFollowedAtOnce()
        {
            Receive(Ana, "próxima");

            Assert.Equal(new[] { "próxima" }, followed);
            Assert.False(early.IsWaiting);
        }

        // Ana saiu, Bruno assumiu e já mandou começar, mas a Steam ainda não contou a este jogo.
        [Fact]
        public void AnOrderThatArrivesBeforeTheNotice_WaitsForIt()
        {
            Receive(Bruno, "próxima");
            Pass(3.0);
            Assert.Empty(followed);

            owner = Bruno;
            Pass(0.1);
            Pass(0.1);

            Assert.Equal(new[] { "próxima" }, followed);
        }

        [Fact]
        public void AnOrderFromWhoNeverBecomesTheOwnerIsNotFollowed()
        {
            Receive(Bruno, "próxima");
            owner = Carla;
            Pass(1.0);

            Assert.Empty(followed);
        }

        [Fact]
        public void OnlyTheLastEarlyOrderCounts()
        {
            Receive(Bruno, "próxima");
            Receive(Bruno, "voltar para a sala");
            owner = Bruno;
            Pass(0.1);

            Assert.Equal(new[] { "voltar para a sala" }, followed);
        }

        // O aviso e a segunda ordem chegaram juntos, antes de a primeira ser seguida.
        [Fact]
        public void ANewerOrderFromTheSamePersonReplacesTheOneThatWaited()
        {
            Receive(Bruno, "próxima");
            owner = Bruno;
            Receive(Bruno, "voltar para a sala");
            Pass(0.1);

            Assert.Equal(new[] { "voltar para a sala" }, followed);
        }

        // A de Ana saiu antes de ela sair, e a de Bruno, depois.
        [Fact]
        public void AnOrderFromTheOldOwner_DoesNotDropTheOneFromWhoIsTakingOver()
        {
            Receive(Bruno, "a de Bruno");
            Receive(Ana, "a de Ana");
            owner = Bruno;
            Pass(0.1);

            Assert.Equal(new[] { "a de Ana", "a de Bruno" }, followed);
        }

        // Voltou para o menu, ou entrou em outra sala em que Bruno também manda.
        [Theory]
        [InlineData(Room, true)]
        [InlineData(Room + 1, false)]
        public void WhoLeftTheMatchOrTheRoomForgetsTheOrder(ulong room, bool inMenus)
        {
            Receive(Bruno, "próxima");
            owner = Bruno;
            early.Update(owner, room, inMenus, now + 1.0);
            Pass(1.0);

            Assert.Empty(followed);
        }

        [Theory]
        [InlineData(Patience - 1.0, 1)]
        [InlineData(Patience + 1.0, 0)]
        public void TheOrderDoesNotWaitForever(double noticeAfter, int expected)
        {
            Receive(Bruno, "próxima");
            now += noticeAfter;
            owner = Bruno;
            Pass(0.0);

            Assert.Equal(expected, followed.Count);
        }

        [Fact]
        public void AnOrderThatFailsIsNotRepeated()
        {
            int tries = 0;
            early.Receive(Bruno, owner, Room, inMenus: false, now, () =>
            {
                tries++;
                throw new InvalidOperationException();
            });
            owner = Bruno;

            Assert.Throws<InvalidOperationException>(() => Pass(0.1));
            Pass(0.1);

            Assert.Equal(1, tries);
        }

        private void Receive(ulong from, string order)
        {
            early.Receive(from, owner, Room, inMenus: false, now, () => followed.Add(order));
        }

        private void Pass(double seconds)
        {
            now += seconds;
            early.Update(owner, Room, inMenus: false, now);
        }
    }
}
