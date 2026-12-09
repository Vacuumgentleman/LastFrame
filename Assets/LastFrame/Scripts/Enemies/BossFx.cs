using System.Collections.Generic; // List
using UnityEngine; // ParticleSystem, Texture2D

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>Small effects of the boss fight made by code: the burst of digital pixels and the ink stains.</summary>
    public static class BossFx // Boss effects
    {
        public static readonly Color Ink = new Color(0.12f, 0.08f, 0.2f); // Ollie's ink
        public static readonly Color Pixel = new Color(0.45f, 0.95f, 1f); // Digital cyan

        static Sprite s_splat; // Ink stain
        static Material s_pixelMaterial; // Square particles

        // Forgets what was built (domain reload off).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_splat = null; s_pixelMaterial = null; }

        /// <summary>Pixels flying everywhere (real time: it also plays during the cinematics).</summary>
        public static void Burst(Vector3 position, int count = 90)
        {
            if (!s_pixelMaterial) // Made once
            {
                s_pixelMaterial = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); // Same look as the boss entrance
                s_pixelMaterial.SetFloat("_Surface", 1f); s_pixelMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); // See-through
                s_pixelMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); s_pixelMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); // Fades out
                s_pixelMaterial.SetInt("_ZWrite", 0); s_pixelMaterial.renderQueue = 3000; // Over the set
            }
            var go = new GameObject("FX · Píxeles"); go.transform.position = position; // Where
            var ps = go.AddComponent<ParticleSystem>(); // Particles
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // Set up first
            var main = ps.main; main.useUnscaledTime = true; main.playOnAwake = false; main.loop = false; main.duration = 1f; // One burst
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f); main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 8f); // Fast
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.35f); main.gravityModifier = 0.5f; main.maxParticles = 300; // Small squares
            main.startColor = new ParticleSystem.MinMaxGradient(Pixel, new Color(1f, 1f, 1f)); // Cyan to white
            var emission = ps.emission; emission.rateOverTime = 0f; emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) }); // All at once
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.6f; // Body size
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = s_pixelMaterial; // Look
            ps.Play(); // Go
            Object.Destroy(go, 4f); // Clean up
        }

        /// <summary>An ink stain drawn by code (white: tint it).</summary>
        public static Sprite Splat
        {
            get
            {
                if (s_splat) return s_splat; // Already made
                const int n = 128; // Pixels
                var random = new System.Random(7); // Always the same stain
                var drops = new List<Vector3> { new Vector3(0f, 0f, 0.42f) }; // x, y, radius (middle blot)
                for (int i = 0; i < 11; i++) // Arms and drops around
                {
                    float angle = i / 11f * Mathf.PI * 2f + (float)random.NextDouble() * 0.4f, far = 0.36f + (float)random.NextDouble() * 0.42f; // Where
                    drops.Add(new Vector3(Mathf.Cos(angle) * far, Mathf.Sin(angle) * far, 0.22f - far * 0.16f)); // Smaller when farther
                }
                var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave }; // Never saved
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    var p = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f); // -1..1
                    float field = 0f; // Drops close together melt into one blot
                    foreach (var d in drops) field += d.z * d.z / Mathf.Max(0.0001f, (p - new Vector2(d.x, d.y)).sqrMagnitude);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, (field - 1.5f) / 0.35f))); // Clean edge
                }
                texture.Apply(); // Ready
                s_splat = Sprite.Create(texture, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n); // One meter wide
                s_splat.hideFlags = HideFlags.HideAndDontSave; // Never saved
                return s_splat;
            }
        }
    }
}
