using LastFrame.GameFeel; // CinematicDirector
using UnityEngine; // MonoBehaviour, Camera
using UnityEngine.UI; // RawImage

namespace LastFrame.Enemies // Enemy scripts of Last Frame
{
    /// <summary>
    /// The dark of the boss fight: only what is close to Ollie and the boss itself can be seen. It covers the picture of the game,
    /// under the HUD, with two soft holes that follow them (shader LF_Darkness). BossInkFight turns it on and off.
    /// </summary>
    public class BossDarkness : MonoBehaviour // Screen cover
    {
        const float k_strength = 0.92f; // How dark it gets (1 = black)
        static readonly Vector2 k_ollieHole = new Vector2(1.6f, 5.6f), k_bossHole = new Vector2(1.2f, 3.6f); // Meters: fully seen, end of the hole

        Transform m_ollie; // Who sees
        SpriteRenderer m_body; Transform m_boss; // The boss and the part of its drawing in the middle
        Material m_material; // Holes
        RawImage m_image; // Cover
        float m_target, m_now; // 0 = light, 1 = dark

        /// <summary>Makes the cover (light at first). Null if the shader is missing.</summary>
        public static BossDarkness Create(Transform ollie, Transform boss, SpriteRenderer body)
        {
            var shader = Resources.Load<Shader>("LF_Darkness"); if (!shader) return null; // Missing
            var go = new GameObject("Oscuridad del jefe", typeof(RectTransform)); // Canvas
            if (CinematicDirector.Instance) go.transform.SetParent(CinematicDirector.Instance.transform, false); // The cinematics hide every other canvas
            var canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = -50; // Under the HUD
            var imageGo = new GameObject("Oscuridad", typeof(RectTransform)); imageGo.transform.SetParent(go.transform, false); // Cover
            var rect = (RectTransform)imageGo.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; // Whole screen
            var dark = go.AddComponent<BossDarkness>(); // Brain
            dark.m_ollie = ollie; dark.m_boss = boss; dark.m_body = body; // Who
            dark.m_material = new Material(shader); // Own copy
            dark.m_image = imageGo.AddComponent<RawImage>(); dark.m_image.texture = Texture2D.whiteTexture; dark.m_image.material = dark.m_material; dark.m_image.raycastTarget = false; dark.m_image.enabled = false; // Light
            return dark;
        }

        /// <summary>Dark or light.</summary>
        public void Set(bool dark) => m_target = dark ? 1f : 0f;

        // Frees the material.
        void OnDestroy() { if (m_material) Destroy(m_material); }

        // Follows them (real time: it also works in the cinematics).
        void LateUpdate()
        {
            m_now = Mathf.MoveTowards(m_now, m_target, Time.unscaledDeltaTime / 0.35f); // Fades
            var cam = Camera.main; bool on = m_now > 0.001f && cam && m_ollie; // Anything to cover
            if (m_image.enabled != on) m_image.enabled = on;
            if (!on) return; // Light
            m_material.SetColor("_Color", new Color(0.008f, 0.01f, 0.03f, k_strength * m_now)); // Night blue
            m_material.SetFloat("_Aspect", cam.aspect); // Round holes
            m_material.SetVector("_HoleA", Hole(cam, m_ollie.position + Vector3.up * 0.7f, k_ollieHole)); // Around Ollie
            m_material.SetVector("_HoleB", m_boss ? Hole(cam, m_body ? m_body.bounds.center : m_boss.position + Vector3.up * 1.6f, k_bossHole) : new Vector4(-9f, -9f, 0.1f, 0.2f)); // Around the boss
        }

        // A hole on the screen from a point and two sizes in the world.
        static Vector4 Hole(Camera cam, Vector3 point, Vector2 meters)
        {
            Vector3 middle = cam.WorldToViewportPoint(point); // Where
            if (middle.z <= 0.1f) return new Vector4(-9f, -9f, 0.1f, 0.2f); // Behind the camera
            float meter = Mathf.Abs(cam.WorldToViewportPoint(point + cam.transform.up).y - middle.y); // One meter in screen heights
            return new Vector4(middle.x, middle.y, meters.x * meter, meters.y * meter);
        }
    }
}
