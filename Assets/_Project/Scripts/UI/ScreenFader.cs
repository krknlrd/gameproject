using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Firstgame.UI
{
    /// <summary>
    /// A full-screen black image on top of everything. Other scripts call
    /// <c>yield return ScreenFader.FadeOut(t)</c> / <c>FadeIn(t)</c>; without a fader in the
    /// scene those finish at once, so scenes work with or without one.
    /// Uses unscaled time, so it also works while the game is paused.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class ScreenFader : MonoBehaviour
    {
        [Tooltip("Start the scene black and fade in.")]
        [SerializeField] bool fadeInOnStart = true;
        [SerializeField] float startFadeTime = 0.5f;

        static ScreenFader instance;
        Image image;

        void Awake()
        {
            instance = this;
            image = GetComponent<Image>();
            image.raycastTarget = false;
            SetAlpha(fadeInOnStart ? 1f : 0f);
        }

        void Start()
        {
            if (fadeInOnStart) StartCoroutine(Fade(1f, 0f, startFadeTime));
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        public static IEnumerator FadeOut(float seconds) =>
            instance != null ? instance.Fade(instance.image.color.a, 1f, seconds) : Nothing();

        public static IEnumerator FadeIn(float seconds) =>
            instance != null ? instance.Fade(instance.image.color.a, 0f, seconds) : Nothing();

        static IEnumerator Nothing() { yield break; }

        IEnumerator Fade(float from, float to, float seconds)
        {
            // Block clicks on the UI underneath while the screen is dark.
            image.raycastTarget = true;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                SetAlpha(Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }
            SetAlpha(to);
            image.raycastTarget = to > 0.5f;
        }

        void SetAlpha(float a)
        {
            Color c = image.color;
            c.a = a;
            image.color = c;
        }
    }
}
