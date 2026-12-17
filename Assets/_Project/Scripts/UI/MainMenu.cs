using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Firstgame.UI
{
    /// <summary>
    /// Title screen: Start, Controls, Credits, Quit. Esc (or gamepad B / Start) closes the
    /// Controls and Credits panels.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] string gameScene = "Demo";
        [SerializeField] GameObject mainPanel;
        [SerializeField] GameObject controlsPanel;
        [SerializeField] GameObject creditsPanel;
        [SerializeField] Button startButton;
        [SerializeField] Button controlsButton;
        [SerializeField] Button creditsButton;
        [SerializeField] Button quitButton;
        [SerializeField] Button controlsBackButton;
        [SerializeField] Button creditsBackButton;

        bool starting;

        void Awake()
        {
            startButton.onClick.AddListener(StartGame);
            controlsButton.onClick.AddListener(() => Show(controlsPanel, controlsBackButton));
            controlsBackButton.onClick.AddListener(Back);
            if (creditsButton != null) creditsButton.onClick.AddListener(() => Show(creditsPanel, creditsBackButton));
            if (creditsBackButton != null) creditsBackButton.onClick.AddListener(Back);
            quitButton.onClick.AddListener(MenuButtons.QuitGame);
            controlsPanel.SetActive(false);
            if (creditsPanel != null) creditsPanel.SetActive(false);
        }

        void Start() => MenuButtons.Select(startButton);

        void Update()
        {
            bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                        || (Gamepad.current != null && (Gamepad.current.buttonEast.wasPressedThisFrame || Gamepad.current.startButton.wasPressedThisFrame));
            if (back && !starting && !mainPanel.activeSelf) Back();
        }

        void StartGame()
        {
            if (starting) return;
            starting = true;
            StartCoroutine(SceneLoader.FadeAndLoad(gameScene, 0.6f));
        }

        void Show(GameObject panel, Button back)
        {
            mainPanel.SetActive(false);
            panel.SetActive(true);
            MenuButtons.Select(back);
        }

        // Close whichever panel is open and highlight the button that opened it.
        void Back()
        {
            Button reselect = startButton;
            if (controlsPanel.activeSelf) reselect = controlsButton;
            else if (creditsPanel != null && creditsPanel.activeSelf) reselect = creditsButton;
            controlsPanel.SetActive(false);
            if (creditsPanel != null) creditsPanel.SetActive(false);
            mainPanel.SetActive(true);
            MenuButtons.Select(reselect);
        }
    }
}
