using System.Collections;
using Firstgame.Core;
using Firstgame.Player;
using UnityEngine.SceneManagement;

namespace Firstgame.UI
{
    /// <summary>Fades to black, then loads a scene (which fades itself back in).</summary>
    public static class SceneLoader
    {
        public static IEnumerator FadeAndLoad(string scene, float fadeTime = 0.4f)
        {
            PlayerInputHandler.Blocked = true;
            yield return ScreenFader.FadeOut(fadeTime);
            GamePause.ResetAll();
            SceneManager.LoadScene(scene);
        }
    }
}
