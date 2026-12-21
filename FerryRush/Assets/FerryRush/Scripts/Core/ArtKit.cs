using System.Collections.Generic;
using UnityEngine;

namespace FerryRush
{
    // Holds the scene-referenced base materials (so builds include their shaders) and hands out
    // palette-tinted copies, cached per colour, for everything spawned at runtime.
    public class ArtKit : MonoBehaviour
    {
        public static ArtKit Instance { get; private set; }

        public Material litBase;       // URP Lit, opaque
        public Material particleBase;  // Sprites/Default for particles

        static readonly Dictionary<(Color, float), Material> s_Lit = new();
        static readonly Dictionary<Color, Material> s_Particle = new();
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int Smoothness = Shader.PropertyToID("_Smoothness");

        void Awake()
        {
            Instance = this;
            // Caches hold materials made from this scene's base; a reloaded scene starts clean.
            s_Lit.Clear();
            s_Particle.Clear();
        }

        public static Material Lit(Color c, float smoothness = 0.3f)
        {
            if (s_Lit.TryGetValue((c, smoothness), out var m) && m) return m;
            m = new Material(Instance.litBase) { name = "Lit_" + ColorUtility.ToHtmlStringRGB(c) };
            m.SetColor(BaseColor, c);
            m.color = c;
            m.SetFloat(Smoothness, smoothness);
            s_Lit[(c, smoothness)] = m;
            return m;
        }

        public static Material Particle(Color c)
        {
            if (s_Particle.TryGetValue(c, out var m) && m) return m;
            m = new Material(Instance.particleBase) { name = "Particle_" + ColorUtility.ToHtmlStringRGB(c), color = c };
            s_Particle[c] = m;
            return m;
        }

        // A primitive with its collider stripped (scaled primitives keep lying colliders).
        public static GameObject Part(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale,
            Color color, Vector3 euler = default, float smoothness = 0.3f, string name = null)
        {
            var go = GameObject.CreatePrimitive(type);
            if (name != null) go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = localScale;
            go.GetComponent<MeshRenderer>().sharedMaterial = Lit(color, smoothness);
            return go;
        }
    }
}
