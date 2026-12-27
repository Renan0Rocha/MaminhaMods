using System;

namespace BoplMorePlayers.Central
{
    // Quantos itens sobraram em uma fila depois de cada um dos últimos passos. A menor sobra de um período diz quanto da espera
    // foi à toa: se nunca sobrou menos de 2, dava para ter usado tudo 2 passos antes sem faltar nenhuma vez.
    internal sealed class SpareHistory
    {
        private readonly int[] values;
        private int next;
        private int count;

        public SpareHistory(int capacity)
        {
            values = new int[capacity];
        }

        public void Clear()
        {
            next = 0;
            count = 0;
        }

        public void Add(int spare)
        {
            values[next] = spare;
            next = (next + 1) % values.Length;
            count = Math.Min(count + 1, values.Length);
        }

        // A fila passou a ser usada tantos passos mais tarde (ou mais cedo, se negativo): corrige o passado para o ritmo novo.
        public void Shift(int steps)
        {
            for (int i = 0; i < values.Length; i++)
            {
                values[i] += steps;
            }
        }

        // -1 enquanto não houver tantos passos medidos.
        public int Least(int steps)
        {
            if (count < steps)
            {
                return -1;
            }

            int least = int.MaxValue;
            int i = next;
            for (int step = 0; step < steps; step++)
            {
                i = i == 0 ? values.Length - 1 : i - 1;
                least = Math.Min(least, values[i]);
            }

            return least;
        }
    }
}
