using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Firstgame.UI
{
    /// <summary>Lets Space press the highlighted menu button too (Unity's UI only uses Enter).</summary>
    public class MenuKeys : MonoBehaviour
    {
        void Update()
        {
            if (Keyboard.current == null || !Keyboard.current.spaceKey.wasPressedThisFrame) return;
            if (EventSystem.current == null) return;
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            if (selected == null || !selected.activeInHierarchy) return;
            if (selected.TryGetComponent(out Button button) && button.IsInteractable()) button.onClick.Invoke();
        }
    }
}
