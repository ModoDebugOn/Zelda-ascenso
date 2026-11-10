using System.Collections.Generic;
using UnityEngine;

namespace Ascend.Presentation
{
    /// <summary>
    /// The dungeon cut open like a scale model. The camera's near plane is the cut: nothing in front of it is drawn, and
    /// because nothing is switched off, every wall and all the rock go on casting shadows as usual.
    /// Cutting solids leaves them hollow, so their cut face is painted in two steps (Ascend/Section Stencil and
    /// Ascend/Section Cap), first the rock and then the masonry (walls and floors), each in its own color.
    /// While it's on, Link is drawn after the cut face: that way he's still visible when he's inside the rock.
    /// The solids are read from the BoxColliders, so it always matches what the Ascend's rays see.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class SectionView : MonoBehaviour
    {
        const int RockCountQueue = 2600, RockCapQueue = 2601, MasonryCountQueue = 2602, MasonryCapQueue = 2603;
        const int LinkQueue = 2800;       // after the cut faces, before the gizmos and the texts
        const float CanvasGap = 0.05f;    // in front of the cut, so the screen texts aren't cut too

        static readonly HashSet<string> RockNames = new HashSet<string> { "Rock", "Top", "Side", "Base" };

        [Header("Cut faces")]
        [SerializeField] Color rockColor = new Color(0.17f, 0.155f, 0.15f);
        [SerializeField] Color rockHatch = new Color(0.25f, 0.23f, 0.21f);
        [SerializeField] Color masonryColor = new Color(0.40f, 0.35f, 0.28f);

        [Header("Lighting while cut")]
        [Tooltip("The rooms are lit for the game, not to be looked at from the side: this lifts the shadows.")]
        [SerializeField] Color ambient = new Color(0.42f, 0.42f, 0.48f);
        [Tooltip("Light that goes with Link, on the camera's side, so his colors can be read.")]
        [SerializeField, Range(0f, 30f)] float linkLight = 1.5f;

        Camera cam;
        Transform target;
        Transform root;
        Transform capRock, capMasonry;
        Light fill;
        Material rockCount, masonryCount, rockCap, masonryCap;
        readonly List<Material> linkMaterials = new List<Material>();
        float defaultNear;
        Color defaultAmbient;
        float defaultFog;
        bool built;
        bool linkRaised;

        /// <summary>Called once by the camera: whom to keep visible and light.</summary>
        public void Configure(Transform target) => this.target = target;

        void Awake()
        {
            cam = GetComponent<Camera>();
            defaultNear = cam.nearClipPlane;
            defaultAmbient = RenderSettings.ambientLight;
            defaultFog = RenderSettings.fogDensity;
        }

        /// <summary>Called by the camera after it moves, every frame.</summary>
        /// <param name="amount">0 = no section, 1 = fully in section.</param>
        /// <param name="cut">Distance from the camera to the cut, in meters.</param>
        public void Apply(float amount, float cut)
        {
            bool on = amount > 0.001f;
            if (on && !built) Build();
            if (built) root.gameObject.SetActive(on);

            cam.nearClipPlane = on ? Mathf.Lerp(defaultNear, cut, amount) : defaultNear;
            RaiseLink(on);
            KeepCanvasesInFront();

            RenderSettings.ambientLight = Color.Lerp(defaultAmbient, ambient, amount);
            RenderSettings.fogDensity = Mathf.Lerp(defaultFog, 0f, amount);
            if (!on) return;

            PlaceCap(capRock);
            PlaceCap(capMasonry);

            // In front of Link, toward the camera and a little above: lights his face, not the far wall.
            fill.intensity = linkLight * amount;
            fill.transform.position = target.position - transform.forward * 2.2f + Vector3.up * 0.1f;
        }

        /// <summary>Just past the cut and exactly as big as the image.</summary>
        void PlaceCap(Transform cap)
        {
            float distance = cam.nearClipPlane + 0.02f;
            float height = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            cap.SetPositionAndRotation(transform.position + transform.forward * distance, transform.rotation);
            cap.localScale = new Vector3(height * cam.aspect * 1.02f, height * 1.02f, 1f);
        }

        /// <summary>The canvases drawn by this camera would fall in front of the cut, where nothing is drawn.</summary>
        void KeepCanvasesInFront()
        {
            foreach (var canvas in FindObjectsByType<Canvas>())
                if (canvas.renderMode == RenderMode.ScreenSpaceCamera && canvas.worldCamera == cam)
                    canvas.planeDistance = cam.nearClipPlane + CanvasGap;
        }

        void RaiseLink(bool on)
        {
            if (on == linkRaised) return;
            linkRaised = on;
            if (on) FindLinkMaterials();
            foreach (var material in linkMaterials)
                if (material != null) material.renderQueue = on ? LinkQueue : -1;
        }

        /// <summary>Only his solid parts: the gizmos and effects already draw after the cut.</summary>
        void FindLinkMaterials()
        {
            linkMaterials.Clear();
            foreach (var part in target.GetComponentsInChildren<Renderer>(true))
            {
                // Asking for .materials makes a copy: never on the gizmos, which keep changing their own material's color.
                if (part.sharedMaterial == null || part.sharedMaterial.renderQueue > 2500) continue;
                linkMaterials.AddRange(part.materials);
            }
        }

        void Build()
        {
            built = true;
            root = new GameObject("Section view").transform;

            var count = Shader.Find("Ascend/Section Stencil");
            var capShader = Shader.Find("Ascend/Section Cap");
            rockCount = new Material(count) { renderQueue = RockCountQueue };
            masonryCount = new Material(count) { renderQueue = MasonryCountQueue };
            rockCap = CapMaterial(capShader, rockColor, rockHatch, 0.45f, RockCapQueue);
            masonryCap = CapMaterial(capShader, masonryColor, masonryColor, 0f, MasonryCapQueue);

            var unitCube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            foreach (var box in FindObjectsByType<BoxCollider>())
            {
                if (box.transform.IsChildOf(target)) continue;
                var solid = NewRenderer("Solid", unitCube, RockNames.Contains(box.name) ? rockCount : masonryCount).transform;
                solid.SetPositionAndRotation(box.transform.TransformPoint(box.center), box.transform.rotation);
                solid.localScale = Vector3.Scale(box.size, box.transform.lossyScale);
            }

            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            capRock = NewRenderer("Rock cut", quad, rockCap).transform;
            capMasonry = NewRenderer("Masonry cut", quad, masonryCap).transform;

            fill = new GameObject("Link light").AddComponent<Light>();
            fill.transform.SetParent(root, false);
            fill.type = LightType.Point;
            fill.range = 7f;
            fill.color = new Color(1f, 0.96f, 0.9f);
            fill.shadows = LightShadows.None;
        }

        static Material CapMaterial(Shader shader, Color color, Color hatch, float spacing, int queue)
        {
            var material = new Material(shader) { renderQueue = queue };
            material.SetColor("_BaseColor", color);
            material.SetColor("_HatchColor", hatch);
            material.SetFloat("_HatchSpacing", spacing);
            return material;
        }

        GameObject NewRenderer(string name, Mesh mesh, Material material)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(root, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var render = part.GetComponent<MeshRenderer>();
            render.sharedMaterial = material;
            render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            render.receiveShadows = false;
            return part;
        }

        void OnDisable()
        {
            if (cam != null) cam.nearClipPlane = defaultNear;
            RenderSettings.ambientLight = defaultAmbient;
            RenderSettings.fogDensity = defaultFog;
            RaiseLink(false);
        }

        void OnDestroy()
        {
            foreach (var material in new[] { rockCount, masonryCount, rockCap, masonryCap })
                if (material != null) Destroy(material);
            if (root != null) Destroy(root.gameObject);
        }
    }
}
