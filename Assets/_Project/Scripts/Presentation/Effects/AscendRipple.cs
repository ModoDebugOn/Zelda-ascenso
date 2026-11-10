using UnityEngine;

namespace Ascend.Presentation
{
    /// <summary>
    /// A ripple on a surface (the ceiling Link enters through, the floor he comes out of): a flat ring that
    /// opens and fades, like throwing a stone into water. It hangs from Link, but stays still at its point
    /// in the world even if Link moves. When done it turns off and can be reused.
    /// </summary>
    public sealed class AscendRipple : MonoBehaviour
    {
        Vector3 point;
        Color color;
        float radius, duration, seconds;
        Renderer render;
        MaterialPropertyBlock block;

        public bool Free => !gameObject.activeSelf;

        public static AscendRipple Create(Transform parent, Material material)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(quad.GetComponent<Collider>());   // it's only seen: so it doesn't get in the Ascend's way
            quad.name = "Ripple";
            quad.transform.SetParent(parent, false);
            var ripple = quad.AddComponent<AscendRipple>();
            ripple.render = quad.GetComponent<Renderer>();
            ripple.render.sharedMaterial = material;
            ripple.render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ripple.render.receiveShadows = false;
            ripple.block = new MaterialPropertyBlock();
            quad.SetActive(false);
            return ripple;
        }

        /// <param name="radius">Meters it measures when fully open.</param>
        public void Launch(Vector3 point, Color color, float radius, float duration)
        {
            this.point = point;
            this.color = color;
            this.radius = radius;
            this.duration = Mathf.Max(duration, 0.01f);
            seconds = 0f;
            gameObject.SetActive(true);
            Place();
        }

        void LateUpdate()
        {
            seconds += Time.deltaTime;
            if (seconds >= duration)
            {
                gameObject.SetActive(false);
                return;
            }
            Place();
        }

        void Place()
        {
            float s = seconds / duration;                  // from 0 to 1
            float opened = 1f - Mathf.Pow(1f - s, 3f);   // it opens fast and slows down at the end
            // Lying flat (a Quad faces Z), at its point even if Link has moved.
            transform.SetPositionAndRotation(point, Quaternion.Euler(90f, 0f, 0f));
            float parent = transform.parent != null ? transform.parent.lossyScale.x : 1f;
            transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 2f * radius, opened) / parent;

            Color now = color;
            now.a *= 1f - s;
            block.SetColor("_BaseColor", now);
            block.SetFloat("_Shape", 1f);
            render.SetPropertyBlock(block);
        }
    }
}
