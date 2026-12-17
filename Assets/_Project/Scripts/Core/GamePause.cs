using UnityEngine;

namespace Firstgame.Core
{
    /// <summary>
    /// The one place that stops game time (Time.timeScale = 0). Two independent reasons:
    /// the pause menu (IsPaused) and the short freeze while the camera moves between rooms
    /// (IsFrozen). Time runs again only when neither is on. Short freezes like hit stop check
    /// TimeStopped so they don't restart time that one of these stopped.
    /// </summary>
    public static class GamePause
    {
        public static bool IsPaused { get; private set; }
        public static bool IsFrozen { get; private set; }
        public static bool TimeStopped => IsPaused || IsFrozen;

        public static void Pause() { IsPaused = true; Apply(); }
        public static void Resume() { IsPaused = false; Apply(); }

        public static void Freeze() { IsFrozen = true; Apply(); }
        public static void Unfreeze() { IsFrozen = false; Apply(); }

        /// <summary>Clears both, e.g. when a scene loads.</summary>
        public static void ResetAll() { IsPaused = false; IsFrozen = false; Apply(); }

        static void Apply() => Time.timeScale = TimeStopped ? 0f : 1f;

        // Domain reload may be off in the editor: start every play session with time running.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() { IsPaused = false; IsFrozen = false; }
    }
}
