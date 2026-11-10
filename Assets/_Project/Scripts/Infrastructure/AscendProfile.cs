using System;
using Ascend.Domain;
using UnityEngine;

namespace Ascend.Infrastructure
{
    /// <summary>
    /// The Ascend's numbers in an asset, with sliders to change them in Play: which ceilings can
    /// be crossed (the rules), how it rises (speed and timings) and what an attempt that fails looks like.
    /// Data only: it doesn't know which mode uses them.
    /// Each change in the inspector notifies with <see cref="Changed"/>, and whoever uses it picks up the new rules.
    /// </summary>
    [CreateAssetMenu(menuName = "Ascend/Ascend profile", fileName = "AscendProfile")]
    public sealed class AscendProfile : ScriptableObject
    {
        [Header("Character capsule")]
        [SerializeField, Range(1f, 4f)] float capsuleHeight = 2f;
        [SerializeField, Range(0.2f, 1f)] float capsuleRadius = 0.5f;

        [Header("Can it rise?")]
        [Tooltip("Meters above the crown in which to look for a ceiling.")]
        [SerializeField, Range(0.5f, 20f)] float ceilingReach = 6f;
        [Tooltip("The thickest ceiling that can be crossed, in meters. Floors between levels are 0.5; the rock, 5 or more.")]
        [SerializeField, Range(0.1f, 10f)] float maxThickness = 2f;
        [Tooltip("How much bigger than the character the ghost capsule is, in meters per side.")]
        [SerializeField, Range(0f, 0.5f)] float capsuleMargin = 0.05f;
        [Tooltip("Rays in the beam's ring, besides the central one.")]
        [SerializeField, Range(3, 32)] int beamRays = 8;

        [Header("The ascent")]
        [Tooltip("m/s crossing the ceiling.")]
        [SerializeField, Range(0.5f, 10f)] float speed = 3f;
        [Tooltip("Seconds standing still before rising, while the arm goes up.")]
        [SerializeField, Range(0f, 2f)] float prepTime = 0.4f;
        [Tooltip("Seconds the exit hop lasts.")]
        [SerializeField, Range(0f, 1f)] float exitTime = 0.3f;
        [Tooltip("Meters the hop rises above the top face.")]
        [SerializeField, Range(0f, 2f)] float exitHeight = 0.5f;

        [Header("The failed attempt")]
        [Tooltip("No ceiling: meters it rises in the air before falling.")]
        [SerializeField, Range(0f, 3f)] float jumpHeight = 0.8f;
        [Tooltip("Ceiling too thick: meters the head sinks into the ceiling.")]
        [SerializeField, Range(0f, 1f)] float sink = 0.35f;
        [Tooltip("Ceiling too thick: seconds stuck, shaking.")]
        [SerializeField, Range(0f, 2f)] float stuckTime = 0.5f;
        [Tooltip("Ceiling too thick: m/s with which the ceiling ejects it downward.")]
        [SerializeField, Range(0f, 10f)] float ejectSpeed = 4f;
        [Tooltip("Does not fit: meters the head peeks above the top face.")]
        [SerializeField, Range(0f, 1.5f)] float peekHeight = 0.6f;
        [Tooltip("Does not fit: seconds with the head peeking before coming back down.")]
        [SerializeField, Range(0f, 2f)] float peekTime = 0.6f;
        [Tooltip("m/s² of the fall when failing.")]
        [SerializeField, Range(1f, 40f)] float gravity = 20f;

        /// <summary>Something was changed in the inspector.</summary>
        public event Action Changed;

        public AscendRules CreateRules() =>
            new AscendRules(capsuleHeight, capsuleRadius, ceilingReach, maxThickness, capsuleMargin, beamRays);

        public AscentParameters CreateParameters() =>
            new AscentParameters(speed, prepTime, exitTime, exitHeight);

        public AttemptParameters CreateAttemptParameters() =>
            new AttemptParameters(jumpHeight, sink, stuckTime, ejectSpeed, peekHeight, peekTime, gravity);

        void OnValidate()
        {
            // The sliders allow a capsule shorter than it is wide; the rules wouldn't accept it.
            capsuleHeight = Mathf.Max(capsuleHeight, 2f * capsuleRadius);
            Changed?.Invoke();
        }
    }
}
