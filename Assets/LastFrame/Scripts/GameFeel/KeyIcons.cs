namespace LastFrame.GameFeel // Game feel (Feel) of Last Frame
{
    /// <summary>
    /// Keyboard keys as drawings inside any TextMeshPro text (08/12): KeyIcons.C + " para agacharte".
    /// The drawings are Laura's, packed in Resources/Sprite Assets/LF_Keys.
    /// </summary>
    public static class KeyIcons // Keys for hints and tutorials
    {
        public static string Wasd => Icon("WASD", 190); // Move
        public static string Shift => Icon("SHIFT"); // Run
        public static string C => Icon("C"); // Crouch (toggle)
        public static string Space => Icon("ESPACIO"); // Crouch (hold)
        public static string Q => Icon("Q"); // Switch weapon
        public static string E => Icon("E"); // Interact
        public static string P => Icon("P"); // Pause
        public static string Click => Icon("CLIC", 190); // Attack

        // Rich text tag of one key, bigger than the letters around it.
        static string Icon(string key, int size = 150) => $"<size={size}%><sprite=\"LF_Keys\" name=\"{key}\"></size>"; // Size in percent of the text
    }
}
