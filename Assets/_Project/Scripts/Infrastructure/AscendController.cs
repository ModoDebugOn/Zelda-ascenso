using Ascend.Application;
using Ascend.Domain;
using Ascend.Presentation;
using UnityEngine;

namespace Ascend.Infrastructure
{
    /// <summary>
    /// Puts the Ascend on Link. It doesn't know which mode it has (playable or noclip): it's injected with
    /// <see cref="Configure"/> and it only asks "can it rise from here?".
    /// - Not rising: it evaluates every frame (for the gizmos' preview) and, when E is pressed, if it
    ///   can, the ascent begins; if not, it tries and you can see why it can't (<see cref="FailedAttempt"/>).
    /// - Rising or trying: it turns off the physics capsule (otherwise it would collide with the ceiling it's crossing), freezes
    ///   movement, raises the Zonai arm and places Link wherever the ascent says. When it finishes, it restores everything.
    /// - R: Link returns to where the scene started, even mid-ascent or stuck in the rock.
    /// - If Link has <see cref="AscendGizmos"/>, it passes them the evaluation and the keys for their layers.
    /// - If it has <see cref="AscendEffects"/>, it passes them the ascent or attempt in progress (not the noclip's: it has no effects).
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(LinkController))]
    public sealed class AscendController : MonoBehaviour
    {
        IAscendMode mode;
        AscentParameters parameters;
        AttemptParameters attemptParameters;
        CharacterController body;
        LinkController movement;
        AscendArm arm;
        AscendGizmos gizmos;
        AscendEffects effects;
        Ascent ascent;
        FailedAttempt attempt;
        Vector3 startPosition;
        Quaternion startRotation;

        public IAscendMode Mode => mode;

        /// <summary>The last thing the mode said from Link's feet (updated while not rising).</summary>
        public AscendEvaluation LastEvaluation { get; private set; }

        /// <summary>Where Link's feet are: the pivot is at the center of the capsule.</summary>
        System.Numerics.Vector3 Feet => (transform.position + body.center + Vector3.down * (body.height / 2f)).ToNumerics();

        /// <summary>
        /// Tells it which mode to use, how to rise and what an attempt that fails looks like. It can be changed at any
        /// time, except in the middle of an ascent or an attempt.
        /// </summary>
        public void Configure(IAscendMode mode, AscentParameters parameters, AttemptParameters attemptParameters)
        {
            this.mode = mode;
            this.parameters = parameters;
            this.attemptParameters = attemptParameters;
        }

        void Awake()
        {
            body = GetComponent<CharacterController>();
            movement = GetComponent<LinkController>();
            arm = GetComponent<AscendArm>();   // optional: without it, it rises anyway
            gizmos = GetComponent<AscendGizmos>(); // optional: without it, nothing is drawn
            effects = GetComponent<AscendEffects>();   // optional: without it, it rises with no effects
            startPosition = transform.position;
            startRotation = transform.rotation;
        }

        void Update()
        {
            if (DemoInput.RestartPressed) ResetToStart();
            int layer = DemoInput.LayerPressed;
            if (layer != 0 && gizmos != null) gizmos.ToggleLayer(layer);
            if (mode == null) return;

            if (ascent != null)
            {
                Advance();
                return;
            }
            if (attempt != null)
            {
                AdvanceAttempt();
                return;
            }

            LastEvaluation = mode.Evaluate(Feet);
            if (!DemoInput.AscendPressed) return;
            // The noclip never says no: only the game's Ascend can fail.
            if (LastEvaluation.IsValid) Begin();
            else BeginAttempt();
        }

        void LateUpdate()
        {
            // While rising or trying, the evaluation doesn't change: the gizmos show the one that decided it.
            if (gizmos != null && mode != null && LastEvaluation != null) gizmos.Show(LastEvaluation, mode.Kind);
            if (effects != null) effects.Follow(mode != null && mode.Kind == AscendKind.Playable ? ascent : null, attempt, LastEvaluation);
        }

        void Begin()
        {
            ascent = new Ascent(LastEvaluation, parameters);
            TakeControl();
            // The arm belongs to the game's Ascend; the debug tool just rises.
            if (mode.Kind == AscendKind.Playable && arm != null) arm.Raise();
        }

        void BeginAttempt()
        {
            attempt = new FailedAttempt(LastEvaluation, body.height, parameters, attemptParameters);
            TakeControl();
            if (arm != null) arm.Raise();
        }

        void Advance()
        {
            ascent.Advance(Time.deltaTime);
            transform.position += ascent.Feet.ToUnity() - Feet.ToUnity();
            if (ascent.Finished) Finish();
        }

        void AdvanceAttempt()
        {
            attempt.Advance(Time.deltaTime);
            transform.position += attempt.Feet.ToUnity() - Feet.ToUnity();
            // When it hits the failure reason, the arm's rings turn red.
            if (attempt.Rejected && arm != null) arm.Fail();
            if (attempt.Finished) Finish();
        }

        /// <summary>No physics capsule or movement: the ascent or the attempt moves Link.</summary>
        void TakeControl()
        {
            body.enabled = false;
            movement.Frozen = true;
        }

        void Finish()
        {
            ascent = null;
            attempt = null;
            body.enabled = true;
            movement.Frozen = false;
            if (arm != null) arm.Lower();
        }

        void ResetToStart()
        {
            if (ascent != null || attempt != null) Finish();
            // With the capsule on, Unity won't let a CharacterController teleport: it's turned off for a moment.
            body.enabled = false;
            transform.SetPositionAndRotation(startPosition, startRotation);
            body.enabled = true;
        }
    }
}
