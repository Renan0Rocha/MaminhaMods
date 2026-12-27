namespace BoplMorePlayers.Network
{
    // Todo jogo com o mod manda o olá (Hello) assim que se conecta a outro membro do lobby. Quem fica conectado por
    // GracePeriodSeconds sem mandar não tem o mod ou usa outro protocolo.
    internal static class ModPresence
    {
        public const float GracePeriodSeconds = 20f;

        // O olá pode chegar um pouco antes de esta máquina registrar a conexão. Um olá mais antigo que isso é de uma
        // conexão anterior do mesmo jogador, que pode ter voltado sem o mod.
        public const float HelloSlackSeconds = 30f;

        public static bool IsMissingMod(float connectedSince, float? lastHelloAt, float now)
        {
            if (lastHelloAt.HasValue && lastHelloAt.Value >= connectedSince - HelloSlackSeconds)
            {
                return false;
            }

            return now - connectedSince >= GracePeriodSeconds;
        }
    }
}
