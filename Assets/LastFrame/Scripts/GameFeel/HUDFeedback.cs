using System.Collections; // Coroutines
using LastFrame.Player; // PlayerHealth
using LastFrame.UI; // HUDController
using LastFrame.Weapons; // Weapon, InkPen
using UnityEngine; // MonoBehaviour, RectTransform
using UnityEngine.UI; // Image, RawImage

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// The HUD reacts to what happens to Ollie (08/12: the small pulse of the icons was not noticed).
    /// Hit: the heart shakes, turns red and spills drops; with one heart left it keeps beating.
    /// Heart or ink picked up: drops fly from Ollie to the icon, which fills up and wobbles. Shot: the ink pot kicks.
    /// No ink: the pot shakes its head. It only listens to the HUDController: the HUD prefab is not edited.
    /// Added at runtime by the GameFeelDirector.
    /// </summary>
    public class HUDFeedback : MonoBehaviour // HUD reactions
    {
        const float k_quietStart = 1f; // Seconds at the start of the set without reactions (the HUD is being filled)

        static readonly Color k_hurt = new Color(1f, 0.2f, 0.2f); // Hit
        static readonly Color k_heart = new Color(1f, 0.35f, 0.4f); // Heart drops
        static readonly Color k_ink = new Color(0.55f, 0.25f, 0.75f); // Ink drops

        /// <summary>One icon of the HUD and what is needed to animate it.</summary>
        class Part
        {
            public RectTransform Root; // What moves
            public Image Icon; // What fills up
            public Image Fill; // New drawing rising over the old one
            public RawImage Glow; // Light behind
            public Sprite Last; // Drawing before the change
            public Vector2 Home; // Rest position
            public Coroutine Move, Filling; // Running animations
        }

        HUDController m_hud; // Laura's HUD
        Part m_heart, m_pot; // Heart and ink pot
        Transform m_player; // Ollie
        int m_health, m_ammo; // Last values
        float m_nextNo; // Next "no ink" shake
        static Texture2D s_dot, s_glow; // Round drawings made by code

        // Finds the HUD icons and listens.
        void Start()
        {
            m_hud = FindAnyObjectByType<HUDController>(); // The HUD of this set
            if (!m_hud) { enabled = false; return; } // No HUD
            var health = FindAnyObjectByType<PlayerHealth>(); // Ollie
            if (health) m_player = health.transform; // Where the drops come from
            m_heart = NewPart("HealthPanel", "HealthPanel/HealthIcon"); // Heart
            m_pot = NewPart("ActionsPanel/AmmoSlot", "ActionsPanel/AmmoSlot/AmmoIcon"); // Ink pot
            m_health = m_hud.Health; // Start values
            m_ammo = m_hud.Ammo; // Start values
            m_hud.OnHealthChanged += HandleHealth; // Hearts
            m_hud.OnAmmoChanged += HandleAmmo; // Ink
            Weapon.OnAnyAttackFailed += HandleNoInk; // Empty pen
        }

        // Stops listening.
        void OnDestroy()
        {
            if (m_hud) { m_hud.OnHealthChanged -= HandleHealth; m_hud.OnAmmoChanged -= HandleAmmo; } // HUD
            Weapon.OnAnyAttackFailed -= HandleNoInk; // Pen
        }

        // One heart left: the heart keeps beating with a red light.
        void Update()
        {
            if (m_heart == null || m_heart.Move != null) return; // Busy or missing
            bool last = m_hud.Health == 1; // In danger
            float beat = last ? Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.4f)), 4f) : 0f; // 0..1
            Pose(m_heart, Vector2.zero, 0f, Vector2.one * (1f + 0.1f * beat)); // Bigger and smaller
            SetGlow(m_heart, k_hurt, 0.65f * beat); // Red light
        }

        // ---------- Events ----------

        // Hearts changed: hit or healed.
        void HandleHealth(int value)
        {
            int before = m_health; // Last value
            m_health = value; // Remember
            if (m_heart == null) return; // No icon
            Sprite old = m_heart.Last; // Drawing before
            m_heart.Last = m_heart.Icon.sprite; // Drawing now
            if (value == before || Time.timeSinceLevelLoad < k_quietStart) return; // Nothing happened
            if (value < before) // Hit
            {
                Animate(m_heart, Shake(m_heart, 0.6f, 22f, 16f, 0.45f, k_hurt)); // Shake
                StartCoroutine(Spill(m_heart.Icon.rectTransform, k_hurt, 10)); // Drops
            }
            else StartFill(m_heart, old, k_heart); // Healed
        }

        // Ink changed: shot or refilled.
        void HandleAmmo(int value)
        {
            int before = m_ammo; // Last value
            m_ammo = value; // Remember
            if (m_pot == null) return; // No icon
            Sprite old = m_pot.Last; // Drawing before
            m_pot.Last = m_pot.Icon.sprite; // Drawing now
            if (value == before || Time.timeSinceLevelLoad < k_quietStart) return; // Nothing happened
            if (value > before) { StartFill(m_pot, old, k_ink); return; } // Refilled
            if (m_pot.Filling != null) { StopCoroutine(m_pot.Filling); m_pot.Filling = null; m_pot.Fill.enabled = false; } // Shot while it was filling
            Animate(m_pot, Wobble(m_pot, 0.35f, 0.22f)); // Kick
            StartCoroutine(Spill(m_pot.Icon.rectTransform, k_ink, 4)); // Some drops
        }

        // Tried to shoot without ink: the pot says no.
        void HandleNoInk(Weapon weapon)
        {
            if (m_pot == null || !(weapon is InkPen) || Time.unscaledTime < m_nextNo) return; // Not the pen, or too soon
            m_nextNo = Time.unscaledTime + 0.5f; // Not every click
            Animate(m_pot, Shake(m_pot, 0.4f, 14f, 10f, 0.2f, k_hurt)); // Shake
        }

        // ---------- Animations ----------

        // Starts a movement and stops the one before.
        void Animate(Part part, IEnumerator animation)
        {
            if (part.Move != null) StopCoroutine(part.Move); // Only one at a time
            part.Icon.color = Color.white; // Normal color
            part.Move = StartCoroutine(animation); // Go
        }

        // Drops fly from Ollie to the icon and it fills up.
        void StartFill(Part part, Sprite old, Color color)
        {
            if (part.Filling != null) StopCoroutine(part.Filling); // Start over
            part.Filling = StartCoroutine(FillUp(part, old, color)); // Go
        }

        // Hard shake with a colored flash (hit, no ink).
        IEnumerator Shake(Part part, float seconds, float pixels, float degrees, float punch, Color flash)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = 1f - t / seconds; // 1..0
                Vector2 offset = new Vector2(Mathf.Sin(t * 70f), Mathf.Cos(t * 53f) * 0.6f) * (pixels * k); // Side to side
                Pose(part, offset, Mathf.Sin(t * 48f) * degrees * k, Vector2.one * (1f + punch * k * k)); // Big, then normal
                part.Icon.color = Color.Lerp(Color.white, flash, k); // Flash
                SetGlow(part, flash, k); // Light
                yield return null;
            }
            Rest(part); // Normal again
        }

        // Jelly: wide and tall by turns (ink pot).
        IEnumerator Wobble(Part part, float seconds, float amount)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Sin(t / seconds * Mathf.PI * 4f) * amount * (1f - t / seconds); // Fades out
                Pose(part, Vector2.zero, k * 20f, new Vector2(1f + k, 1f - k)); // Squash and stretch
                yield return null;
            }
            Rest(part); // Normal again
        }

        // Drops, then the new drawing rises over the old one, then the jelly.
        IEnumerator FillUp(Part part, Sprite old, Color color)
        {
            Sprite full = part.Last; // Drawing at the end
            if (old) part.Icon.sprite = old; // Still as before
            part.Fill.enabled = false; // Nothing yet
            for (int i = 0; i < 6; i++) StartCoroutine(FlyingDrop(part.Icon.rectTransform, color, i * 0.05f)); // Drops on their way
            yield return new WaitForSecondsRealtime(0.5f); // The first ones arrive
            Animate(part, Wobble(part, 0.8f, 0.3f)); // Jelly
            part.Fill.sprite = full; // New drawing
            part.Fill.enabled = true; // Rising
            for (float t = 0f; t < 0.45f; t += Time.unscaledDeltaTime)
            {
                part.Fill.fillAmount = t / 0.45f; // From the bottom
                SetGlow(part, color, 1f - t / 0.9f); // Light
                yield return null;
            }
            part.Icon.sprite = full; // Done
            part.Fill.enabled = false; // Not needed any more
            for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime) { SetGlow(part, color, 0.5f * (1f - t / 0.3f)); yield return null; } // Light out
            SetGlow(part, color, 0f); // Dark
            part.Filling = null; // Free
        }

        // One drop from Ollie to the icon.
        IEnumerator FlyingDrop(RectTransform target, Color color, float delay)
        {
            yield return new WaitForSecondsRealtime(delay); // One after another
            var cam = Camera.main; // To know where Ollie is on the screen
            if (!cam || !m_player) yield break; // Not possible
            float unit = m_hud.transform.lossyScale.x; // Screen pixels per HUD unit
            Vector3 from = cam.WorldToScreenPoint(m_player.position + Vector3.up * 0.8f); from.z = 0f; // Ollie
            from += (Vector3)(Random.insideUnitCircle * 50f * unit); // Spread
            Vector3 bend = (from + target.position) * 0.5f + (Vector3)(Random.insideUnitCircle * 220f * unit); // Curve
            RawImage drop = NewImage("Gota", m_hud.transform, Dot(), color, 34f); // The drop
            for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.5f; k *= k; // Faster at the end
                drop.rectTransform.position = Vector3.Lerp(Vector3.Lerp(from, bend, k), Vector3.Lerp(bend, target.position, k), k); // Along the curve
                drop.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, k); // Smaller
                yield return null;
            }
            Destroy(drop.gameObject); // Arrived
        }

        // Drops that jump out of an icon and fall.
        IEnumerator Spill(RectTransform from, Color color, int count)
        {
            float unit = m_hud.transform.lossyScale.x; // Screen pixels per HUD unit
            var drops = new RawImage[count]; var speed = new Vector2[count]; // Drops
            for (int i = 0; i < count; i++)
            {
                drops[i] = NewImage("Gota", m_hud.transform, Dot(), color, Random.Range(10f, 24f)); // Different sizes
                drops[i].rectTransform.position = from.position; // From the icon
                float a = (i + Random.value) / count * Mathf.PI * 2f; // All around
                speed[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a) + 0.4f) * Random.Range(180f, 380f) * unit; // Out
            }
            for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                for (int i = 0; i < count; i++)
                {
                    speed[i] += Vector2.down * (900f * unit * Time.unscaledDeltaTime); // Gravity
                    drops[i].rectTransform.position += (Vector3)(speed[i] * Time.unscaledDeltaTime); // Move
                    Color c = color; c.a = 1f - t / 0.6f; drops[i].color = c; // Fade
                }
                yield return null;
            }
            foreach (var d in drops) Destroy(d.gameObject); // Gone
        }

        // ---------- Helpers ----------

        // Finds one icon and prepares its extra drawings (null if the HUD is different).
        Part NewPart(string rootPath, string iconPath)
        {
            var root = m_hud.transform.Find(rootPath) as RectTransform; // What moves
            var iconT = m_hud.transform.Find(iconPath); // Icon
            var icon = iconT ? iconT.GetComponent<Image>() : null; // Its image
            if (!root || !icon) return null; // Not this HUD
            var part = new Part { Root = root, Icon = icon, Last = icon.sprite, Home = root.anchoredPosition }; // At rest
            part.Glow = NewImage("Luz", root, Glow(), Color.clear, icon.rectTransform.rect.width * 2.2f); // Behind the icon
            part.Glow.transform.SetAsFirstSibling(); // Under it
            part.Glow.rectTransform.position = icon.rectTransform.TransformPoint(icon.rectTransform.rect.center); // Centered
            var fill = new GameObject("Llenado", typeof(RectTransform)); // Rising drawing
            fill.transform.SetParent(icon.transform, false); // Same place and scale
            var rt = (RectTransform)fill.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; // Same size
            part.Fill = fill.AddComponent<Image>(); // Its image
            part.Fill.type = Image.Type.Filled; part.Fill.fillMethod = Image.FillMethod.Vertical; part.Fill.fillOrigin = (int)Image.OriginVertical.Bottom; // From the bottom
            part.Fill.preserveAspect = icon.preserveAspect; part.Fill.raycastTarget = false; part.Fill.enabled = false; // Hidden
            return part; // Ready
        }

        // Moves, turns and scales an icon around its center, whatever its pivot is.
        static void Pose(Part part, Vector2 offset, float degrees, Vector2 scale)
        {
            Vector2 toCenter = Vector2.Scale(part.Root.rect.size, new Vector2(0.5f, 0.5f) - part.Root.pivot); // From the pivot to the center
            Vector2 moved = Quaternion.Euler(0f, 0f, degrees) * Vector2.Scale(toCenter, scale); // Where the center would go
            part.Root.anchoredPosition = part.Home + offset + toCenter - moved; // Keep the center in place
            part.Root.localEulerAngles = new Vector3(0f, 0f, degrees); // Turn
            part.Root.localScale = new Vector3(scale.x, scale.y, 1f); // Scale
        }

        // Back to normal.
        void Rest(Part part)
        {
            Pose(part, Vector2.zero, 0f, Vector2.one); // Rest
            part.Icon.color = Color.white; // Normal color
            if (part.Filling == null) SetGlow(part, Color.clear, 0f); // Dark
            part.Move = null; // Free
        }

        // Light behind an icon.
        static void SetGlow(Part part, Color color, float alpha)
        {
            color.a = alpha; // How strong
            part.Glow.color = color; // Apply
        }

        // New image of the HUD that never blocks the mouse.
        static RawImage NewImage(string name, Transform parent, Texture texture, Color color, float size)
        {
            var go = new GameObject(name, typeof(RectTransform)); // Empty
            go.transform.SetParent(parent, false); // In the HUD
            var image = go.AddComponent<RawImage>(); // Drawing
            image.texture = texture; image.color = color; image.raycastTarget = false; // Look
            image.rectTransform.sizeDelta = new Vector2(size, size); // Size
            return image; // Ready
        }

        // Round drop and soft light, drawn once.
        static Texture2D Dot() => s_dot ? s_dot : s_dot = Round(48, 0.8f); // Hard edge
        static Texture2D Glow() => s_glow ? s_glow : s_glow = Round(64, 0f); // Soft edge

        // Draws a white circle: solid up to "solid" of its radius, then it fades.
        static Texture2D Round(int size, float solid)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave }; // Empty
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f).magnitude; // 0 center, 1 edge
                    float a = Mathf.Clamp01((1f - r) / (1f - solid)); // Fade
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, solid > 0f ? a : a * a)); // White
                }
            texture.Apply(); // Done
            return texture; // Ready
        }
    }
}
