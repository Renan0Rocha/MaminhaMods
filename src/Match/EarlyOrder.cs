using System;

namespace BoplMorePlayers.Match
{
    // Só o dono da sala manda começar a partida, seguir para a próxima rodada ou voltar para a sala, e a ordem vem uma vez só. Quando
    // ele cai ou sai, a primeira ordem de quem assumiu pode chegar antes de a Steam avisar que o dono mudou. O jogo original a joga
    // fora, e esta pessoa ficaria presa no placar enquanto os outros jogam. Aqui a ordem espera o aviso.
    //
    // Não depende da Unity nem da Steam (OwnerOrders faz a ligação com o jogo), para os testes rodarem sem elas.
    internal sealed class EarlyOrder
    {
        private readonly double patience;

        private Action follow;
        private ulong sender;
        private ulong room;
        private bool inMenus;
        private double expiresAt;

        // patience: por quantos segundos a ordem espera o aviso.
        public EarlyOrder(double patience)
        {
            this.patience = patience;
        }

        public bool IsWaiting => follow != null;

        // owner é o dono da sala para este jogo, agora. room e inMenus dizem onde esta pessoa está.
        public void Receive(ulong from, ulong owner, ulong room, bool inMenus, double now, Action order)
        {
            if (from != owner)
            {
                // Só a última vale.
                follow = order;
                sender = from;
                this.room = room;
                this.inMenus = inMenus;
                expiresAt = now + patience;
                return;
            }

            // A que esperava, se é da mesma pessoa, é mais velha que esta. A de outra é de quem está assumindo, e continua esperando.
            if (sender == from)
            {
                follow = null;
            }

            order();
        }

        public void Update(ulong owner, ulong room, bool inMenus, double now)
        {
            if (follow == null)
            {
                return;
            }

            if (room != this.room || inMenus != this.inMenus || now > expiresAt)
            {
                // Esta pessoa já saiu da partida ou da sala, ou o aviso não veio.
                follow = null;
            }
            else if (owner == sender)
            {
                // Esquece antes de seguir: um erro no caminho não pode se repetir a cada quadro.
                Action order = follow;
                follow = null;
                order();
            }
        }
    }
}
