using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BoplLocalMultiplayer
{
    // Grava do que é feita uma cena: câmeras, o que cada uma desenha, os materiais com todas as propriedades e os prefabs de
    // plataforma. Os shaders do jogo não aparecem no código descompilado; é por aqui que se descobre o que dá para mudar neles.
    internal static class SceneDump
    {
        public static void Write(string name)
        {
            var text = new StringBuilder();
            text.AppendLine($"# pipeline: {(GraphicsSettings.currentRenderPipeline == null ? "embutido" : GraphicsSettings.currentRenderPipeline.name)}, placa: {SystemInfo.graphicsDeviceType}");
            WriteCameras(text);
            WriteLayers(text);
            WriteOrder(text);
            WriteTree(text);
            WriteRenderers(text);
            WritePlatformPrefabs(text);
            WriteMaterials(text);
            File.WriteAllText(Path.Combine(TestSettings.OutputDir, $"cena-{name}-{TestSettings.Index}.txt"), text.ToString());
        }

        private static void WriteCameras(StringBuilder text)
        {
            text.AppendLine("\n# CAMERAS");
            foreach (Camera camera in Object.FindObjectsOfType<Camera>(true).OrderBy(camera => camera.depth))
            {
                IEnumerable<string> layers = Enumerable.Range(0, 32).Where(layer => (camera.cullingMask & (1 << layer)) != 0)
                    .Select(LayerMask.LayerToName).Where(layer => layer.Length > 0);
                text.AppendLine($"{PathOf(camera.transform)} ativa={camera.isActiveAndEnabled} ordem={N(camera.depth)} fundo={camera.clearFlags}/{Hex(camera.backgroundColor)} " +
                                $"tamanho={N(camera.orthographicSize)} pos={V(camera.transform.position)} " +
                                $"alvo={(camera.targetTexture == null ? "-" : $"{camera.targetTexture.width}x{camera.targetTexture.height}")} " +
                                $"partes=[{Parts(camera.gameObject)}] vê=[{string.Join(",", layers)}]");
            }
        }

        // A física do jogo pergunta à Unity quais camadas se encostam, e isso é uma configuração do jogo pronto: não está no código.
        private static void WriteLayers(StringBuilder text)
        {
            text.AppendLine("\n# CAMADAS E EM QUAIS CADA UMA ENCOSTA");
            int[] layers = Enumerable.Range(0, 32).Where(layer => LayerMask.LayerToName(layer).Length > 0).ToArray();
            foreach (int layer in layers)
            {
                IEnumerable<string> touched = layers.Where(other => !Physics2D.GetIgnoreLayerCollision(layer, other)).Select(LayerMask.LayerToName);
                text.AppendLine($"{layer} {LayerMask.LayerToName(layer)}: {string.Join(", ", touched)}");
            }

            text.AppendLine($"desenho, do fundo para a frente: {string.Join(", ", SortingLayer.layers.Select(layer => layer.name))}");
        }

        // Em que ordem a simulação trata o que já veio na cena. O que o mod acrescenta não pode repetir um número daqui.
        private static void WriteOrder(StringBuilder text)
        {
            text.AppendLine("\n# ORDEM NA SIMULAÇÃO");
            foreach (MonoUpdatable part in Object.FindObjectsOfType<MonoUpdatable>(true).OrderBy(part => part.HierarchyNumber))
            {
                text.AppendLine($"{part.HierarchyNumber} {part.GetType().Name} {PathOf(part.transform)}");
            }
        }

        // Só até o terceiro nível: o bastante para saber o que existe e onde pendurar coisa nova.
        private static void WriteTree(StringBuilder text)
        {
            text.AppendLine("\n# ARVORE");
            foreach (Transform root in Object.FindObjectsOfType<Transform>(true).Where(node => node.parent == null)
                         .OrderBy(node => node.gameObject.scene.name).ThenBy(node => node.name))
            {
                Append(text, root, 0);
            }
        }

        private static void Append(StringBuilder text, Transform node, int depth)
        {
            text.Append(' ', depth * 2).AppendLine($"{(node.gameObject.activeSelf ? "+" : "-")} {node.name} ({node.gameObject.scene.name}, " +
                $"{LayerMask.LayerToName(node.gameObject.layer)}) pos={V(node.position)} esc={V(node.localScale)} [{Parts(node.gameObject)}]");
            if (depth < 2)
            {
                foreach (Transform child in node)
                {
                    Append(text, child, depth + 1);
                }
            }
        }

        private static void WriteRenderers(StringBuilder text)
        {
            text.AppendLine("\n# DESENHOS (do fundo para a frente)");
            foreach (Renderer renderer in Object.FindObjectsOfType<Renderer>(true)
                         .OrderBy(renderer => SortingLayer.GetLayerValueFromID(renderer.sortingLayerID)).ThenBy(renderer => renderer.sortingOrder)
                         .ThenByDescending(renderer => renderer.transform.position.z))
            {
                Append(text, renderer);
            }
        }

        // O que uma habilidade do jogo cria e como cada parte é desenhada: segue os prefabs guardados nos campos dos componentes.
        public static void WriteAbility(string ability)
        {
            var text = new StringBuilder();
            var waiting = new Queue<GameObject>();
            var seen = new HashSet<GameObject>();
            waiting.Enqueue(SteamManager.instance.abilityIconsFull.sprites.First(icon => icon.name == ability).associatedGameObject);
            while (waiting.Count > 0)
            {
                GameObject prefab = waiting.Dequeue().transform.root.gameObject;
                if (!seen.Add(prefab))
                {
                    continue;
                }

                text.AppendLine($"\n# {prefab.name}");
                Append(text, prefab.transform, 0);
                Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
                foreach (Renderer renderer in renderers)
                {
                    Append(text, renderer);
                }

                foreach (Material material in renderers.SelectMany(renderer => renderer.sharedMaterials).Where(material => material != null).Distinct())
                {
                    Append(text, material);
                }

                foreach (MonoBehaviour part in prefab.GetComponentsInChildren<MonoBehaviour>(true).Where(part => part != null))
                {
                    foreach (FieldInfo field in part.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        object value = field.GetValue(part);
                        GameObject other = value as GameObject ?? (value is Component component && component != null ? component.gameObject : null);
                        if (other != null)
                        {
                            text.AppendLine($"    {part.GetType().Name}.{field.Name} -> {PathOf(other.transform)}");
                            waiting.Enqueue(other);
                        }
                        else if (value is string || value is ValueType || value is AnimationData)
                        {
                            text.AppendLine($"    {part.GetType().Name}.{field.Name} = {value}");
                        }
                    }
                }
            }

            File.WriteAllText(Path.Combine(TestSettings.OutputDir, $"habilidade-{ability}.txt"), text.ToString());
        }

        private static void Append(StringBuilder text, Renderer renderer)
        {
            IEnumerable<string> materials = renderer.sharedMaterials.Select(material => material == null ? "-" : $"{material.name} <{material.shader.name}>");
            text.Append($"{renderer.sortingLayerName}/{renderer.sortingOrder} {PathOf(renderer.transform)} {renderer.GetType().Name} " +
                        $"visível={renderer.enabled && renderer.gameObject.activeInHierarchy} camada={LayerMask.LayerToName(renderer.gameObject.layer)} " +
                        $"centro={V(renderer.bounds.center)} tam={V(renderer.bounds.size)} materiais=[{string.Join(" | ", materials)}]");
            if (renderer is SpriteRenderer sprite)
            {
                text.Append($" cor={Hex(sprite.color)} modo={sprite.drawMode} máscara={sprite.maskInteraction} sprite={Describe(sprite.sprite)}");
            }

            text.AppendLine();
        }

        private static void WritePlatformPrefabs(StringBuilder text)
        {
            text.AppendLine("\n# PREFABS DE PLATAFORMA");
            foreach (StickyRoundedRectangle platform in Resources.FindObjectsOfTypeAll<StickyRoundedRectangle>()
                         .Where(platform => !platform.gameObject.scene.IsValid()))
            {
                var renderer = platform.GetComponent<SpriteRenderer>();
                IEnumerable<string> children = platform.transform.Cast<Transform>().Select(child => $"{child.name}:{Parts(child.gameObject)}");
                text.AppendLine($"{PathOf(platform.transform)} tipo={platform.platformType} etiqueta={platform.tag} partes=[{Parts(platform.gameObject)}] " +
                                $"material={(renderer == null || renderer.sharedMaterial == null ? "-" : renderer.sharedMaterial.name)} " +
                                $"sprite={(renderer == null ? "-" : Describe(renderer.sprite))} filhos=[{string.Join(", ", children)}]");
            }
        }

        private static void WriteMaterials(StringBuilder text)
        {
            text.AppendLine("\n# MATERIAIS NA CENA");
            foreach (Material material in Object.FindObjectsOfType<Renderer>(true).SelectMany(renderer => renderer.sharedMaterials)
                         .Where(material => material != null).Distinct().OrderBy(material => material.name))
            {
                Append(text, material);
            }
        }

        private static void Append(StringBuilder text, Material material)
        {
            text.AppendLine($"{material.name} <{material.shader.name}> fila={material.renderQueue} palavras=[{string.Join(" ", material.shaderKeywords)}]");
            for (int i = 0; i < material.shader.GetPropertyCount(); i++)
            {
                text.AppendLine($"    {material.shader.GetPropertyName(i)} ({material.shader.GetPropertyType(i)}) = {ValueOf(material, i)}");
            }
        }

        private static string ValueOf(Material material, int property)
        {
            int id = material.shader.GetPropertyNameId(property);
            switch (material.shader.GetPropertyType(property))
            {
                case ShaderPropertyType.Color:
                    return $"{Hex(material.GetColor(id))} {material.GetColor(id)}";
                case ShaderPropertyType.Vector:
                    return material.GetVector(id).ToString();
                case ShaderPropertyType.Texture:
                    Texture texture = material.GetTexture(id);
                    return $"{(texture == null ? "-" : $"{texture.name} {texture.width}x{texture.height} {texture.GetType().Name}")} " +
                           $"escala={V(material.GetTextureScale(id))} início={V(material.GetTextureOffset(id))}";
                default:
                    return N(material.GetFloat(id));
            }
        }

        private static string Describe(Sprite sprite)
        {
            return sprite == null ? "-" : $"{sprite.name} {V(sprite.rect.size)} ppu={N(sprite.pixelsPerUnit)} textura={sprite.texture.name} {sprite.texture.width}x{sprite.texture.height}";
        }

        private static string PathOf(Transform node) => node.parent == null ? node.name : $"{PathOf(node.parent)}/{node.name}";

        private static string Parts(GameObject node)
        {
            return string.Join(",", node.GetComponents<Component>().Where(part => part != null && !(part is Transform))
                .Select(part => part is Behaviour behaviour && !behaviour.enabled ? $"({part.GetType().Name})" : part.GetType().Name));
        }

        private static string Hex(Color color) => $"#{ColorUtility.ToHtmlStringRGBA(color)}";

        private static string N(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        private static string V(Vector2 value) => $"({N(value.x)},{N(value.y)})";

        private static string V(Vector3 value) => $"({N(value.x)},{N(value.y)},{N(value.z)})";
    }
}
