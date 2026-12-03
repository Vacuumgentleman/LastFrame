using UnityEngine; // RuntimeInitializeOnLoadMethod, GameObject
using UnityEngine.Playables; // PlayableDirector (real cinematic)
using UnityEngine.SceneManagement; // SceneManager
using UnityEngine.UI; // Graphic (real UI)

namespace LastFrame.UI // UI scripts of Last Frame
{
    /// <summary>
    /// Adds a code-built placeholder to the flow scenes that are still empty (team decision 1/12, for the Alpha build):
    /// 00_Splash, 01_MainMenu, 02_Prologue and 21_Ending. A scene counts as empty when it has no UI graphic and no
    /// PlayableDirector with a timeline, so the placeholder stops appearing by itself as soon as the real screen is made.
    /// The team scenes are never edited.
    /// </summary>
    public static class ScreenPlaceholders // Placeholder screens
    {
        // Hooks the scene loads when the game starts.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded; // Avoid double hooks
            SceneManager.sceneLoaded += OnSceneLoaded; // Check every scene
        }

        // The first scene of a Play session may load before the hook (Editor): check it once it is loaded.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CheckFirstScene() => OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); // Same check

        // Adds the right placeholder when an empty flow scene loads.
        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return; // Only full loads
            switch (scene.name) // Flow scenes
            {
                case "00_Splash": AddIfEmpty<SplashPlaceholder>(scene); break; // Splash
                case "01_MainMenu": AddIfEmpty<MainMenuPlaceholder>(scene); break; // Menu
                case MainMenuPlaceholder.PrologueScene: AddIfEmpty<ProloguePlaceholder>(scene); break; // Prologue
                case EndingPlaceholder.EndingSceneName: AddIfEmpty<EndingPlaceholder>(scene); break; // Ending
            }
        }

        // Creates the placeholder unless the scene already has real UI or a real cinematic.
        static void AddIfEmpty<T>(Scene scene) where T : Component
        {
            if (Object.FindFirstObjectByType<T>() || HasRealContent(scene)) return; // Already added, or the team screen exists
            new GameObject(typeof(T).Name).AddComponent<T>(); // Placeholder
            Debug.Log($"[ScreenPlaceholders] {scene.name} is empty: showing {typeof(T).Name}"); // Console
        }

        // True when the scene has any UI graphic or a PlayableDirector with a timeline.
        static bool HasRealContent(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects()) // Every root object
            {
                if (root.GetComponentInChildren<Graphic>(true)) return true; // Real UI (image, text...)
                foreach (var director in root.GetComponentsInChildren<PlayableDirector>(true)) if (director.playableAsset) return true; // Real cinematic
            }
            return false; // Empty skeleton
        }
    }
}
