using System.Text;
using BoplMorePlayers.Updates;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class ReleaseTests
    {
        // SHA-256 de "abc".
        private const string AbcHash = "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD";

        [Theory]
        [InlineData("\n", "")]
        [InlineData("\r\n", "\uFEFF")]
        public void Parse_ReadsWhatThePublisherWrites(string lineBreak, string mark)
        {
            Release release = Release.Parse(mark + string.Join(lineBreak, "versao=0.10.2", $"sha256={AbcHash}", "novidades=1 + 1 = 2: até 8 pessoas", ""));

            Assert.Equal(new Version(0, 10, 2), release.Version);
            Assert.Equal(AbcHash, release.Sha256);
            Assert.Equal("1 + 1 = 2: até 8 pessoas", release.News);
        }

        // O que chega no lugar quando a rede pede login ou o arquivo veio pela metade.
        [Theory]
        [InlineData("")]
        [InlineData("<html><body class=\"login\">Entre na rede</body></html>")]
        [InlineData("versao=0.5.0")]
        [InlineData("versao=0.5.0\nsha256=BA78")]
        [InlineData("versao=nova\nsha256=" + AbcHash)]
        [InlineData("sha256=" + AbcHash)]
        public void Parse_RefusesAnythingElse(string text)
        {
            Assert.Null(Release.Parse(text));
        }

        [Theory]
        [InlineData("0.4.0", "0.4.0", false)]
        [InlineData("0.4.1", "0.4.0", true)]
        [InlineData("0.10.0", "0.9.0", true)]
        [InlineData("0.3.9", "0.4.0", false)]
        public void IsNewerThan_ComparesNumbers(string published, string installed, bool expected)
        {
            Assert.Equal(expected, Published(published).IsNewerThan(installed));
        }

        [Theory]
        [InlineData("abc", true)]
        [InlineData("ab", false)]
        [InlineData("", false)]
        public void Matches_OnlyThePublishedFile(string contents, bool expected)
        {
            Assert.Equal(expected, Published("0.5.0").Matches(Encoding.ASCII.GetBytes(contents)));
        }

        private static Release Published(string version) => Release.Parse($"versao={version}\nsha256={AbcHash}");
    }
}
