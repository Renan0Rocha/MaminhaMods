using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BoplFixedMath;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BoplLocalMultiplayer
{
    // Muda a aparência da cena aberta e fotografa cada mudança: serve para descobrir o que cada propriedade de um shader do jogo
    // faz, sem recompilar nada. O arquivo tem uma ordem por linha, com as partes separadas por ponto e vírgula:
    //   foto;NOME                           fotos;NOME;QUANTAS;SEGUNDOS   (várias seguidas, com esse tempo entre elas)
    //   esconde;CAMINHO                     mostra;CAMINHO
    //   cor;CAMINHO;PROPRIEDADE;#RRGGBBAA   ("sprite" no lugar da propriedade muda a cor do próprio SpriteRenderer)
    //   numero;CAMINHO;PROPRIEDADE;VALOR
    //   joga;JOGADOR;X;Y                    solta o jogador (0 é o primeiro) nesse ponto, sem apoio
    //   geiser;X                            no mapa de lava, começa já o aviso do gêiser nesse ponto
    //   tempo;0                             para o tempo, como a habilidade do jogo faz para quem não a usou; tempo;1 solta
    //   espera;SEGUNDOS
    //   descreve;NOME                       grava a cena desse instante em cena-NOME-0.txt (SceneDump)
    //   som;NOME                            grava em som-NOME.wav o som que o jogo chama assim; "todos" grava todos (SoundDump)
    //   grava;NOME;SEGUNDOS                 grava em gravacao-NOME.wav o que o jogo tocar daqui para a frente, sem parar a lista
    //   tocados;NOME                        grava em tocados-NOME.tsv quantas vezes cada som já tocou
    //   arte;TEXTO                          grava em arte/ os desenhos com TEXTO no nome e, em arte-0.tsv, a lista de todos (ArtDump)
    //   habilidade;NOME                     grava em habilidade-NOME.txt o que ela cria e como cada parte é desenhada (SceneDump)
    // CAMINHO é o começo do caminho que aparece nesses arquivos e vale para tudo que está dentro dele.
    internal static class SceneTweaks
    {
        public static IEnumerator Run(string file, string prefix)
        {
            foreach (string line in File.ReadAllLines(file).Select(line => line.Trim()).Where(line => line.Length > 0 && line[0] != '#'))
            {
                string[] parts = line.Split(';');
                switch (parts[0])
                {
                    case "foto":
                        yield return new WaitForSecondsRealtime(0.4f);
                        HarnessPlugin.Screenshot($"{prefix}-{parts[1]}");
                        yield return null;
                        yield return null;
                        break;
                    case "fotos":
                        for (int i = 0; i < int.Parse(parts[2]); i++)
                        {
                            yield return new WaitForSecondsRealtime(Number(parts[3]));
                            HarnessPlugin.Screenshot($"{prefix}-{parts[1]}{i:D2}");
                        }

                        yield return null;
                        break;
                    case "joga":
                        Throw(int.Parse(parts[1]), new Vec2((Fix)Number(parts[2]), (Fix)Number(parts[3])));
                        break;
                    case "geiser":
                        StartGeyser(int.Parse(parts[1]));
                        break;
                    case "tempo":
                        GameTime.PlayerTimeScale = (Fix)long.Parse(parts[1]);
                        break;
                    case "espera":
                        yield return new WaitForSecondsRealtime(Number(parts[1]));
                        break;
                    case "descreve":
                        SceneDump.Write(parts[1]);
                        break;
                    case "som":
                        SoundDump.Save(parts[1]);
                        break;
                    case "grava":
                        yield return new WaitWhile(() => Object.FindObjectOfType<SoundRecorder>() != null);
                        SoundRecorder.Begin(parts[1], Number(parts[2]));
                        break;
                    case "tocados":
                        SoundDump.WritePlayed(parts[1]);
                        break;
                    case "habilidade":
                        SceneDump.WriteAbility(parts[1]);
                        break;
                    case "arte":
                        ArtDump.Save(parts[1]);
                        break;
                    default:
                        Renderer[] renderers = RenderersAt(parts[1]).ToArray();
                        foreach (Renderer renderer in renderers)
                        {
                            Apply(parts, renderer);
                        }

                        HarnessPlugin.Log.LogInfo($"[teste] retoque em {renderers.Length} desenhos: {line}");
                        break;
                }
            }
        }

        public static void Throw(int player, Vec2 position)
        {
            SlimeController slime = Object.FindObjectOfType<GameSessionHandler>().slimeControllers[player];
            slime.playerPhysics.UnGround(true, false);
            slime.body.position = position;
            slime.body.selfImposedVelocity = Vec2.zero;
            slime.body.externalVelocity = Vec2.zero;
        }

        // O teste não conhece os tipos do mod: chega ao relógio do gêiser pelos nomes.
        private static void StartGeyser(int place)
        {
            Type stages = AccessTools.TypeByName("BoplMorePlayers.Maps.GeyserStage");
            Traverse clock = Traverse.Create(GameObject.Find("gêiser").GetComponent("LavaGeyser")).Property("Clock");
            clock.Property("X").SetValue(place);
            clock.Field("cameBefore").SetValue(true);
            clock.Method("Enter", Enum.Parse(stages, "Warning"), 60).GetValue();
        }

        private static IEnumerable<Renderer> RenderersAt(string path)
        {
            return Object.FindObjectsOfType<Renderer>(true).Where(renderer => PathOf(renderer.transform).StartsWith(path, StringComparison.Ordinal));
        }

        private static void Apply(string[] parts, Renderer renderer)
        {
            switch (parts[0])
            {
                case "esconde":
                    renderer.enabled = false;
                    break;
                case "mostra":
                    renderer.enabled = true;
                    break;
                case "cor":
                    ColorUtility.TryParseHtmlString(parts[3], out Color color);
                    if (parts[2] == "sprite")
                    {
                        ((SpriteRenderer)renderer).color = color;
                    }
                    else
                    {
                        renderer.material.SetColor(parts[2], color);
                    }

                    break;
                case "numero":
                    renderer.material.SetFloat(parts[2], Number(parts[3]));
                    break;
                default:
                    throw new FormatException($"Ordem desconhecida nos retoques: {parts[0]}");
            }
        }

        private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);

        private static string PathOf(Transform node) => node.parent == null ? node.name : $"{PathOf(node.parent)}/{node.name}";
    }
}
