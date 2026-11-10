using System.Collections.Generic;
using Ascend.Application;
using Ascend.Domain;
using UnityEngine;

namespace Ascend.Presentation
{
    /// <summary>
    /// The effects of the game's Ascend (the noclip, being a debug tool, has none):
    /// - When preparing: a ripple on the floor, sparks rising from the feet and Link starts to glow.
    /// - When rising: full glow and a trail. Where the head enters the ceiling, a ripple.
    /// - When coming out on top: another ripple and a burst of sparks, and the glow fades.
    /// - If it fails: when it hits the failure reason, red sparks and the glow turns red; when crossing
    ///   the ceiling back down, a red ripple.
    /// It decides nothing: it follows the ascent or attempt passed in with <see cref="Follow"/> and reacts to its phases
    /// and to when Link crosses the ceiling or the top face. Everything is created by code and hangs from Link;
    /// the particles stay in the world even if Link moves.
    /// </summary>
    [DefaultExecutionOrder(-50)]   // Awake before the arm and the gizmos: that way their pieces don't count as "Link" when glowing
    public sealed class AscendEffects : MonoBehaviour
    {
        [Tooltip("Additive, unlit (Ascend/Effect).")]
        [SerializeField] Shader shader;

        [Header("Colors")]
        [SerializeField] Color ascendColor = new Color(0.45f, 1f, 0.6f);
        [SerializeField] Color failColor = new Color(1f, 0.25f, 0.2f);

        [Header("Link's glow")]
        [Tooltip("Emission intensity at full glow.")]
        [SerializeField, Range(0f, 5f)] float glowIntensity = 1.2f;
        [Tooltip("How fast it turns on and off (per second).")]
        [SerializeField, Range(0.5f, 10f)] float glowSpeed = 4f;

        [Header("Particles")]
        [SerializeField, Range(0f, 200f)] float sparksPerSecond = 60f;
        [SerializeField, Range(0f, 300f)] float trailPerSecond = 120f;
        [SerializeField, Range(0, 150)] int burstParticles = 50;

        [Header("Ripples")]
        [Tooltip("Meters a ripple measures when fully open.")]
        [SerializeField, Range(0.5f, 4f)] float rippleRadius = 1.4f;
        [SerializeField, Range(0.1f, 2f)] float rippleDuration = 0.6f;

        const float BurstHeight = 0.3f;   // the exit burst, slightly above the feet

        CharacterController body;
        Transform root;
        Material particleMaterial, rippleMaterial;
        ParticleSystem sparks, trail, burst;
        readonly List<AscendRipple> ripples = new List<AscendRipple>();

        // Link's glow: his materials (copies) with the emission they came with.
        readonly List<Material> linkMaterials = new List<Material>();
        readonly List<Color> originalEmission = new List<Color>();
        float glow, targetGlow;
        Color glowColor;

        // What is being followed.
        object current;   // the Ascent or the FailedAttempt
        Vector3 feetBefore;
        bool rejectionSeen;

        /// <summary>Called by the dungeon generator when assembling the scene.</summary>
        public void Configure(Shader shader) => this.shader = shader;

        /// <summary>
        /// Every frame: the ascent or attempt in progress (or both null if there's none) and the evaluation that
        /// decided it, which provides the ceiling and the top face.
        /// </summary>
        public void Follow(Ascent ascent, FailedAttempt attempt, AscendEvaluation evaluation)
        {
            object now = (object)ascent ?? attempt;
            if (now != current)
            {
                current = now;
                if (now != null) Begin(evaluation);
            }
            if (now == null || evaluation == null)
            {
                SetRate(sparks, 0f);
                SetRate(trail, 0f);
                targetGlow = 0f;
                return;
            }

            Vector3 feet = (ascent != null ? ascent.Feet : attempt.Feet).ToUnity();
            bool preparing = ascent != null ? ascent.Phase == AscentPhase.Preparing : attempt.Phase == AttemptPhase.Preparing;
            bool rising = ascent != null ? ascent.Phase == AscentPhase.Rising : attempt.Phase == AttemptPhase.Rising;
            bool rejected = attempt != null && attempt.Rejected;

            SetRate(sparks, preparing || rising ? sparksPerSecond : 0f);
            SetRate(trail, rising ? trailPerSecond : 0f);
            Crossings(ascent != null, feetBefore, feet, evaluation);

            if (rejected && !rejectionSeen)
            {
                rejectionSeen = true;
                Burst(feet + Vector3.up * Height, failColor);
            }

            glowColor = rejected ? failColor : ascendColor;
            if (preparing) targetGlow = 0.5f;
            else if (ascent != null && ascent.Phase == AscentPhase.Exiting) targetGlow = 0.4f;
            else if (attempt != null && attempt.Phase == AttemptPhase.Descending) targetGlow = 0.3f;
            else targetGlow = 1f;

            feetBefore = feet;
        }

        void Begin(AscendEvaluation evaluation)
        {
            rejectionSeen = false;
            if (evaluation == null) return;
            feetBefore = evaluation.Feet.ToUnity();
            Ripple(feetBefore + Vector3.up * 0.03f, ascendColor, 0.8f);
        }

        /// <summary>Ripples when crossing the ceiling (with the head) and the top face (with the feet, or with the head when peeking).</summary>
        void Crossings(bool isAscent, Vector3 before, Vector3 now, AscendEvaluation evaluation)
        {
            float height = Height;
            if (evaluation.Ceiling.HasValue)
            {
                Vector3 ceiling = evaluation.Ceiling.Value.ToUnity();
                Vector3 atCeiling = new Vector3(now.x, ceiling.y - 0.03f, now.z);   // just below, so it can be seen from underneath
                if (before.y + height < ceiling.y && now.y + height >= ceiling.y) Ripple(atCeiling, ascendColor, 1f);
                if (before.y + height >= ceiling.y && now.y + height < ceiling.y) Ripple(atCeiling, failColor, 1f);
            }
            if (evaluation.Surface.HasValue)
            {
                float top = evaluation.Surface.Value.Y;
                Vector3 atSurface = new Vector3(now.x, top + 0.03f, now.z);
                if (isAscent && before.y < top && now.y >= top)
                {
                    Ripple(atSurface, ascendColor, 1f);
                    Burst(new Vector3(now.x, top + BurstHeight, now.z), ascendColor);
                }
                // The attempt that doesn't fit only peeks its head: the ripple, smaller.
                if (!isAscent && before.y + height < top && now.y + height >= top) Ripple(atSurface, ascendColor, 0.6f);
            }
        }

        float Height => body != null ? body.height : 2f;

        // ------------------------------------------------------------------ setup

        void Awake()
        {
            body = GetComponent<CharacterController>();
            if (shader == null) shader = Shader.Find("Ascend/Effect");
            particleMaterial = new Material(shader);
            rippleMaterial = new Material(shader);
            rippleMaterial.SetFloat("_Shape", 1f);

            SetupGlow();   // before creating anything: the effects' pieces must not glow

            root = new GameObject("AscendEffects").transform;
            root.SetParent(transform, false);
            float bottom = body != null ? body.center.y - body.height / 2f : -1f;   // the feet, relative to the pivot
            sparks = CreateSparks(new Vector3(0f, bottom, 0f));
            trail = CreateTrail(body != null ? body.center : Vector3.zero);
            burst = CreateBurst();
        }

        void LateUpdate()
        {
            glow = Mathf.MoveTowards(glow, targetGlow, glowSpeed * Time.deltaTime);
            Color extra = glowColor * (glowIntensity * glow);
            for (int i = 0; i < linkMaterials.Count; i++)
                linkMaterials[i].SetColor("_EmissionColor", originalEmission[i] + extra);
        }

        /// <summary>Copies of the materials of Link (and his accessories) with emission on, so he can glow.</summary>
        void SetupGlow()
        {
            foreach (var render in GetComponentsInChildren<Renderer>())
            {
                if (!(render is MeshRenderer) && !(render is SkinnedMeshRenderer)) continue;
                foreach (var material in render.materials)   // .materials makes copies just for this Link
                {
                    if (!material.HasProperty("_EmissionColor")) continue;
                    // The one it came with, only if it was on (otherwise its color wasn't visible).
                    originalEmission.Add(material.IsKeywordEnabled("_EMISSION") ? material.GetColor("_EmissionColor") : Color.black);
                    material.EnableKeyword("_EMISSION");
                    linkMaterials.Add(material);
                }
            }
        }

        void SetRate(ParticleSystem system, float perSecond)
        {
            var emission = system.emission;
            emission.rateOverTime = perSecond;
        }

        void Ripple(Vector3 point, Color color, float scale)
        {
            AscendRipple free = null;
            foreach (var ripple in ripples)
                if (ripple.Free) { free = ripple; break; }
            if (free == null)
            {
                free = AscendRipple.Create(root, rippleMaterial);
                ripples.Add(free);
            }
            free.Launch(point, color, rippleRadius * scale, rippleDuration);
        }

        void Burst(Vector3 point, Color color)
        {
            var parameters = new ParticleSystem.EmitParams
            {
                position = point,
                applyShapeToPosition = true,
                startColor = color,
            };
            burst.Emit(parameters, burstParticles);
        }

        /// <summary>Sparks rising from a circle at Link's feet.</summary>
        ParticleSystem CreateSparks(Vector3 position)
        {
            var system = NewSystem("Sparks", position);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.startColor = ascendColor;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.5f;
            shape.rotation = new Vector3(-90f, 0f, 0f);   // the circle lying flat, emitting upward
            system.Play();
            return system;
        }

        /// <summary>The trail: big dots around the body that stay behind when rising and shrink.</summary>
        ParticleSystem CreateTrail(Vector3 position)
        {
            var system = NewSystem("Trail", position);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);
            main.startColor = ascendColor;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.4f;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            system.Play();
            return system;
        }

        /// <summary>Single bursts, one per call to <see cref="Burst"/>: sparks in every direction that fall a little.</summary>
        ParticleSystem CreateBurst()
        {
            var system = NewSystem("Burst", Vector3.zero);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.gravityModifier = 0.4f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.4f;
            system.Play();
            return system;
        }

        /// <summary>A particle system in the world, not emitting until told, that fades at the end of its life.</summary>
        ParticleSystem NewSystem(string name, Vector3 position)
        {
            var obj = new GameObject(name);
            obj.SetActive(false);   // so it doesn't start emitting with the default values
            obj.transform.SetParent(root, false);
            obj.transform.localPosition = position;
            var system = obj.AddComponent<ParticleSystem>();
            var main = system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;   // they stay behind when Link rises
            main.maxParticles = 500;
            var emission = system.emission;
            emission.rateOverTime = 0f;
            // They fade at the end of their life.
            var color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var render = obj.GetComponent<ParticleSystemRenderer>();
            render.sharedMaterial = particleMaterial;
            render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            render.receiveShadows = false;
            obj.SetActive(true);
            return system;
        }

        void OnDestroy()
        {
            // Nobody else cleans up what's created by code.
            if (particleMaterial != null) Destroy(particleMaterial);
            if (rippleMaterial != null) Destroy(rippleMaterial);
            foreach (var material in linkMaterials)
                if (material != null) Destroy(material);
        }
    }
}
