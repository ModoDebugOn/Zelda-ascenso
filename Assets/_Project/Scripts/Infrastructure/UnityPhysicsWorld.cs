using Ascend.Application;
using Ascend.Presentation;
using UnityEngine;

namespace Ascend.Infrastructure
{
    /// <summary>
    /// The Ascend's questions answered with Unity's physics. It's the only place where the logic
    /// touches the engine: everything else talks to <see cref="IPhysicsWorld"/>.
    ///
    /// Triggers are ignored (they aren't walls). Link himself isn't in the way: the beam rays coming
    /// from inside his capsule don't see it, and the ghost capsule is checked far from him, above the ceiling.
    /// </summary>
    public sealed class UnityPhysicsWorld : IPhysicsWorld
    {
        readonly LayerMask layers;

        /// <param name="layers">Layers the rays and the ghost capsule collide with.</param>
        public UnityPhysicsWorld(LayerMask layers) => this.layers = layers;

        public bool CastRay(System.Numerics.Vector3 origin, System.Numerics.Vector3 direction, float distance,
            out System.Numerics.Vector3 hitPoint)
        {
            if (Physics.Raycast(origin.ToUnity(), direction.ToUnity(), out RaycastHit hit, distance, layers, QueryTriggerInteraction.Ignore))
            {
                hitPoint = hit.point.ToNumerics();
                return true;
            }
            hitPoint = default;
            return false;
        }

        public bool IsCapsuleFree(System.Numerics.Vector3 feet, float radius, float height)
        {
            // Unity defines the capsule by the centers of its two spheres, not by the feet and the height.
            Vector3 bottom = feet.ToUnity() + Vector3.up * radius;
            Vector3 top = feet.ToUnity() + Vector3.up * (height - radius);
            return !Physics.CheckCapsule(bottom, top, radius, layers, QueryTriggerInteraction.Ignore);
        }
    }
}
