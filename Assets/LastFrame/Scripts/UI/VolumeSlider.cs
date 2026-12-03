using LastFrame.Audio; // VolumeSettings, VolumeChannel
using TMPro; // TMP_Text
using UnityEngine; // MonoBehaviour, Mathf
using UnityEngine.EventSystems; // IPointerUpHandler
using UnityEngine.UI; // Slider

namespace LastFrame.UI // UI scripts of Last Frame
{
    /// <summary>
    /// Turns any UI Slider into a volume control (options menu, pause menu). Choose the channel (Master, Music or SFX):
    /// the slider shows the saved value, applies changes at once through VolumeSettings, and stays in sync with any
    /// other slider of the same channel. The optional label shows the percentage. No code needed: add it next to the Slider.
    /// </summary>
    [RequireComponent(typeof(Slider))] // Needs the slider it controls
    public class VolumeSlider : MonoBehaviour, IPointerUpHandler // Volume control
    {
        [SerializeField] VolumeChannel m_channel = VolumeChannel.Master; // Which volume this slider controls
        [SerializeField] TMP_Text m_valueLabel; // Optional "80%" text

        Slider m_slider; // The slider on this object

        /// <summary>Channel this slider controls.</summary>
        public VolumeChannel Channel => m_channel; // Read-only

        // Sets the slider to the 0-1 range the volumes use.
        void Awake()
        {
            m_slider = GetComponent<Slider>(); // Required component
            m_slider.minValue = 0f; m_slider.maxValue = 1f; m_slider.wholeNumbers = false; // Linear volume
        }

        // Shows the saved value and starts listening.
        void OnEnable()
        {
            Show(m_channel, VolumeSettings.Get(m_channel)); // Saved value, without re-saving it
            m_slider.onValueChanged.AddListener(HandleSliderMoved); // Player moves it
            VolumeSettings.OnChanged += Show; // Another slider (or code) changes it
        }

        // Stops listening and writes the values to disk.
        void OnDisable()
        {
            m_slider.onValueChanged.RemoveListener(HandleSliderMoved); // No leaks
            VolumeSettings.OnChanged -= Show; // Static event: unsubscribe always
            VolumeSettings.Save(); // Panel closed: keep the values
        }

        // Applies the slider's new value.
        void HandleSliderMoved(float value) => VolumeSettings.Set(m_channel, value); // Save + mixer + sync

        // Updates the slider and label when its channel changes.
        void Show(VolumeChannel channel, float value)
        {
            if (channel != m_channel) return; // Another channel
            m_slider.SetValueWithoutNotify(value); // No feedback loop
            if (m_valueLabel) m_valueLabel.text = Mathf.RoundToInt(value * 100f) + "%"; // Percentage
        }

        // Saves when the player releases the slider (WebGL needs an explicit save).
        /// <summary>Writes the volumes to disk when the slider is released.</summary>
        public void OnPointerUp(PointerEventData eventData) => VolumeSettings.Save(); // Flush
    }
}
