using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace BoplLocalMultiplayer
{
    // Os desenhos que o jogo tem carregados, em medidas e em PNG: é como se compara o traço, as cores e o tamanho de um desenho novo
    // com os de lá. Cada um tem um nome que diz de onde veio: icone/HABILIDADE, animacao/DADOS/NOME/QUADRO_DURAÇÃO ou desenho/NOME.
    internal static class ArtDump
    {
        public static void Save(string text)
        {
            KeyValuePair<string, Sprite>[] all = Named().Where(pair => pair.Value != null && pair.Value.texture != null).ToArray();
            File.WriteAllLines(Path.Combine(TestSettings.OutputDir, $"arte-{TestSettings.Index}.tsv"), all
                .Select(pair => Describe(pair.Key, pair.Value))
                .Prepend("nome\tsprite\ttextura\tlargura\taltura\tretângulo\tusado\tpivô\tpixels por unidade\tformato"), Encoding.UTF8);

            string folder = Directory.CreateDirectory(Path.Combine(TestSettings.OutputDir, "arte")).FullName;
            foreach (IGrouping<Texture2D, KeyValuePair<string, Sprite>> sheet in all
                         .Where(pair => pair.Key.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0).GroupBy(pair => pair.Value.texture))
            {
                Texture2D readable = Read(sheet.Key);
                foreach (KeyValuePair<string, Sprite> pair in sheet)
                {
                    Rect rect = pair.Value.rect;
                    var cut = new Texture2D((int)rect.width, (int)rect.height, TextureFormat.RGBA32, false);
                    cut.SetPixels(readable.GetPixels((int)rect.x, (int)rect.y, cut.width, cut.height));
                    File.WriteAllBytes(Path.Combine(folder, string.Join("_", pair.Key.Split(Path.GetInvalidFileNameChars())) + ".png"), cut.EncodeToPNG());
                    UnityEngine.Object.Destroy(cut);
                }

                UnityEngine.Object.Destroy(readable);
            }
        }

        private static IEnumerable<KeyValuePair<string, Sprite>> Named()
        {
            var seen = new HashSet<Sprite>();
            foreach (NamedSprite icon in SteamManager.instance.abilityIconsFull.sprites)
            {
                seen.Add(icon.sprite);
                yield return new KeyValuePair<string, Sprite>($"icone/{icon.name}", icon.sprite);
            }

            foreach (AnimationData data in Resources.FindObjectsOfTypeAll<AnimationData>().OrderBy(data => data.name, StringComparer.Ordinal))
            {
                foreach (Animation animation in data.animations ?? Array.Empty<Animation>())
                {
                    for (int i = 0; i < animation.animation.Length; i++)
                    {
                        seen.Add(animation.animation[i].sprite);
                        yield return new KeyValuePair<string, Sprite>($"animacao/{data.name}/{animation.name}/{i:D2}_{animation.animation[i].frameDuration}",
                            animation.animation[i].sprite);
                    }
                }
            }

            foreach (Sprite sprite in Resources.FindObjectsOfTypeAll<Sprite>().Where(sprite => !seen.Contains(sprite)).OrderBy(sprite => sprite.name, StringComparer.Ordinal))
            {
                yield return new KeyValuePair<string, Sprite>($"desenho/{sprite.name}", sprite);
            }
        }

        private static string Describe(string name, Sprite sprite)
        {
            string used;
            try
            {
                used = sprite.packed && sprite.packingMode == SpritePackingMode.Tight ? "malha" : Text(sprite.textureRect);
            }
            catch (UnityException)
            {
                used = "-";
            }

            return string.Join("\t", name, sprite.name, sprite.texture.name, sprite.texture.width, sprite.texture.height, Text(sprite.rect), used,
                $"{N(sprite.pivot.x)},{N(sprite.pivot.y)}", N(sprite.pixelsPerUnit), sprite.texture.format);
        }

        // As texturas do jogo ficam só na placa de vídeo: desenha em outra, que dá para ler.
        private static Texture2D Read(Texture2D source)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture copy = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(source, copy);
            RenderTexture.active = copy;
            var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(copy);
            return texture;
        }

        private static string Text(Rect rect) => $"{N(rect.x)},{N(rect.y)},{N(rect.width)},{N(rect.height)}";

        private static string N(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
