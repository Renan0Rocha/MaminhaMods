using System;
using System.IO;

namespace BoplMorePlayers.Updates
{
    // Troca a DLL do mod com o jogo aberto. O Windows não deixa escrever por cima de uma DLL em uso, mas deixa mudar o nome dela;
    // a nova, com o nome certo, vale quando o jogo abrir de novo.
    internal static class ModFile
    {
        private const string NewSuffix = ".nova";
        private const string OldSuffix = ".antiga";

        public static void Replace(string path, byte[] contents)
        {
            // Se faltar espaço ou permissão, é aqui que dá errado, com a DLL de sempre ainda no lugar.
            File.WriteAllBytes(path + NewSuffix, contents);
            string old = path + OldSuffix;
            if (!TryDelete(old))
            {
                old += DateTime.UtcNow.Ticks;
            }

            File.Move(path, old);
            try
            {
                File.Move(path + NewSuffix, path);
            }
            catch
            {
                File.Move(old, path);
                throw;
            }
        }

        // Ao abrir o jogo: a DLL de antes da atualização já não está em uso.
        public static void DeleteLeftovers(string path)
        {
            foreach (string suffix in new[] { NewSuffix, OldSuffix })
            {
                // Nunca "nome.dll.*": no Windows, essa busca encontra também a própria nome.dll.
                foreach (string file in Directory.GetFiles(Path.GetDirectoryName(path), $"{Path.GetFileName(path)}{suffix}*"))
                {
                    TryDelete(file);
                }
            }
        }

        private static bool TryDelete(string path)
        {
            try
            {
                File.Delete(path);
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
