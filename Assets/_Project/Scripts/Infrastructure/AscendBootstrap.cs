using Ascend.Application;
using Ascend.Domain;
using UnityEngine;

namespace Ascend.Infrastructure
{
    /// <summary>
    /// The demo's composition root: the only place where the Ascend's pieces are created and connected.
    /// It creates the physics world and the two modes (the playable Ascend and the debug noclip) and injects
    /// one into Link. N switches mode: the video's before and after with the same E key.
    ///
    /// The numbers come from the profile; if they're changed in Play, the Ascend uses them right away.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class AscendBootstrap : MonoBehaviour
    {
        [SerializeField] AscendController link;
        [SerializeField] AscendProfile profile;
        [Tooltip("Layers the rays and the ghost capsule collide with.")]
        [SerializeField] LayerMask layers = ~0;
        [SerializeField] bool startInNoclip;

        [Header("Noclip")]
        [Tooltip("Meters the noclip rises each time (a dungeon level is 5 high).")]
        [SerializeField, Range(0.5f, 20f)] float noclipDistance = 5f;

        PlayableAscend playable;
        DebugNoclip noclip;

        /// <summary>Called by the dungeon generator when assembling the scene.</summary>
        public void Configure(AscendController link, AscendProfile profile)
        {
            this.link = link;
            this.profile = profile;
        }

        void Awake()
        {
            var world = new UnityPhysicsWorld(layers);
            playable = new PlayableAscend(world, profile.CreateRules());
            noclip = new DebugNoclip(noclipDistance);
            Inject(startInNoclip ? (IAscendMode)noclip : playable);
        }

        void OnEnable() => profile.Changed += OnProfileChanged;

        void OnDisable() => profile.Changed -= OnProfileChanged;

        void Update()
        {
            if (DemoInput.SwitchModePressed)
                Inject(link.Mode == playable ? (IAscendMode)noclip : playable);
        }

        void Inject(IAscendMode mode) => link.Configure(mode, ParametersFor(mode), profile.CreateAttemptParameters());

        /// <summary>
        /// Both rise at the same speed; the noclip, without raising the arm or hopping at the exit:
        /// it's a debug tool, not a game ability.
        /// </summary>
        AscentParameters ParametersFor(IAscendMode mode)
        {
            AscentParameters fromProfile = profile.CreateParameters();
            return mode == noclip ? new AscentParameters(fromProfile.Speed, 0f, 0f, 0f) : fromProfile;
        }

        void OnProfileChanged()
        {
            if (playable == null) return;   // it hasn't started yet
            playable.Rules = profile.CreateRules();
            Inject(link.Mode);
        }

        void OnValidate()
        {
            if (noclip != null) noclip.Distance = noclipDistance;
        }
    }
}
