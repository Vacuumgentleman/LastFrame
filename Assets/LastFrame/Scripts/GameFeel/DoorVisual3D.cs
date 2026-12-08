using LastFrame.Level; // SetDoor
using MoreMountains.Feedbacks; // MMF_Player
using UnityEngine; // MonoBehaviour

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// 3D exit door of the sets (05/12, built with ProBuilder by Tools > Last Frame > Game Feel): frame, a leaf on a hinge,
    /// a push bar and a lit SALIDA sign. Locked = red sign, leaf closed. When the tape opens the SetDoor the leaf swings open
    /// in real time (also during the cinematic pause) and the sign turns green; a Feel player adds a little bounce.
    /// The old sprite placeholder of the door stays in the prefab, only hidden.
    /// </summary>
    public class DoorVisual3D : MonoBehaviour // Look of the exit door
    {
        [SerializeField] SetDoor m_door; // Logic (tape check, E)
        [SerializeField] Transform m_hinge; // Pivot of the leaf
        [SerializeField] float m_openAngle = -105f; // Degrees around Y when open
        [SerializeField] float m_openSpeed = 2.2f; // How fast it swings (1/seconds)
        [SerializeField] Renderer m_sign; // SALIDA sign
        [SerializeField] Light m_signLight; // Glow of the sign
        [SerializeField] Color m_lockedColor = new Color(1f, 0.18f, 0.15f); // Red
        [SerializeField] Color m_openColor = new Color(0.25f, 1f, 0.45f); // Green
        [SerializeField] MMF_Player m_openFeedback; // Optional extra juice when it opens

        float m_t; // 0 closed .. 1 open
        bool m_wasOpen; // Previous frame state
        MaterialPropertyBlock m_block; // Sign color without new materials
        Collider[] m_leafColliders; // Solid parts of the leaf

        void Awake()
        {
            if (!m_door) m_door = GetComponentInParent<SetDoor>(); // Same object or parent
            m_block = new MaterialPropertyBlock();
            if (m_hinge) m_leafColliders = m_hinge.GetComponentsInChildren<Collider>(); // Leaf and push bar
            m_wasOpen = m_door && m_door.IsOpen; // Already open (editor test)
            m_t = m_wasOpen ? 1f : 0f;
            Apply();
            HideOldOutlineAndStylePrompt();
        }

        // 05/12, fourth pass: the yellow outline of the old sprite door lit up in the doorway when Ollie came close,
        // and the prompt above the door scattered its letters (per-letter effects, default font). The outline object is
        // only switched off (kept in the prefab); the prompt gets the game font, cream letters and an ink outline.
        void HideOldOutlineAndStylePrompt()
        {
            if (!m_door) return;
            var outline = m_door.transform.Find("Visual/Outline");
            if (outline) outline.gameObject.SetActive(false);
            var promptT = m_door.transform.Find("Visual/Prompt");
            var prompt = promptT ? promptT.GetComponent<TMPro.TextMeshPro>() : null;
            if (!prompt) return;
            m_door.PlainPrompt = true; // Steady letters (Text Animator stays on: it owns the mesh, switching it off drew white blocks)
            var fonts = UIFonts.Get();
            if (fonts && fonts.Body) prompt.font = fonts.Body;
            prompt.fontStyle = TMPro.FontStyles.Normal;
            prompt.fontSize = 4.5f;
            prompt.color = new Color(1f, 0.95f, 0.82f);
            prompt.alignment = TMPro.TextAlignmentOptions.Center;
            prompt.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            UIJuice.Outline(prompt, 0.14f, new Color32(26, 20, 34, 255)); // Thin: a thick outline fills this atlas's letters
            // It hung behind the door (outside the room, over the wall); now in front of the leaf, facing the camera.
            Vector3 fwd = m_door.transform.forward; fwd.y = 0f; fwd.Normalize();
            var ollie = FindAnyObjectByType<LastFrame.Player.PlayerMovement>(); // The level is on Ollie's side of the door
            if (ollie && Vector3.Dot(ollie.transform.position - m_door.transform.position, fwd) > 0f) fwd = -fwd;
            Vector3 room = m_door.transform.position - fwd * 0.5f; // Room side of the doorway
            m_prompt = promptT; m_promptPos = room + Vector3.up * 2.7f;
            LateUpdate();
        }

        Transform m_prompt; Vector3 m_promptPos; // Door prompt, pinned in world space

        // The old placeholder root turns to face the camera, which swung the prompt behind the sign: pin it every frame.
        void LateUpdate()
        {
            if (!m_prompt) return;
            m_prompt.position = m_promptPos;
            var cam = Camera.main;
            if (cam) m_prompt.rotation = cam.transform.rotation;
        }

        void Update()
        {
            bool open = m_door && m_door.IsOpen; // Tape picked up?
            if (open && !m_wasOpen && m_openFeedback) m_openFeedback.PlayFeedbacks(transform.position, 1f); // Just opened
            m_wasOpen = open;
            m_t = Mathf.MoveTowards(m_t, open ? 1f : 0f, Time.unscaledDeltaTime * m_openSpeed); // Real time: works in the cinematic pause
            Apply();
        }

        void Apply()
        {
            float eased = 1f - Mathf.Pow(1f - m_t, 3f); // Ease out
            float overshoot = Mathf.Sin(m_t * Mathf.PI) * 0.08f; // Small swing past the end
            if (m_hinge) m_hinge.localRotation = Quaternion.Euler(0f, m_openAngle * (eased + overshoot * (m_t < 1f ? 1f : 0f)), 0f); // Swing
            SetLeafSolid(m_t <= 0f); // Solid only while fully closed
            Color c = Color.Lerp(m_lockedColor, m_openColor, m_t); // Sign color
            if (m_sign)
            {
                if (m_block == null) m_block = new MaterialPropertyBlock(); // Safe after a script reload in play mode
                m_sign.GetPropertyBlock(m_block);
                m_block.SetColor("_BaseColor", c); // URP Lit / Unlit
                m_block.SetColor("_EmissionColor", c * 2.5f); // Glow
                m_block.SetColor("_Color", c); // Other shaders
                m_sign.SetPropertyBlock(m_block);
            }
            if (m_signLight) m_signLight.color = c; // Light spill
        }

        // The open leaf swings into the room and trapped Ollie against the set 1 boxes, so it only blocks while closed.
        void SetLeafSolid(bool solid)
        {
            if (m_leafColliders == null) return; // No hinge, or a script reload in play mode
            foreach (Collider leaf in m_leafColliders) if (leaf) leaf.enabled = solid; // On = blocks the way
        }
    }
}
