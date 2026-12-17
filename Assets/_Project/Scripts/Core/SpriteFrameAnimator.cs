using System;
using UnityEngine;

namespace Firstgame.Core
{
    /// <summary>
    /// Plays frame-by-frame sprite clips on a SpriteRenderer without an Animator. Used for the
    /// pack's enemies and props, whose frames come as separate sprites. Clips are set up by the
    /// level builder; scripts switch them with Play(name).
    /// </summary>
    public class SpriteFrameAnimator : MonoBehaviour
    {
        [Serializable]
        public class Clip
        {
            public string name;
            public Sprite[] frames;
            public float fps = 10f;
            public bool loop = true;
        }

        [SerializeField] SpriteRenderer target;
        [SerializeField] Clip[] clips;
        [Tooltip("Clip played on start. Empty = the first clip.")]
        [SerializeField] string startClip;
        [Tooltip("Start looping clips on a random frame, so rows of identical props don't move in sync.")]
        [SerializeField] bool randomStartFrame;
        [Tooltip("Seconds into the start clip to begin at (ignored with a random start). Lets traps fire in a set order.")]
        [SerializeField] float startTime;

        Clip current;
        float clipTime;

        /// <summary>Index of the frame being shown in the current clip.</summary>
        public int Frame { get; private set; }
        public string CurrentClip => current?.name;
        /// <summary>True once a non-looping clip has shown its last frame for a full frame time.</summary>
        public bool IsDone => current != null && !current.loop && clipTime >= current.frames.Length / current.fps;

        void Awake()
        {
            if (target == null) target = GetComponent<SpriteRenderer>();
        }

        void Start()
        {
            if (current != null || clips == null || clips.Length == 0) return;
            Play(string.IsNullOrEmpty(startClip) ? clips[0].name : startClip);
            if (randomStartFrame && current is { loop: true })
                clipTime = UnityEngine.Random.Range(0f, current.frames.Length / current.fps);
            else
                clipTime = startTime;
        }

        /// <summary>Switches clip. Replaying the clip that is already on does nothing unless restart is true.</summary>
        public void Play(string clipName, bool restart = false)
        {
            if (!restart && current != null && current.name == clipName) return;
            Clip next = Array.Find(clips, c => c.name == clipName);
            if (next == null || next.frames == null || next.frames.Length == 0) return;
            current = next;
            clipTime = 0f;
            ShowFrame();
        }

        public bool HasClip(string clipName) => clips != null && Array.Exists(clips, c => c.name == clipName);

        void Update()
        {
            if (current == null) return;
            clipTime += Time.deltaTime;
            ShowFrame();
        }

        void ShowFrame()
        {
            int count = current.frames.Length;
            int index = Mathf.FloorToInt(clipTime * current.fps);
            index = current.loop ? index % count : Mathf.Min(index, count - 1);
            Frame = index;
            if (target != null) target.sprite = current.frames[index];
        }
    }
}
