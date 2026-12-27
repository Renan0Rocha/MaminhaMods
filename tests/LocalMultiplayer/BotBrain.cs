using UnityEngine;

namespace BoplLocalMultiplayer
{
    // Input pseudoaleatório no lugar de uma pessoa: anda, pula e usa habilidades, tentando não cair na água.
    internal sealed class BotBrain
    {
        private readonly System.Random random;
        private int moveFrames;
        private int direction;
        private int jumpFrames;
        private int abilityFrames;
        private int ability;
        private byte aim;

        public BotBrain(int seed)
        {
            random = new System.Random(seed);
        }

        public void Decide(Player player, ref InputPacket input)
        {
            if (TestSettings.IdleBots)
            {
                input = new InputPacket { seqNumber = input.seqNumber, targetDelayBufferSize = input.targetDelayBufferSize };
                return;
            }

            Vector2 position = player == null ? Vector2.zero : (Vector2)player.Position;
            if (--moveFrames <= 0)
            {
                moveFrames = random.Next(10, 45);
                direction = random.Next(3) - 1;
                if (Mathf.Abs(position.x) > 25f)
                {
                    direction = position.x > 0f ? -1 : 1;
                }

                aim = (byte)random.Next(1, 256);
            }

            if (--jumpFrames <= -40)
            {
                jumpFrames = random.Next(3, 12);
            }

            if (--abilityFrames <= -random.Next(60, 200))
            {
                abilityFrames = random.Next(5, 70);
                ability = random.Next(3);
            }

            bool usingAbility = abilityFrames > 0;
            input.a = direction < 0;
            input.d = direction > 0;
            input.w = random.Next(100) < 3;
            input.s = false;
            input.jump = jumpFrames > 0;
            input.ab1 = usingAbility && ability == 0;
            input.ab2 = usingAbility && ability == 1;
            input.ab3 = usingAbility && ability == 2;
            input.start = false;
            input.select = false;
            input.joystickAngle = direction == 0 && !usingAbility ? (byte)0 : aim;
        }
    }
}
