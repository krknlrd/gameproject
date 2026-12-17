using System.Collections;
using Firstgame.Core;
using Firstgame.Player;
using Firstgame.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Firstgame.Level
{
    /// <summary>
    /// Per-level state: resets counters when the level starts, times the run, and shows the
    /// "Demo complete" screen when the goal is reached.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class LevelController : MonoBehaviour
    {
        [SerializeField] GameObject completePanel;
        [SerializeField] Text statsText;
        [SerializeField] Button playAgainButton;
        [SerializeField] Button mainMenuButton;
        [SerializeField] string mainMenuScene = "MainMenu";

        static LevelController instance;
        float startTime;

        public static bool IsComplete { get; private set; }

        void Awake()
        {
            instance = this;
            IsComplete = false;
            GamePause.ResetAll();
            PlayerInputHandler.Blocked = false;
            Gem.ResetCount();
            startTime = Time.time;

            if (completePanel != null) completePanel.SetActive(false);
            if (playAgainButton != null)
                playAgainButton.onClick.AddListener(() => StartCoroutine(SceneLoader.FadeAndLoad(SceneManager.GetActiveScene().name)));
            if (mainMenuButton != null)
                mainMenuButton.onClick.AddListener(() => StartCoroutine(SceneLoader.FadeAndLoad(mainMenuScene)));
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>Called by the goal.</summary>
        public static void Complete()
        {
            if (instance == null || IsComplete) return;
            IsComplete = true;
            instance.StartCoroutine(instance.CompleteRoutine());
        }

        IEnumerator CompleteRoutine()
        {
            float runTime = Time.time - startTime;
            PlayerInputHandler.Blocked = true;
            var controller = FindAnyObjectByType<PlayerController>();
            if (controller != null) controller.Frozen = true;

            yield return new WaitForSeconds(1.4f);   // watch the chest open
            yield return ScreenFader.FadeOut(0.8f);

            if (statsText != null)
            {
                int minutes = Mathf.FloorToInt(runTime / 60f);
                int seconds = Mathf.FloorToInt(runTime % 60f);
                statsText.text = $"Soul gems: {Gem.Collected} / {Gem.PlacedTotal}\nTime: {minutes}:{seconds:00}";
            }
            if (completePanel != null) completePanel.SetActive(true);
            yield return ScreenFader.FadeIn(0.6f);
            MenuButtons.Select(playAgainButton);
        }
    }
}
