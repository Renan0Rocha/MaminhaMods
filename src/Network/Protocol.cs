namespace BoplMorePlayers.Network
{
    internal static class Protocol
    {
        // Incrementar sempre que qualquer formato de pacote ou regra de rede do mod mudar: vai em todo pacote do mod.
        // Quem entra no lobby é barrado antes, pela versão do mod (VersionTag).
        public const int Version = 3;

        // Limite do formato: StartRequestPacket.isDemoMask tem 8 bits e InputFrames guarda os jogadores 5..8.
        public const int MaxPlayers = 8;

        // Byte 0 dos pacotes de 6 bytes. No vanilla, 5 e 6 eram ping/resposta de lobby e colidiam com
        // os playerIds 5 e 6 dos acks de partida (ANALISE.md, 3.7). Com o mod, 1..253 são ids de jogador.
        public const byte LobbyPingByte = 254;
        public const byte LobbyPongByte = 255;
    }
}
