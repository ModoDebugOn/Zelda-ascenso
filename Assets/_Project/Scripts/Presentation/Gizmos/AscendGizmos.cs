using System.Collections.Generic;
using System.Globalization;
using Ascend.Application;
using Ascend.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Ascend.Presentation
{
    /// <summary>
    /// What the Ascend checks, in plain sight, in four layers that turn on and off to explain it step by step:
    /// 1. Beam: the rays rising from the crown. Yellow up to the ceiling; red up to their reach if they don't find it.
    /// 2. Thickness: the ray going down looking for the top face and a dimension of the ceiling with its meters. Green if it can
    ///    be crossed; red, as far as it looked, if it's too thick.
    /// 3. Ghost capsule: where Link would end up, the size of the check. Green if it fits; red if not.
    ///    With the noclip, gray: it's where it ends up, without having checked anything.
    /// 4. Verdict: above Link, whether it can rise or why not.
    /// The lines and the capsule are drawn on top of everything (they're seen through the rock) and the texts on a canvas
    /// drawn by the camera: that way they appear in the recording. It hangs from Link, so it goes with him.
    /// It computes nothing: it draws the evaluation passed in with <see cref="Show"/>.
    /// </summary>
    [DefaultExecutionOrder(100)]   // after the camera, so the texts stay attached to what they point at
    public sealed class AscendGizmos : MonoBehaviour
    {
        [Tooltip("Unlit and on top of everything (Ascend/Gizmo On Top).")]
        [SerializeField] Shader shader;

        [Header("Layers (keys 1-4; G all)")]
        [SerializeField] bool showBeam = true;
        [SerializeField] bool showThickness = true;
        [SerializeField] bool showGhost = true;
        [SerializeField] bool showVerdict = true;

        [Header("Colors")]
        [SerializeField] Color rayColor = new Color(1f, 0.85f, 0.2f);
        [SerializeField] Color downRayColor = new Color(0.3f, 0.85f, 1f);
        [SerializeField] Color validColor = new Color(0.3f, 1f, 0.45f);
        [SerializeField] Color invalidColor = new Color(1f, 0.25f, 0.2f);
        [SerializeField] Color noclipColor = new Color(0.75f, 0.75f, 0.8f);

        [Header("Appearance")]
        [SerializeField, Range(0.01f, 0.2f)] float lineWidth = 0.04f;
        [SerializeField, Range(0.05f, 0.8f)] float ghostOpacity = 0.3f;
        [Tooltip("Meters to one side of the beam (toward the camera's right) where the thickness dimension goes.")]
        [SerializeField, Range(0f, 2f)] float dimensionOffset = 0.9f;
        [Tooltip("Text size, compared with a 1080p video.")]
        [SerializeField, Range(0.5f, 2f)] float textScale = 1f;

        const float DimensionWidth = 2.5f;   // times the width of the rays
        const float Tick = 0.15f;     // half the width of the small ticks at the ends of the dimension
        const int ThicknessFontSize = 34;
        const int VerdictFontSize = 40;
        const float PortraitScale = 1.5f;      // 9:16 is watched on a phone: bigger texts
        const float LandscapeMargin = 40f;     // free pixels on each side in 16:9
        const float PortraitMargin = 120f;      // in 9:16, more: Instagram's buttons are on the right

        AscendEvaluation evaluation;
        AscendKind kind;
        CharacterController body;
        Camera cam;
        Transform root;
        Material lineMaterial, ghostMaterial;
        readonly List<LineRenderer> beam = new List<LineRenderer>();
        LineRenderer downRay, dimension, bottomTick, topTick;
        Transform ghost;
        Canvas canvas;
        Font font;
        Text thicknessText, verdictText;

        /// <summary>Called by the dungeon generator when assembling the scene.</summary>
        public void Configure(Shader shader) => this.shader = shader;

        /// <summary>What to draw: the last evaluation and its mode. It stays until the next call.</summary>
        public void Show(AscendEvaluation evaluation, AscendKind kind)
        {
            this.evaluation = evaluation;
            this.kind = kind;
        }

        /// <summary>1-4 turns that layer on or off; 5 turns them all off if any is on and, if not, turns them on.</summary>
        public void ToggleLayer(int layer)
        {
            switch (layer)
            {
                case 1: showBeam = !showBeam; break;
                case 2: showThickness = !showThickness; break;
                case 3: showGhost = !showGhost; break;
                case 4: showVerdict = !showVerdict; break;
                case 5:
                    bool turnOn = !(showBeam || showThickness || showGhost || showVerdict);
                    showBeam = showThickness = showGhost = showVerdict = turnOn;
                    break;
            }
        }

        void Awake()
        {
            body = GetComponent<CharacterController>();
            if (shader == null) shader = Shader.Find("Ascend/Gizmo On Top");
            lineMaterial = new Material(shader);   // each line's color is in its vertices
            ghostMaterial = new Material(shader);
            ghostMaterial.SetFloat("_VertexColor", 0f);
            ghostMaterial.SetFloat("_Rim", 0.6f);

            root = new GameObject("AscendGizmos").transform;
            root.SetParent(transform, false);
            downRay = Line("Down ray");
            dimension = Line("Dimension");
            bottomTick = Line("Dimension bottom");
            topTick = Line("Dimension top");
            ghost = CreateGhost();

            CreateCanvas();
            thicknessText = Label("Thickness", TextAnchor.MiddleLeft, new Vector2(0f, 0.5f));
            verdictText = Label("Verdict", TextAnchor.LowerCenter, new Vector2(0.5f, 0f));
            HideAll();
        }

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            PlaceCanvas();
            HideAll();
            if (evaluation == null) return;

            AdjustFontSizes();
            if (showBeam) DrawBeam();
            if (showThickness) DrawThickness();
            if (showGhost) DrawGhost();
            if (showVerdict) DrawVerdict();
        }

        void HideAll()
        {
            foreach (var line in beam) line.enabled = false;
            downRay.enabled = dimension.enabled = bottomTick.enabled = topTick.enabled = false;
            ghost.gameObject.SetActive(false);
            thicknessText.enabled = verdictText.enabled = false;
        }

        // ------------------------------------------------------------------ layers

        void DrawBeam()
        {
            var rays = evaluation.Beam;
            while (beam.Count < rays.Count) beam.Add(Line("Ray " + beam.Count));
            for (int i = 0; i < rays.Count; i++)
            {
                var ray = rays[i];
                Vector3 origin = ray.Origin.ToUnity();
                Trace(beam[i], origin, ray.End.ToUnity(), ray.HitPoint.HasValue ? rayColor : invalidColor);
            }
        }

        /// <summary>
        /// The ray going down and the ceiling dimension. If it found the top face, the dimension measures the ceiling, in green.
        /// If not, the ray started inside the stone and went down to the ceiling seeing nothing: the dimension, in red, only
        /// reaches as far as it looked, and the ceiling is even thicker.
        /// </summary>
        void DrawThickness()
        {
            if (!evaluation.Ceiling.HasValue || !evaluation.DownRayStart.HasValue) return;
            Vector3 ceiling = evaluation.Ceiling.Value.ToUnity();
            Vector3 startAt = evaluation.DownRayStart.Value.ToUnity();
            bool found = evaluation.Surface.HasValue;
            Vector3 top = found ? evaluation.Surface.Value.ToUnity() : startAt;
            Color color = found ? validColor : invalidColor;

            Trace(downRay, startAt, found ? top : ceiling, found ? downRayColor : invalidColor);

            // The dimension, to one side of the beam so the rays don't cover it.
            Vector3 side = Side();
            Vector3 dimensionBottom = ceiling + side * dimensionOffset;
            Vector3 dimensionTop = new Vector3(ceiling.x, top.y, ceiling.z) + side * dimensionOffset;
            Trace(dimension, dimensionBottom, dimensionTop, color, DimensionWidth);
            Trace(bottomTick, dimensionBottom - side * Tick, dimensionBottom + side * Tick, color, DimensionWidth);
            Trace(topTick, dimensionTop - side * Tick, dimensionTop + side * Tick, color, DimensionWidth);

            string meters = found
                ? Meters(evaluation.Thickness.Value)
                : "> " + Meters(evaluation.MaxThickness ?? top.y - ceiling.y);
            Annotate(thicknessText, (dimensionBottom + dimensionTop) / 2f + side * (Tick * 2f), meters, color);
        }

        void DrawGhost()
        {
            if (!evaluation.Surface.HasValue) return;
            float radius, height;
            Color color;
            if (kind == AscendKind.Noclip)
            {
                // The noclip checks nothing: the capsule is Link as he is, where he'll end up.
                radius = body != null ? body.radius : 0.5f;
                height = body != null ? body.height : 2f;
                color = noclipColor;
            }
            else
            {
                if (!evaluation.GhostRadius.HasValue || !evaluation.GhostHeight.HasValue) return;
                radius = evaluation.GhostRadius.Value;
                height = evaluation.GhostHeight.Value;
                color = evaluation.IsValid ? validColor : invalidColor;
            }

            ghost.gameObject.SetActive(true);
            ghost.SetPositionAndRotation(evaluation.Surface.Value.ToUnity() + Vector3.up * (height / 2f), Quaternion.identity);
            // The Unity capsule is 2 high and 1 wide. It's scaled in the world, even if Link were scaled.
            Vector3 parent = root.lossyScale;
            ghost.localScale = new Vector3(2f * radius / parent.x, height / 2f / parent.y, 2f * radius / parent.z);
            color.a = ghostOpacity;
            ghostMaterial.SetColor("_BaseColor", color);
        }

        void DrawVerdict()
        {
            string label;
            Color color;
            if (kind == AscendKind.Noclip)
            {
                label = "Noclip: sin comprobar nada";
                color = noclipColor;
            }
            else
            {
                switch (evaluation.Reason)
                {
                    case FailureReason.None: label = "Se puede subir"; break;
                    case FailureReason.NoCeiling: label = "Sin techo"; break;
                    case FailureReason.CeilingTooThick: label = "Techo demasiado grueso"; break;
                    default: label = "No cabe"; break;
                }
                color = evaluation.IsValid ? validColor : invalidColor;
            }

            // Above Link's head wherever he is now (while rising, the evaluation is still the one from below).
            float height = body != null ? body.height : 2f;
            Vector3 center = body != null ? transform.TransformPoint(body.center) : transform.position;
            Annotate(verdictText, center + Vector3.up * (height / 2f + 0.4f), label, color);
        }

        // ------------------------------------------------------------------ parts

        /// <summary>The camera's right, horizontally.</summary>
        Vector3 Side()
        {
            Vector3 right = cam != null ? cam.transform.right : transform.right;
            right.y = 0f;
            return right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.right;
        }

        /// <summary>"0,5 m", "2 m": with a comma, as written in Spanish (the on-screen texts are in Spanish).</summary>
        static string Meters(float meters) =>
            meters.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',') + " m";

        LineRenderer Line(string name)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(root, false);
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.sharedMaterial = lineMaterial;
            line.numCapVertices = 4;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        void Trace(LineRenderer line, Vector3 low, Vector3 high, Color color, float width = 1f)
        {
            line.enabled = true;
            line.SetPosition(0, low);
            line.SetPosition(1, high);
            line.startColor = line.endColor = color;
            line.widthMultiplier = lineWidth * width;
        }

        Transform CreateGhost()
        {
            var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            // Right now, not at the end of the frame: the "does it fit?" check would find it above Link.
            DestroyImmediate(capsule.GetComponent<Collider>());
            capsule.name = "Ghost";
            var render = capsule.GetComponent<Renderer>();
            render.sharedMaterial = ghostMaterial;
            render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            render.receiveShadows = false;
            capsule.transform.SetParent(root, false);
            return capsule.transform;
        }

        /// <summary>
        /// Measured against the short side of the image: 1080 pixels are 1080 units in a 16:9 video and in a
        /// 9:16 reel. The size difference between the two comes from <see cref="AdjustFontSizes"/>.
        /// </summary>
        void CreateCanvas()
        {
            var obj = new GameObject("Ascend Texts", typeof(Canvas), typeof(CanvasScaler));
            canvas = obj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;   // until there's a camera (PlaceCanvas)
            var scaler = obj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        /// <summary>Have the camera draw it, right in front of it: that way the texts appear in anything recorded from that camera.</summary>
        void PlaceCanvas()
        {
            if (cam == null || canvas.worldCamera == cam) return;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.05f;
        }

        /// <summary>Checked every frame because the image size can change in Play.</summary>
        void AdjustFontSizes()
        {
            float scale = textScale * (cam != null && cam.aspect < 1f ? PortraitScale : 1f);
            thicknessText.fontSize = Mathf.RoundToInt(ThicknessFontSize * scale);
            verdictText.fontSize = Mathf.RoundToInt(VerdictFontSize * scale);
        }

        Text Label(string name, TextAnchor alignment, Vector2 pivot)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            var rect = (RectTransform)obj.transform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = rect.anchorMax = Vector2.zero;   // the position, in pixels from the bottom left
            rect.pivot = pivot;
            rect.sizeDelta = new Vector2(700f, 100f);

            var label = obj.GetComponent<Text>();
            label.font = font;
            label.fontStyle = FontStyle.Bold;
            label.alignment = alignment;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;

            var outline = obj.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(2f, -2f);
            return label;
        }

        /// <summary>
        /// Puts the text on screen above that world point. If the point is behind the camera or outside the
        /// image at the top or bottom, it doesn't show it: it wouldn't point at anything. At the sides, it keeps it within the margins.
        /// </summary>
        void Annotate(Text label, Vector3 point, string content, Color color)
        {
            if (cam == null) return;
            Vector3 screen = cam.WorldToScreenPoint(point);
            if (screen.z <= 0f) return;
            Vector2 position = ((Vector2)screen - cam.pixelRect.min) / canvas.scaleFactor;
            Vector2 image = ((RectTransform)canvas.transform).rect.size;
            if (position.y < 0f || position.y > image.y) return;

            label.enabled = true;
            label.text = content;
            label.color = color;

            float margin = cam.aspect < 1f ? PortraitMargin : LandscapeMargin;
            float left = margin + label.preferredWidth * label.rectTransform.pivot.x;
            float right = image.x - margin - label.preferredWidth * (1f - label.rectTransform.pivot.x);
            position.x = Mathf.Clamp(position.x, left, Mathf.Max(left, right));
            label.rectTransform.anchoredPosition = position;
        }

        void OnDestroy()
        {
            // Nobody else cleans up what's created by code outside Link.
            if (lineMaterial != null) Destroy(lineMaterial);
            if (ghostMaterial != null) Destroy(ghostMaterial);
            if (canvas != null) Destroy(canvas.gameObject);
        }
    }
}
