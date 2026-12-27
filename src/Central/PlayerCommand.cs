namespace BoplMorePlayers.Central
{
    // Os comandos de um jogador em um passo da simulação, como viajam na rede: a direção do analógico ou do mouse e os botões.
    internal readonly struct PlayerCommand
    {
        public const ushort Jump = 1 << 0;
        public const ushort Ability1 = 1 << 1;
        public const ushort Ability2 = 1 << 2;
        public const ushort Ability3 = 1 << 3;
        public const ushort Start = 1 << 4;
        public const ushort Select = 1 << 5;
        public const ushort W = 1 << 6;
        public const ushort A = 1 << 7;
        public const ushort S = 1 << 8;
        public const ushort D = 1 << 9;

        private const ushort Walking = W | A | S | D;
        private const ushort Actions = Jump | Ability1 | Ability2 | Ability3;

        // 0 é o analógico solto.
        public readonly byte Angle;
        public readonly ushort Buttons;

        public PlayerCommand(byte angle, ushort buttons)
        {
            Angle = angle;
            Buttons = buttons;
        }

        public bool HoldsAction => (Buttons & Actions) != 0;

        // No teclado, a direção é a mira do mouse e fica como está.
        public PlayerCommand StandingStill(bool usesKeyboard)
        {
            return new PlayerCommand(usesKeyboard ? Angle : (byte)0, (ushort)(Buttons & ~Walking));
        }

        public bool SameAs(PlayerCommand other) => Angle == other.Angle && Buttons == other.Buttons;
    }
}
