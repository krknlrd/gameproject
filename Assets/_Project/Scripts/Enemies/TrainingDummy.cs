using Firstgame.Combat;
using UnityEngine;

namespace Firstgame.Enemies
{
    /// <summary>Unkillable target for testing attacks. Flashes and shakes when hit and counts hits.</summary>
    public class TrainingDummy : MonoBehaviour, IDamageable
    {
        [SerializeField] SpriteRenderer body;
        [SerializeField] Color flashColor = Color.white;
        [SerializeField] float flashTime = 0.08f;
        [SerializeField] float shakeDistance = 0.12f;
        [SerializeField] float shakeTime = 0.1f;

        Color baseColor;
        Vector3 basePosition;
        float lastHitTime = -999f;
        Vector2 lastHitDirection;
        int hits;

        void Awake()
        {
            if (body == null) return;
            baseColor = body.color;
            basePosition = body.transform.localPosition;
        }

        public void TakeHit(HitInfo hit)
        {
            hits++;
            lastHitTime = Time.time;
            lastHitDirection = hit.Direction;
        }

        void Update()
        {
            if (body == null) return;

            float t = Time.time - lastHitTime;
            body.color = t < flashTime ? flashColor : baseColor;

            if (t < shakeTime)
            {
                float k = 1f - t / shakeTime;
                body.transform.localPosition = basePosition + (Vector3)(lastHitDirection * (shakeDistance * k));
            }
            else
            {
                body.transform.localPosition = basePosition;
            }
        }

        void OnGUI()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 screen = cam.WorldToScreenPoint(transform.position + Vector3.up * 1.4f);
            if (screen.z < 0f) return;
            GUI.Label(new Rect(screen.x - 30f, Screen.height - screen.y - 12f, 80f, 24f), $"hits: {hits}");
        }
    }
}
