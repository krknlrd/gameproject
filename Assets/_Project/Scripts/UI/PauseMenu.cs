using Firstgame.Core;
using Firstgame.Level;
using Firstgame.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Firstgame.UI
{
    /// <summary>
    /// Esc (or Start on a gamepad) pauses: Resume, Restart, Controls, Main Menu.
    /// Freezes time and blocks player input while open.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        [SerializeField] GameObject panel;
        [SerializeField] GameObject controlsPanel;
        [SerializeField] Button resumeButton;
        [SerializeField] Button restartButton;
        [SerializeField] Button controlsButton;
        [SerializeField] Button mainMenuButton;
        [SerializeField] Button controlsBackButton;
        [SerializeField] string mainMenuScene = "MainMenu";

        bool open;
        bool leaving;

        void Awake()
        {
            panel.SetActive(false);
            if (controlsPanel != null) controlsPanel.SetActive(false);
            resumeButton.onClick.AddListener(Close);
            restartButton.onClick.AddListener(() => Leave(SceneManager.GetActiveScene().name));
            mainMenuButton.onClick.AddListener(() => Leave(mainMenuScene));
            if (controlsButton != null) controlsButton.onClick.AddListener(ShowControls);
            if (controlsBackButton != null) controlsBackButton.onClick.AddListener(HideControls);
        }

        void Update()
        {
            if (leaving) return;
            bool pressed = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                           || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
            if (!pressed) return;

            if (!open)
            {
                if (LevelController.IsComplete || PlayerInputHandler.Blocked) return; // not during fades or the end screen
                Open();
            }
            else if (controlsPanel != null && controlsPanel.activeSelf) HideControls();
            else Close();
        }

        void Open()
        {
            open = true;
            GamePause.Pause();
            PlayerInputHandler.Blocked = true;
            panel.SetActive(true);
            MenuButtons.Select(resumeButton);
        }

        void Close()
        {
            open = false;
            panel.SetActive(false);
            if (controlsPanel != null) controlsPanel.SetActive(false);
            GamePause.Resume();
            PlayerInputHandler.Blocked = false;
        }

        void ShowControls()
        {
            controlsPanel.SetActive(true);
            panel.SetActive(false);
            MenuButtons.Select(controlsBackButton);
        }

        void HideControls()
        {
            controlsPanel.SetActive(false);
            panel.SetActive(true);
            MenuButtons.Select(controlsButton);
        }

        void Leave(string scene)
        {
            leaving = true;
            panel.SetActive(false);
            StartCoroutine(SceneLoader.FadeAndLoad(scene));
        }
    }
}
