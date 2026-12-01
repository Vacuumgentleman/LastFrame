using UnityEngine; // Vector3

namespace LastFrame.Core // Shared scripts of Last Frame
{
    /// <summary>
    /// Something the ink pen aims at directly when the mouse points at it, instead of the floor (security cameras, #17).
    /// The pen only knows this interface, so new targets do not change the pen (open/closed).
    /// </summary>
    public interface IInkTarget // Aimable by the pen
    {
        Vector3 InkAimPoint { get; } // World point the drop flies to
    }
}
