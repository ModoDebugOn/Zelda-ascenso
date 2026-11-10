using System.Numerics;

namespace Ascend.Application
{
    /// <summary>
    /// The two questions the Ascend asks the world. Application defines it (what it needs) and
    /// Infrastructure implements it with Unity's physics; in the tests, a hand-made world of boxes.
    /// That way the Ascend logic knows nothing about Unity and can be tested without opening it.
    /// </summary>
    public interface IPhysicsWorld
    {
        /// <summary>
        /// Casts a ray and says where it hits first. As in Unity, a ray that starts inside a
        /// solid doesn't hit that solid: it goes through without seeing it (this is where "ceiling too thick" comes from).
        /// </summary>
        /// <param name="direction">Direction of the ray, of length 1.</param>
        /// <param name="hitPoint">The point of impact; if it doesn't hit, it is meaningless.</param>
        /// <returns>True if it hits something before traveling <paramref name="distance"/>.</returns>
        bool CastRay(Vector3 origin, Vector3 direction, float distance, out Vector3 hitPoint);

        /// <summary>Does a vertical capsule with its feet at <paramref name="feet"/> fit without touching anything?</summary>
        bool IsCapsuleFree(Vector3 feet, float radius, float height);
    }
}
