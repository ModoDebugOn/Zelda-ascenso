using System;
using System.Collections.Generic;
using System.Numerics;
using Ascend.Application;

namespace Ascend.Tests
{
    /// <summary>
    /// A fake world for the tests: axis-aligned boxes, no Unity. It meets the same contract as
    /// Unity's physics: a ray that starts inside a box doesn't see it.
    /// </summary>
    sealed class BoxWorld : IPhysicsWorld
    {
        readonly List<(Vector3 min, Vector3 max)> boxes = new List<(Vector3, Vector3)>();

        /// <summary>Adds a box given by its two opposite corners.</summary>
        public BoxWorld Box(Vector3 min, Vector3 max)
        {
            boxes.Add((Vector3.Min(min, max), Vector3.Max(min, max)));
            return this;
        }

        /// <summary>A 20 x 20 m horizontal slab centered on the origin, from <paramref name="bottom"/> to <paramref name="top"/>.</summary>
        public BoxWorld Slab(float bottom, float top) =>
            Box(new Vector3(-10f, bottom, -10f), new Vector3(10f, top, 10f));

        public bool CastRay(Vector3 origin, Vector3 direction, float distance, out Vector3 hitPoint)
        {
            float best = float.MaxValue;
            foreach (var (min, max) in boxes)
            {
                if (Inside(origin, min, max)) continue;   // starts inside: doesn't see it
                if (Intersects(origin, direction, min, max, out float t) && t <= distance && t < best) best = t;
            }
            hitPoint = origin + direction * (best == float.MaxValue ? 0f : best);
            return best != float.MaxValue;
        }

        public bool IsCapsuleFree(Vector3 feet, float radius, float height)
        {
            // The capsule is the vertical segment between the centers of its two spheres, fattened by "radius".
            float y0 = feet.Y + radius, y1 = feet.Y + height - radius;
            foreach (var (min, max) in boxes)
            {
                float dx = Math.Max(0f, Math.Max(min.X - feet.X, feet.X - max.X));
                float dz = Math.Max(0f, Math.Max(min.Z - feet.Z, feet.Z - max.Z));
                float dy = Math.Max(0f, Math.Max(min.Y - y1, y0 - max.Y));
                if (dx * dx + dy * dy + dz * dz < radius * radius) return false;
            }
            return true;
        }

        static bool Inside(Vector3 p, Vector3 min, Vector3 max) =>
            p.X > min.X && p.X < max.X && p.Y > min.Y && p.Y < max.Y && p.Z > min.Z && p.Z < max.Z;

        /// <summary>Ray against box (slab method): the distance at which it enters, if it does.</summary>
        static bool Intersects(Vector3 o, Vector3 d, Vector3 min, Vector3 max, out float input)
        {
            float tMin = 0f, tMax = float.MaxValue;
            for (int axis = 0; axis < 3; axis++)
            {
                float oi = AxisOf(o, axis), di = AxisOf(d, axis);
                float a = AxisOf(min, axis), b = AxisOf(max, axis);
                if (Math.Abs(di) < 1e-8f)
                {
                    if (oi < a || oi > b) { input = 0f; return false; }
                    continue;
                }
                float t1 = (a - oi) / di, t2 = (b - oi) / di;
                if (t1 > t2) (t1, t2) = (t2, t1);
                tMin = Math.Max(tMin, t1);
                tMax = Math.Min(tMax, t2);
                if (tMin > tMax) { input = 0f; return false; }
            }
            input = tMin;
            return true;
        }

        static float AxisOf(Vector3 v, int axis) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;
    }
}
