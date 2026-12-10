using System.Collections.Generic; // Queue
using UnityEngine; // MonoBehaviour, ParticleSystem

namespace LastFrame.GameFeel // Game feel of Last Frame
{
    /// <summary>
    /// 10/12: what the ink drop leaves behind. Hit: a burst of ink drops (the enemy melts into a puddle: EraseFx).
    /// Miss: a smaller burst and a stain on the floor or wall it hit. Stains fade after a while and only the newest stay.
    /// Everything is made by code (no prefab): the drop shape is the boss fight stain (BossFx.Splat).
    /// </summary>
    public class InkSplashFx : MonoBehaviour // A stain that fades (the class also spawns the effects)
    {
        public static readonly Color InkDark = new Color(0.27f, 0.04f, 0.46f); // Deep purple (saturated: it stays purple under the yellow light pools)
        public static readonly Color InkLight = new Color(0.58f, 0.28f, 0.82f); // Wet shine
        const int k_maxStains = 14; // Older ones fade early
        const float k_stainLife = 8f; // Seconds before fading
        const float k_fadeTime = 1.2f; // Fade out

        static readonly Queue<InkSplashFx> s_stains = new Queue<InkSplashFx>(); // Newest last
        static Material s_dropMaterial; // Round ink drops

        SpriteRenderer m_sprite; float m_born, m_fadeFrom = -1f; Color m_color; // Stain state

        // Forgets what was built (domain reload off).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_stains.Clear(); s_dropMaterial = null; }

        /// <summary>The drop hit something that takes damage (enemy, camera, boss copy): a burst of drops.</summary>
        public static void Hit(Vector3 point, Vector3 direction)
        {
            Burst(point, -direction + Vector3.up * 0.4f, 26, 1f); // Back toward Ollie and up (the enemy leaves its own puddle when it melts: EraseFx)
        }

        /// <summary>A puddle on the floor under a point (an enemy melting into it).</summary>
        public static void Puddle(Vector3 position, float size)
        {
            if (Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, out RaycastHit floor, 4f, ~0, QueryTriggerInteraction.Ignore)) // Ground under it (every layer: some floors are on Ignore Raycast)
                Stain(floor.point, floor.normal, size * Random.Range(0.95f, 1.1f)); // Puddle
        }

        /// <summary>The drop hit the floor or a wall.</summary>
        public static void Miss(Vector3 point, Vector3 normal)
        {
            Burst(point, normal, 14, 0.7f); // Out of the surface
            Stain(point, normal, Random.Range(0.85f, 1.1f)); // Mark (the camera is far: big enough to read)
        }

        // A few ink drops thrown out of the impact.
        static void Burst(Vector3 point, Vector3 outward, int count, float power)
        {
            var go = new GameObject("FX · Salpicadura"); go.transform.position = point; // Where
            go.transform.rotation = Quaternion.LookRotation(outward.sqrMagnitude > 0.001f ? outward.normalized : Vector3.up); // Cone direction
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // Set up first
            var main = ps.main; main.playOnAwake = false; main.loop = false; main.duration = 0.5f; // One burst
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f); main.startSpeed = new ParticleSystem.MinMaxCurve(2f * power, 5.5f * power); // Quick
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.2f); main.gravityModifier = 2.2f; main.maxParticles = 64; // Heavy drops
            main.startColor = new ParticleSystem.MinMaxGradient(InkDark, InkLight); main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f); // Purple, any angle
            var emission = ps.emission; emission.rateOverTime = 0f; emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) }); // All at once
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 55f; shape.radius = 0.05f; // Spray
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f)); // Shrink
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = DropMaterial(); // Round drops
            ps.Play(); // Go
            Destroy(go, 2f); // Clean up
        }

        /// <summary>Particles shaped like small ink stains (shared with EraseFx).</summary>
        public static Material DropMaterial()
        {
            if (s_dropMaterial) return s_dropMaterial; // Already made
            s_dropMaterial = new Material(Shader.Find("Sprites/Default")) { name = "InkDrops (auto)", mainTexture = LastFrame.Enemies.BossFx.Splat.texture }; // Stain shape, always in the build
            return s_dropMaterial;
        }

        // Lays a stain on a surface (flat on the floor, flat on a wall).
        static void Stain(Vector3 point, Vector3 normal, float size)
        {
            if (normal.sqrMagnitude < 0.001f) normal = Vector3.up; // Safe
            var go = new GameObject("FX · Mancha de tinta"); // One stain
            go.transform.position = point + normal * 0.015f; // Just off the surface
            go.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)); // Facing out, any angle
            go.transform.localScale = Vector3.one * size; // Size in meters
            var stain = go.AddComponent<InkSplashFx>(); // Fades by itself
            stain.m_sprite = go.AddComponent<SpriteRenderer>(); stain.m_sprite.sprite = LastFrame.Enemies.BossFx.Splat; // Shape
            stain.m_color = Color.Lerp(InkDark, InkLight, Random.Range(0f, 0.25f)); stain.m_sprite.color = stain.m_color; // Purple
            stain.m_sprite.sortingOrder = -2; // Under the characters and their shadows
            stain.m_born = Time.time; // Clock
            s_stains.Enqueue(stain); // Newest last
            while (s_stains.Count > k_maxStains) { var old = s_stains.Dequeue(); if (old) old.FadeNow(); } // Keep the set clean
        }

        // Starts fading now (too many stains).
        void FadeNow() { if (m_fadeFrom < 0f) m_fadeFrom = Time.time; }

        // Waits, then fades and goes away.
        void Update()
        {
            if (m_fadeFrom < 0f && Time.time - m_born > k_stainLife) m_fadeFrom = Time.time; // Time is up
            if (m_fadeFrom < 0f) return; // Still fresh
            float k = 1f - (Time.time - m_fadeFrom) / k_fadeTime; // 1..0
            if (k <= 0f) { Destroy(gameObject); return; } // Gone
            var c = m_color; c.a = k; m_sprite.color = c; // Fade
        }
    }
}
