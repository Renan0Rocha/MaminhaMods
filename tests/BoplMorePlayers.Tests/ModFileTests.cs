using BoplMorePlayers.Updates;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public sealed class ModFileTests : IDisposable
    {
        private static readonly byte[] installed = { 1 };
        private static readonly byte[] update = { 2, 2 };
        private static readonly byte[] nextUpdate = { 3, 3, 3 };

        private readonly string folder = Directory.CreateTempSubdirectory("bopl-").FullName;
        private readonly string dll;

        public ModFileTests()
        {
            dll = Path.Combine(folder, "BoplMorePlayers.dll");
            File.WriteAllBytes(dll, installed);
        }

        public void Dispose() => Directory.Delete(folder, true);

        [Fact]
        public void Replace_WorksWithTheGameOpen()
        {
            using (OpenLikeTheGame(dll))
            {
                Assert.ThrowsAny<IOException>(() => File.WriteAllBytes(dll, update));
                ModFile.Replace(dll, update);
                Assert.Equal(update, File.ReadAllBytes(dll));
            }

            ModFile.DeleteLeftovers(dll);
            Assert.Equal(new[] { dll }, Directory.GetFiles(folder));
        }

        [Fact]
        public void DeleteLeftovers_KeepsTheModItself()
        {
            File.WriteAllBytes(dll + ".antiga", nextUpdate);
            File.WriteAllBytes(dll + ".nova", nextUpdate);

            ModFile.DeleteLeftovers(dll);

            Assert.Equal(new[] { dll }, Directory.GetFiles(folder));
            Assert.Equal(installed, File.ReadAllBytes(dll));
        }

        // Dois jogos abertos, ou uma sobra que o Windows ainda não soltou.
        [Fact]
        public void Replace_WorksWithTheLastLeftoverStillInUse()
        {
            using (OpenLikeTheGame(dll))
            {
                ModFile.Replace(dll, update);
                using (OpenLikeTheGame(dll))
                using (new FileStream(dll + ".antiga", FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    ModFile.Replace(dll, nextUpdate);
                    Assert.Equal(nextUpdate, File.ReadAllBytes(dll));
                }
            }

            ModFile.DeleteLeftovers(dll);
            Assert.Equal(new[] { dll }, Directory.GetFiles(folder));
        }

        [Fact]
        public void Replace_ThatFailsHalfway_PutsTheOldOneBack()
        {
            // Deixa gravar a nova, mas não deixa mudar o nome dela.
            using (new FileStream(dll + ".nova", FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
            {
                Assert.ThrowsAny<IOException>(() => ModFile.Replace(dll, update));
            }

            Assert.Equal(installed, File.ReadAllBytes(dll));
        }

        [Fact]
        public void Replace_ThatCannotWrite_ChangesNothing()
        {
            using (new FileStream(dll + ".nova", FileMode.Create, FileAccess.Write, FileShare.None))
            {
                Assert.ThrowsAny<IOException>(() => ModFile.Replace(dll, update));
            }

            Assert.Equal(installed, File.ReadAllBytes(dll));
        }

        // Como fica a DLL de um plugin com o jogo aberto: dá para mudar o nome dela, mas não para gravar por cima.
        private static FileStream OpenLikeTheGame(string path) => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
    }
}
