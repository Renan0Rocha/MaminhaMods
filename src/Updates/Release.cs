using System;
using System.Security.Cryptography;

namespace BoplMorePlayers.Updates
{
    // Uma versão publicada do mod, descrita pelo versao.txt que vai junto com ela: linhas "chave=valor", escritas pelo publicar.ps1.
    internal sealed class Release
    {
        public Version Version { get; private set; }

        public string Sha256 { get; private set; }

        // O que mudou, em uma frase.
        public string News { get; private set; } = "";

        // Nulo se o texto não for o de uma versão: uma página de erro, por exemplo.
        public static Release Parse(string text)
        {
            var release = new Release();
            foreach (string line in text.Split('\n'))
            {
                int separator = line.IndexOf('=');
                if (separator < 0)
                {
                    continue;
                }

                string value = line.Substring(separator + 1).Trim();
                switch (line.Substring(0, separator).Trim().TrimStart('\uFEFF'))
                {
                    case "versao":
                        release.Version = Version.TryParse(value, out Version version) ? version : null;
                        break;
                    case "sha256":
                        release.Sha256 = value;
                        break;
                    case "novidades":
                        release.News = value;
                        break;
                }
            }

            return release.Version == null || release.Sha256?.Length != 64 ? null : release;
        }

        public bool IsNewerThan(string installed) => Version > new Version(installed);

        // O arquivo chegou inteiro e é mesmo o desta versão.
        public bool Matches(byte[] file)
        {
            using (SHA256 hash = SHA256.Create())
            {
                return string.Equals(BitConverter.ToString(hash.ComputeHash(file)).Replace("-", ""), Sha256, StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
