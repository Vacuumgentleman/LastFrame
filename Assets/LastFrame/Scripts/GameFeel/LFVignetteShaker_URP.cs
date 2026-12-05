using MoreMountains.FeedbacksForThirdParty; // MMVignetteShaker_URP (Feel)
using UnityEngine; // RequireComponent
using UnityEngine.Rendering; // Volume
using UnityEngine.Rendering.Universal; // Vignette

namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// Feel's URP vignette shaker for the game feel volume. The sets already have room volumes with their own vignette:
    /// after a pulse this one gives the vignette back to them (override off) instead of leaving its own value forced on.
    /// </summary>
    [RequireComponent(typeof(Volume))] // Same as the Feel shaker
    public class LFVignetteShaker_URP : MMVignetteShaker_URP // Feel shaker that lets go after the pulse
    {
        // Restores the values and turns the overrides off so the room volumes show again.
        protected override void ResetTargetValues()
        {
            base.ResetTargetValues(); // Feel restore
            ReleaseOverrides(); // Hand the vignette back to the rooms
        }

        // Starts released too (the profile asset keeps intensity 0 only as a base value for the pulses).
        protected override void Initialization()
        {
            base.Initialization(); // Feel setup
            ReleaseOverrides(); // Nothing forced at rest
        }

        // Turns off the intensity and color overrides of this volume's vignette.
        void ReleaseOverrides()
        {
            var volume = GetComponent<Volume>(); // This volume
            if (!volume || volume.profile == null || !volume.profile.TryGet(out Vignette vignette)) return; // No vignette
            vignette.intensity.overrideState = false; // Rooms decide again
            vignette.color.overrideState = false; // Same for the color
        }
    }
}
