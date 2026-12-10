using System.Collections; // IEnumerator
using System.Collections.Generic; // List
using UnityEngine; // SpriteRenderer, ParticleSystem

namespace LastFrame.GameFeel // Game feel of Last Frame
{
    /// <summary>
    /// 10/12: how a cartoon disappears when Ollie erases it (EnemyAI.Dissolve plays one of these).
    /// Ink: the drawing jolts, soaks purple, melts down dripping and leaves a puddle.
    /// Corrector: two strokes of white correction tape cover it, then the tape flakes away (silent, like the hit).
    /// </summary>
    public static class EraseFx // Erase effects of the enemies
    {
        static readonly Color k_soaked = new Color(0.55f, 0.25f, 0.85f); // Purple ink covering the drawing
        static Material s_soakMaterial; // Flat colour silhouette (texture alpha only)
        static Sprite s_tape; // Correction tape strip
        static Material s_flakeMaterial; // White bits

        // Forgets what was built (domain reload off).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_tape = null; s_flakeMaterial = null; s_soakMaterial = null; }

        /// <summary>Visible drawing parts of an enemy (no floor marker, no disabled placeholder).</summary>
        public static List<SpriteRenderer> Parts(Transform enemy)
        {
            var parts = new List<SpriteRenderer>(); // Body and legs
            foreach (var sr in enemy.GetComponentsInChildren<SpriteRenderer>()) // Active ones only
                if (sr.enabled && sr.sprite && sr.name != "FacingMarker" && sr.color.a > 0.05f) parts.Add(sr); // The cartoon itself
            return parts;
        }

        // World box around the drawing.
        static Bounds Box(List<SpriteRenderer> parts, Vector3 fallback)
        {
            if (parts.Count == 0) return new Bounds(fallback + Vector3.up, new Vector3(1f, 1.6f, 0.2f)); // Nothing drawn
            var box = parts[0].bounds; foreach (var p in parts) box.Encapsulate(p.bounds); // All parts
            return box;
        }

        /// <summary>Ink: jolt, soak purple, melt down dripping, leave a puddle (about 0.9 s).</summary>
        public static IEnumerator InkMelt(Transform enemy)
        {
            yield return null; // Let the rig apply its dead tint first
            var parts = Parts(enemy); Bounds box = Box(parts, enemy.position); // Drawing and its size
            var soak = Soak(parts); // Purple silhouettes over each part (a tint alone cannot turn green art purple)
            Vector3 scale = enemy.localScale; // Normal size
            float t = 0f; // Clock
            while (t < 0.22f) // Jolt and soak
            {
                t += Time.deltaTime; float k = t / 0.22f; // 0..1
                float wobble = Mathf.Sin(k * Mathf.PI * 3f) * (1f - k) * 0.18f; // Shake that dies out
                enemy.localScale = new Vector3(scale.x * (1f + wobble), scale.y * (1f - wobble * 0.6f), scale.z * (1f + wobble)); // Jolt
                foreach (var sr in soak) if (sr) { var c = k_soaked; c.a = 0.9f * k; sr.color = c; } // Purple spreads
                yield return null;
            }
            InkSplashFx.Puddle(new Vector3(enemy.position.x, enemy.position.y, enemy.position.z), Mathf.Clamp(box.size.x, 1.1f, 1.8f)); // The puddle it melts into
            var drips = Drips(box); // Ink falling off
            t = 0f;
            while (t < 0.55f) // Melt
            {
                t += Time.deltaTime; float k = t / 0.55f; float e = k * k; // Speeds up
                enemy.localScale = new Vector3(scale.x * (1f + 0.35f * e), scale.y * Mathf.Lerp(1f, 0.06f, e), scale.z * (1f + 0.35f * e)); // Down into the puddle
                float a = 1f - k * k; // Fades at the end
                foreach (var sr in parts) if (sr) { var c = sr.color; c.a = a; sr.color = c; } // Drawing
                foreach (var sr in soak) if (sr) { var c = k_soaked; c.a = 0.9f * a; sr.color = c; } // Ink
                yield return null;
            }
            if (drips) drips.Stop(true, ParticleSystemStopBehavior.StopEmitting); // Last drops land
        }

        // A flat purple copy of each part, drawn over it (starts invisible).
        static List<SpriteRenderer> Soak(List<SpriteRenderer> parts)
        {
            if (!s_soakMaterial) s_soakMaterial = Resources.Load<Material>("FX/M_InkSoak"); // GUI/Text Shader: colour = vertex colour, shape = sprite alpha (the asset keeps the shader in the build)
            var soak = new List<SpriteRenderer>(); if (!s_soakMaterial) return soak; // No shader: tint only
            foreach (var part in parts)
            {
                var go = new GameObject("Tinta encima"); go.transform.SetParent(part.transform, false); // Same place and pose
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = part.sprite; sr.flipX = part.flipX; sr.flipY = part.flipY; // Same shape
                sr.sharedMaterial = s_soakMaterial; sr.sortingLayerID = part.sortingLayerID; sr.sortingOrder = 20; // Over every part
                sr.color = new Color(k_soaked.r, k_soaked.g, k_soaked.b, 0f); soak.Add(sr); // Invisible at first
            }
            return soak;
        }

        // Ink drops that fall off the body while it melts.
        static ParticleSystem Drips(Bounds box)
        {
            var go = new GameObject("FX · Goteo"); go.transform.position = box.center; // Middle of the body
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // Set up first
            var main = ps.main; main.playOnAwake = false; main.loop = false; main.duration = 0.55f; // While it melts
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f); main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.6f); // Slow
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f); main.gravityModifier = 1.6f; main.maxParticles = 80; // Drops
            main.startColor = new ParticleSystem.MinMaxGradient(InkSplashFx.InkDark, InkSplashFx.InkLight); // Purple
            var emission = ps.emission; emission.rateOverTime = 70f; // Steady
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(box.size.x * 0.7f, box.size.y * 0.6f, 0.2f); // The body
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = InkSplashFx.DropMaterial(); // Ink drops
            ps.Play(); Object.Destroy(go, 2f); // Clean up
            return ps;
        }

        /// <summary>Corrector: two white tape strokes cover the drawing, then the tape flakes away (about 0.7 s).</summary>
        public static IEnumerator TapeErase(Transform enemy)
        {
            yield return null; // Let the rig apply its dead tint first
            var parts = Parts(enemy); Bounds box = Box(parts, enemy.position); // Drawing and its size
            var cam = Camera.main ? Camera.main.transform : null; // Strokes face the camera like the sprites
            Quaternion facing = cam ? Quaternion.LookRotation(cam.forward, cam.up) : Quaternion.identity; // Same as a billboard
            var strokes = new[] { Stroke(box, facing, 14f, 0.28f), Stroke(box, facing, -12f, -0.22f) }; // Two passes of the roller
            foreach (var s in strokes) s.Transform.SetParent(enemy, true); // They move with it
            var from = new Color[parts.Count]; for (int i = 0; i < parts.Count; i++) from[i] = parts[i].color; // Start colours
            for (int n = 0; n < strokes.Length; n++) // Roll each stroke
            {
                float t = 0f;
                while (t < 0.12f)
                {
                    t += Time.deltaTime; float k = Mathf.Clamp01(t / 0.12f); // 0..1
                    var sc = strokes[n].Transform.localScale; sc.x = strokes[n].Width * k; strokes[n].Transform.localScale = sc; // Rolls out
                    float hide = (n + k) / strokes.Length; // Covered so far
                    for (int i = 0; i < parts.Count; i++) if (parts[i]) { var c = from[i]; c.a = 1f - hide; parts[i].color = c; } // Under the tape
                    yield return null;
                }
            }
            Flakes(box); // Bits of tape
            float f = 0f;
            while (f < 0.35f) // The tape lifts and fades
            {
                f += Time.deltaTime; float k = f / 0.35f; // 0..1
                foreach (var s in strokes) if (s.Transform) { var c = s.Renderer.color; c.a = 1f - k; s.Renderer.color = c; s.Transform.position += Vector3.up * Time.deltaTime * 0.6f; } // Up and away
                yield return null;
            }
            foreach (var s in strokes) if (s.Transform) Object.Destroy(s.Transform.gameObject); // Gone
        }

        // One strip of correction tape, rolled out from the left (scale x grows to Width).
        class TapeStroke { public Transform Transform; public SpriteRenderer Renderer; public float Width; } // Simple holder

        static TapeStroke Stroke(Bounds box, Quaternion facing, float angle, float heightOffset)
        {
            var go = new GameObject("FX · Cinta correctora"); // Strip
            var stroke = new TapeStroke { Transform = go.transform }; // Holder
            stroke.Renderer = go.AddComponent<SpriteRenderer>(); stroke.Renderer.sprite = Tape(); stroke.Renderer.sortingOrder = 60; // Over the drawing
            Quaternion rotation = facing * Quaternion.Euler(0f, 0f, angle); // Tilted pass
            float width = Mathf.Max(box.size.x, 1f) * 1.35f, height = box.size.y * 0.55f; // Covers the body
            Vector3 right = rotation * Vector3.right, up = facing * Vector3.up; // Screen directions
            go.transform.position = box.center + up * (box.size.y * heightOffset) - right * width * 0.5f; // Left end of the pass
            go.transform.rotation = rotation; // Faces the camera
            go.transform.localScale = new Vector3(0f, height * 4f, 1f); stroke.Width = width; // Starts empty (the sprite is 0.25 units tall)
            return stroke;
        }

        // White tape with a soft grey edge (1 unit wide, pivot on the left).
        static Sprite Tape()
        {
            if (s_tape) return s_tape; // Already made
            const int w = 64, h = 16; // Pixels
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave }; // Never saved
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                bool edge = y < 2 || y >= h - 2; // Long edges
                float shade = edge ? 0.82f : 1f - 0.04f * Mathf.PerlinNoise(x * 0.3f, y * 0.3f); // Slight paper texture
                float alpha = x == 0 || x == w - 1 ? 0.6f : 1f; // Soft ends
                texture.SetPixel(x, y, new Color(shade, shade, shade * 0.98f, alpha)); // Off-white
            }
            texture.Apply(); // Ready
            s_tape = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0f, 0.5f), w); // 1 x 0.25 units, pivot left
            s_tape.hideFlags = HideFlags.HideAndDontSave; // Never saved
            return s_tape;
        }

        // Little white bits of tape that fly off.
        static void Flakes(Bounds box)
        {
            var go = new GameObject("FX · Trozos de cinta"); go.transform.position = box.center; // Middle of the body
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // Set up first
            var main = ps.main; main.playOnAwake = false; main.loop = false; main.duration = 0.3f; // One burst
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f); main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f); // Pop out
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f); main.gravityModifier = 0.9f; main.maxParticles = 40; // Small bits
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(0.9f, 0.9f, 0.88f)); main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f); // White, any angle
            var emission = ps.emission; emission.rateOverTime = 0f; emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)22) }); // All at once
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(box.size.x * 0.8f, box.size.y * 0.6f, 0.2f); // The body
            var spin = ps.rotationOverLifetime; spin.enabled = true; spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f); // Flutter
            if (!s_flakeMaterial) s_flakeMaterial = new Material(Shader.Find("Sprites/Default")) { name = "TapeFlakes (auto)" }; // Plain squares
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = s_flakeMaterial; // Look
            ps.Play(); Object.Destroy(go, 2f); // Clean up
        }
    }
}
