using UnityEngine;

namespace Firstgame.Core
{
    /// <summary>
    /// Game-feel effects in one place: small pixel particle bursts (hit sparks, dust, pickup
    /// sparkles, enemy death puffs). Put one in the scene; other scripts call the static
    /// methods, which do nothing if there isn't one.
    /// </summary>
    public class Feedback : MonoBehaviour
    {
        [Tooltip("Material for the particles (a sprite shader); the level builder assigns it.")]
        [SerializeField] Material particleMaterial;

        static Feedback instance;

        ParticleSystem sparks;
        ParticleSystem dust;
        ParticleSystem glitter;
        ParticleSystem puff;

        const float Px = 1f / 16f; // one pixel in units

        void Awake()
        {
            instance = this;

            sparks = MakeSystem("Hit Sparks", 0.18f, 0.35f, 7f, 14f, 1, 2, 0f, 20);
            dust = MakeSystem("Dust", 0.25f, 0.45f, 0.6f, 2.2f, 1, 3, -0.6f, 10);
            glitter = MakeSystem("Glitter", 0.3f, 0.6f, 1.5f, 4f, 1, 1, 0.3f, 10);
            puff = MakeSystem("Puff", 0.35f, 0.6f, 1.5f, 4.5f, 2, 3, -0.3f, 10);
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        // ---------- Public API ----------

        /// <summary>Sparks flying out of a hit, mostly along <paramref name="direction"/>.</summary>
        public static void HitSparks(Vector2 position, Vector2 direction, Color color)
        {
            if (instance == null) return;
            for (int i = 0; i < 9; i++)
            {
                Vector2 dir = (direction.normalized + Random.insideUnitCircle * 1.1f).normalized;
                Emit(instance.sparks, position, dir * Random.Range(5f, 12f), i % 3 == 0 ? Color.white : color);
            }
        }

        /// <summary>A puff of dust at the feet: landing, jumping, rolling.</summary>
        public static void Dust(Vector2 feet, int count = 6, float spread = 1f)
        {
            if (instance == null) return;
            Color c = new(0.62f, 0.58f, 0.56f, 0.9f);
            for (int i = 0; i < count; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                var velocity = new Vector2(side * Random.Range(0.8f, 2.6f) * spread, Random.Range(0.2f, 1.2f));
                Emit(instance.dust, feet + new Vector2(side * Random.Range(0f, 0.3f), 0.05f), velocity, c);
            }
        }

        /// <summary>A directional trail of dust behind a roll.</summary>
        public static void DustTrail(Vector2 feet, int facing)
        {
            if (instance == null) return;
            Color c = new(0.62f, 0.58f, 0.56f, 0.9f);
            for (int i = 0; i < 4; i++)
                Emit(instance.dust, feet, new Vector2(-facing * Random.Range(1f, 3f), Random.Range(0.3f, 1.4f)), c);
        }

        /// <summary>Twinkles, e.g. when a gem is picked up or a checkpoint is lit.</summary>
        public static void Glitter(Vector2 position, Color color, int count = 10)
        {
            if (instance == null) return;
            for (int i = 0; i < count; i++)
                Emit(instance.glitter, position, Random.insideUnitCircle.normalized * Random.Range(1.5f, 4f), i % 3 == 0 ? Color.white : color);
        }

        /// <summary>A bigger cloud, e.g. when an enemy dies.</summary>
        public static void Puff(Vector2 position, Color color, int count = 14)
        {
            if (instance == null) return;
            for (int i = 0; i < count; i++)
                Emit(instance.puff, position + Random.insideUnitCircle * 0.3f, Random.insideUnitCircle * 3.5f + Vector2.up, color);
        }

        // ---------- Particles ----------

        static void Emit(ParticleSystem system, Vector2 position, Vector2 velocity, Color color)
        {
            if (system == null) return;
            var p = new ParticleSystem.EmitParams
            {
                position = new Vector3(position.x, position.y, 0f),
                velocity = velocity,
                startColor = color,
                applyShapeToPosition = false,
            };
            system.Emit(p, 1);
        }

        /// <summary>
        /// A world-space system that only emits when told to. Sizes are whole pixels; particles
        /// slow down (drag) and fall or rise (gravity) and shrink away.
        /// </summary>
        ParticleSystem MakeSystem(string systemName, float minLife, float maxLife, float minSpeed, float maxSpeed,
            int minPixels, int maxPixels, float gravity, int sortingOrder)
        {
            var go = new GameObject(systemName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;            // keeps playing (emitting nothing) so Emit() particles always simulate
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minPixels * Px, maxPixels * Px);
            main.gravityModifier = gravity;
            main.maxParticles = 300;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;

            ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = 6f;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;

            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortingOrder = sortingOrder;
            if (particleMaterial != null) r.sharedMaterial = particleMaterial;

            ps.Play();
            return ps;
        }
    }
}
