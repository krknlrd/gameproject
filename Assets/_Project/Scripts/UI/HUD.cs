using System.Collections.Generic;
using Firstgame.Level;
using Firstgame.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Firstgame.UI
{
    /// <summary>
    /// Health as a row of hearts and the gem count, in the top-left corner.
    /// Hearts are made from a template image, one per max HP; a lost heart pops briefly.
    /// Also shows short messages at the top of the screen (HUD.Message), e.g. "Checkpoint".
    /// </summary>
    public class HUD : MonoBehaviour
    {
        [SerializeField] PlayerHealth player;
        [SerializeField] Image heartTemplate;
        [SerializeField] Sprite heartFull;
        [SerializeField] Sprite heartEmpty;
        [SerializeField] Text gemText;
        [SerializeField] RectTransform gemIcon;
        [SerializeField] Text messageText;
        [SerializeField] float messageTime = 1.6f;

        static HUD instance;
        float messageUntil;

        readonly List<Image> hearts = new();
        int shown = -1;
        float popUntil;
        int popIndex = -1;
        float gemPopUntil;

        /// <summary>Shows a short message at the top of the screen.</summary>
        public static void Message(string text)
        {
            if (instance == null || instance.messageText == null) return;
            instance.messageText.text = text;
            instance.messageUntil = Time.unscaledTime + instance.messageTime;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void Awake()
        {
            instance = this;
            if (messageText != null) messageText.text = "";
            if (player == null) player = FindAnyObjectByType<PlayerHealth>();
            if (heartTemplate != null) heartTemplate.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            if (player != null) player.HealthChanged += OnHealthChanged;
            Gem.CollectedChanged += OnGemsChanged;
        }

        void OnDisable()
        {
            if (player != null) player.HealthChanged -= OnHealthChanged;
            Gem.CollectedChanged -= OnGemsChanged;
        }

        void Start()
        {
            if (player != null) OnHealthChanged(player.Current, player.Max);
            OnGemsChanged(Gem.Collected);
        }

        void OnHealthChanged(int current, int max)
        {
            while (hearts.Count < max)
            {
                Image heart = Instantiate(heartTemplate, heartTemplate.transform.parent);
                heart.gameObject.SetActive(true);
                hearts.Add(heart);
            }
            for (int i = 0; i < hearts.Count; i++)
            {
                hearts[i].gameObject.SetActive(i < max);
                hearts[i].sprite = i < current ? heartFull : heartEmpty;
            }
            if (shown >= 0 && current < shown)
            {
                popIndex = current;      // the heart that was just lost
                popUntil = Time.unscaledTime + 0.25f;
            }
            shown = current;
        }

        void OnGemsChanged(int count)
        {
            if (gemText != null) gemText.text = count.ToString();
            if (count > 0) gemPopUntil = Time.unscaledTime + 0.15f;
        }

        void Update()
        {
            if (messageText != null)
            {
                // Fade out over the last 0.4 s.
                float left = messageUntil - Time.unscaledTime;
                Color c = messageText.color;
                c.a = Mathf.Clamp01(left / 0.4f);
                messageText.color = c;
            }

            for (int i = 0; i < hearts.Count; i++)
            {
                float s = i == popIndex && Time.unscaledTime < popUntil ? 1.5f : 1f;
                hearts[i].rectTransform.localScale = new Vector3(s, s, 1f);
            }
            if (gemIcon != null)
            {
                float s = Time.unscaledTime < gemPopUntil ? 1.4f : 1f;
                gemIcon.localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
