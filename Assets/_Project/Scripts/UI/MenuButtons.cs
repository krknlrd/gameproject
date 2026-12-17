using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Firstgame.UI
{
    /// <summary>Small helpers shared by the menus.</summary>
    public static class MenuButtons
    {
        /// <summary>Highlights a button so keyboard and gamepad navigation start there.</summary>
        public static void Select(Button button)
        {
            if (button == null || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(button.gameObject);
        }

        public static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
