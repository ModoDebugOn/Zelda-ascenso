using System.Collections.Generic;
using System.IO;
using Ascend.Infrastructure;
using Ascend.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ascend.Editor
{
    /// <summary>
    /// Generates the demo's dungeon: three levels carved inside a mountain, with rooms of
    /// different sizes joined by doors and a small open-air courtyard in the middle.
    /// Each spot is designed to show one Ascend case:
    /// - Thin ceilings between levels (0.5 m): they can be crossed.
    /// - Solid rock above some rooms: ceiling too thick.
    /// - The mountain above the top level: you can't leave the dungeon through the ceiling.
    /// - The courtyard: there's no ceiling.
    /// - The bedroom, under a 1.2 m attic: the ceiling can be crossed, but you don't fit above.
    ///
    /// The plan is a grid of <see cref="CellSize"/> m cells. Rooms are rectangles of
    /// cells (<see cref="Rooms"/>) and doors, windows and railings go on the edges between two
    /// cells (<see cref="Openings"/>). Anything that isn't a room or the courtyard is rock. Change a line and
    /// generate again.
    ///
    /// Measurements: each level is <see cref="LevelHeight"/> from floor to floor; level n stands at
    /// y = n * LevelHeight. The boxes use their own meshes with real-scale textures (not stretched)
    /// and the top face with its own material (floor above, ceiling below).
    /// </summary>
    static class DungeonGenerator
    {
        const string Root = "Assets/_Project";
        const string MaterialsFolder = Root + "/Materials/Dungeon";
        const string TexturesFolder = MaterialsFolder + "/Textures";
        const string Prefabs = Root + "/Prefabs/Dungeon";
        const string MeshesPath = Prefabs + "/DungeonMeshes.asset";
        const string PostProcessPath = Root + "/ScriptableObjects/DungeonPostProcess.asset";
        const string ProfilePath = Root + "/ScriptableObjects/AscendProfile.asset";
        const string ScenePath = Root + "/Scenes/00_Dungeon.unity";
        const string LinkPath = Root + "/Prefabs/Characters/RuneApprentice.prefab";
        const string GizmosShaderPath = Root + "/Materials/Gizmos/GizmoOnTop.shader";
        const string EffectsShaderPath = Root + "/Materials/Effects/Effect.shader";

        // ------------------------------------------------------------------ measurements

        const float CellSize = 2f;                    // side of a plan cell (m)
        const int Width = 18, Depth = 14;           // cells in x and z: 36 x 28 m
        const int Levels = 3;
        const float LevelHeight = 5f;                // from floor to floor
        const float Slab = 0.5f;                    // floor between levels: a thin, crossable ceiling
        const float RoomHeight = LevelHeight - Slab;   // from floor to ceiling
        const float WallThickness = 0.5f;
        const float MountainThickness = 8f;             // rock above the top level: far more than the max thickness
        const float AtticHeight = 1.2f;              // less than the capsule (2 m): it doesn't fit up there

        const float DoorWidth = 1.6f, DoorHeight = 2.6f;
        const float WindowWidth = 1.2f, WindowSill = 1.1f, WindowHeight = 1.4f;
        const float RailingHeight = 0.9f;
        const float CrawlwayWidth = 1.2f, CrawlwayHeight = 0.9f;

        // ------------------------------------------------------------------ plan

        /// <summary>A room: a rectangle of cells on one level.</summary>
        sealed class Room
        {
            public string Name;
            public int Level;
            public RectInt Cells;
            public float Height = RoomHeight;
            public bool Zonai;   // with a strip of green light on the walls
        }

        static Room S(string name, int level, int x, int z, int width, int depth, bool zonai = false, float height = RoomHeight) =>
            new Room { Name = name, Level = level, Cells = new RectInt(x, z, width, depth), Zonai = zonai, Height = height };

        // x to the right, z to the back. Anything that isn't a room or the courtyard is rock.
        //
        //  Level 2  Lookout (0,0)  Bridge (8,5)  Sanctuary (11,0)  Attic (0,7)  Tower (6,7)
        //  Level 1  Gallery (0,0)  Upper corridor (8,5)  Bedroom (0,7)  Chapel (6,7)  Armory (11,7)
        //  Level 0  Hall (0,0)  Corridor (8,5)  Rock room (11,0)  Library (0,7)  Chamber (6,7)  Storeroom (11,7)
        //  Courtyard (8,1) of 3 x 4, open to the sky on all three levels.
        static readonly Room[] Rooms =
        {
            S("Hall", 0, 0, 0, 8, 7),
            S("Corridor", 0, 8, 5, 10, 2),
            S("Rock room", 0, 11, 0, 7, 5),     // above it, rock: ceiling too thick
            S("Library", 0, 0, 7, 6, 7),
            S("Chamber", 0, 6, 7, 5, 7),
            S("Storeroom", 0, 11, 7, 7, 7),

            S("Gallery", 1, 0, 0, 8, 7),
            S("Upper corridor", 1, 8, 5, 10, 2),
            S("Bedroom", 1, 0, 7, 6, 7),           // above it, the attic: does not fit
            S("Chapel", 1, 6, 7, 5, 7, zonai: true),
            S("Armory", 1, 11, 7, 7, 7),

            S("Lookout", 2, 0, 0, 8, 7),
            S("Bridge", 2, 8, 5, 3, 2),
            S("Sanctuary", 2, 11, 0, 7, 7, zonai: true),
            S("Attic", 2, 0, 7, 6, 7, height: AtticHeight),
            S("Tower", 2, 6, 7, 5, 7, zonai: true),
        };

        static readonly RectInt Courtyard = new RectInt(8, 1, 3, 4);

        enum Opening { None, Door, Window, Railing, Crawlway }

        // Each opening goes on the edge between two neighboring cells (a and b) of a level.
        static readonly (int level, int ax, int az, int bx, int bz, Opening kind)[] Openings =
        {
            (0, 7, 5, 8, 5, Opening.Door),     // hall - corridor
            (0, 7, 2, 8, 2, Opening.Door),     // hall - courtyard
            (0, 3, 6, 3, 7, Opening.Door),     // hall - library
            (0, 5, 10, 6, 10, Opening.Door),   // library - chamber
            (0, 9, 6, 9, 7, Opening.Door),     // corridor - chamber
            (0, 14, 5, 14, 4, Opening.Door),   // corridor - rock room
            (0, 15, 6, 15, 7, Opening.Door),   // corridor - storeroom
            (0, 9, 5, 9, 4, Opening.Window),    // corridor - courtyard
            (0, 10, 3, 11, 3, Opening.Window),  // courtyard - rock room

            (1, 7, 5, 8, 5, Opening.Door),     // gallery - upper corridor
            (1, 3, 6, 3, 7, Opening.Door),     // gallery - bedroom
            (1, 5, 10, 6, 10, Opening.Door),   // bedroom - chapel
            (1, 9, 6, 9, 7, Opening.Door),     // upper corridor - chapel
            (1, 15, 6, 15, 7, Opening.Door),   // upper corridor - armory
            (1, 7, 2, 8, 2, Opening.Railing),    // gallery overlooking the courtyard
            (1, 7, 3, 8, 3, Opening.Railing),
            (1, 9, 5, 9, 4, Opening.Railing),    // upper corridor overlooking the courtyard
            (1, 10, 5, 10, 4, Opening.Railing),

            (2, 7, 5, 8, 5, Opening.Door),     // lookout - bridge
            (2, 10, 5, 11, 5, Opening.Door),   // bridge - sanctuary
            (2, 9, 6, 9, 7, Opening.Door),     // bridge - tower
            (2, 3, 6, 3, 7, Opening.Crawlway),     // lookout - attic: you can only peek in
            (2, 7, 2, 8, 2, Opening.Railing),    // lookout overlooking the courtyard
            (2, 7, 3, 8, 3, Opening.Railing),
            (2, 9, 5, 9, 4, Opening.Railing),    // bridge overlooking the courtyard
            (2, 10, 5, 10, 4, Opening.Railing),
            (2, 10, 3, 11, 3, Opening.Window),  // courtyard - sanctuary
        };

        const int Rock = -1, CourtyardId = -2;

        // ------------------------------------------------------------------ menu

        [MenuItem("Tools/Ascend/Generate dungeon")]
        static void GenerateScene()
        {
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Generate dungeon", ScenePath + " already exists. Overwrite it?", "Overwrite", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            foreach (var folder in new[] { TexturesFolder, Prefabs, Root + "/ScriptableObjects", Root + "/Scenes" })
                EnsureFolder(folder);

            palette = new Palette();
            meshes = new Dictionary<Vector3Int, Mesh>();
            var dungeon = BuildDungeon();
            SaveMeshes();
            var prefab = SavePrefab(dungeon, Prefabs + "/Dungeon.prefab");
            var postProcess = PostProcessProfile();
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            SetupAmbience();

            // Almost vertical sun: it only enters through the courtyard; the mountain blocks the rest.
            var sun = Object.FindAnyObjectByType<Light>();
            sun.transform.rotation = Quaternion.Euler(72f, -30f, 0f);
            sun.intensity = 1.4f;
            sun.color = new Color(1f, 0.95f, 0.85f);
            sun.shadows = LightShadows.Soft;

            PrefabUtility.InstantiatePrefab(prefab);

            var volume = new GameObject("PostProcess").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = postProcess;

            var cam = Camera.main;
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.1f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var follow = cam.gameObject.AddComponent<ThirdPersonCamera>();

            // Link in the hall, looking into the dungeon. The pivot is 1 m above the feet.
            var link = Place(LinkPath, new Vector3(6f, 1f, 5f), 20f);
            if (link != null)
            {
                link.AddComponent<AscendArm>();
                link.AddComponent<AscendGizmos>().Configure(AssetDatabase.LoadAssetAtPath<Shader>(GizmosShaderPath));
                link.AddComponent<AscendEffects>().Configure(AssetDatabase.LoadAssetAtPath<Shader>(EffectsShaderPath));
                // The CharacterController is already a 2 x 1 capsule: it replaces the character's collider.
                Object.DestroyImmediate(link.GetComponent<CapsuleCollider>());
                var body = link.AddComponent<CharacterController>();
                body.height = 2f;
                body.radius = 0.5f;
                body.center = Vector3.zero;
                body.stepOffset = 0.35f;
                link.AddComponent<LinkController>().Configure(follow);
                follow.Configure(link.transform);

                // The Ascend: the controller on Link and, separately, whoever creates the modes and injects them.
                var ascend = link.AddComponent<AscendController>();
                new GameObject("Ascend").AddComponent<AscendBootstrap>().Configure(ascend, Profile());
                // Already placed behind Link, so the first frame doesn't jump.
                cam.transform.SetPositionAndRotation(new Vector3(4.5f, 3.2f, 0.6f), Quaternion.Euler(18f, 20f, 0f));
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[DungeonGenerator] Scene saved to " + ScenePath);
        }

        /// <summary>Inside the mountain: dark, cold ambient light, fog and few sky reflections.</summary>
        static void SetupAmbience()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.17f, 0.22f);
            RenderSettings.reflectionIntensity = 0.3f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.02f;
            RenderSettings.fogColor = new Color(0.10f, 0.11f, 0.14f);
        }

        // ------------------------------------------------------------------ dungeon

        sealed class Palette
        {
            public readonly Material Wall, Floor, Ceiling, Rock, Frame, Grass, Trunk, Leaf, Iron, Flame, Zonai;

            public Palette()
            {
                var ashlars = BakeTexture("Ashlars", AshlarPixel);
                var slabs = BakeTexture("Slabs", SlabPixel);
                var rock = BakeTexture("Rock", RockPixel);
                var grass = BakeTexture("Grass", GrassPixel);

                Wall = Mat("Wall", ashlars, Color.white, 0.12f);
                Floor = Mat("Floor", slabs, Color.white, 0.2f);
                Ceiling = Mat("Ceiling", rock, new Color(0.85f, 0.85f, 0.9f), 0.05f);
                Rock = Mat("Rock", rock, Color.white, 0.05f);
                Frame = Mat("Frame", ashlars, new Color(0.62f, 0.6f, 0.58f), 0.15f);
                Grass = Mat("Grass", grass, Color.white, 0.05f);
                Trunk = Mat("Trunk", null, new Color(0.36f, 0.25f, 0.16f), 0.1f);
                Leaf = Mat("Leaf", null, new Color(0.26f, 0.5f, 0.22f), 0.15f);
                Iron = Mat("Iron", null, new Color(0.18f, 0.17f, 0.16f), 0.4f);
                // Emission above 1: with the post-process Bloom, they glow.
                Flame = Mat("Flame", null, new Color(1f, 0.6f, 0.2f), 0f, new Color(1f, 0.45f, 0.1f) * 4f);
                Zonai = Mat("Zonai", null, new Color(0.3f, 0.8f, 0.5f), 0.5f, new Color(0.35f, 1f, 0.55f) * 3f);
            }
        }

        static Palette palette;
        static Dictionary<Vector3Int, Mesh> meshes;   // one mesh per box size (in mm)

        static GameObject BuildDungeon()
        {
            var root = new GameObject("Dungeon").transform;

            for (int p = 0; p < Levels; p++)
            {
                var level = new GameObject("Level " + p).transform;
                level.SetParent(root, false);
                int[,] plan = BuildPlan(p);

                BuildVolumes(level, p, plan);
                BuildWalls(level, p, plan);
                foreach (var room in Rooms)
                    if (room.Level == p) DecorateRoom(level, room, plan);
            }

            BuildMountain(root);
            DecorateCourtyard(root);
            return root.gameObject;
        }

        /// <summary>What's in each cell of a level: the room index, the courtyard or rock.</summary>
        static int[,] BuildPlan(int level)
        {
            var plan = new int[Width, Depth];
            for (int x = 0; x < Width; x++)
            for (int z = 0; z < Depth; z++)
                plan[x, z] = Courtyard.Contains(new Vector2Int(x, z)) ? CourtyardId : Rock;

            for (int i = 0; i < Rooms.Length; i++)
            {
                if (Rooms[i].Level != level) continue;
                foreach (var cell in Rooms[i].Cells.allPositionsWithin)
                {
                    if (plan[cell.x, cell.y] != Rock)
                        Debug.LogWarning($"[DungeonGenerator] {Rooms[i].Name} overlaps another room at cell {cell}.");
                    plan[cell.x, cell.y] = i;
                }
            }
            return plan;
        }

        static int At(int[,] plan, int x, int z) =>
            x < 0 || x >= Width || z < 0 || z >= Depth ? Rock : plan[x, z];

        static float HeightOf(int id) => id >= 0 ? Rooms[id].Height : id == CourtyardId ? RoomHeight : 0f;

        // ------------------------------------------------------------------ floors, ceilings and rock

        /// <summary>
        /// What goes edge-on in each cell: the rooms' floor (which is the ceiling of the level
        /// below), the rock filling whatever isn't a room, and the rock above low rooms.
        /// Equal cells are merged into rectangles so there are few boxes.
        /// </summary>
        static void BuildVolumes(Transform parent, int p, int[,] plan)
        {
            float y = p * LevelHeight;
            var layers = new Dictionary<(float bottom, float top, Material face, Material rest, string name), bool[,]>();

            void Put(int x, int z, float bottom, float top, Material face, Material rest, string name)
            {
                var key = (bottom, top, face, rest, name);
                if (!layers.TryGetValue(key, out var mask)) layers[key] = mask = new bool[Width, Depth];
                mask[x, z] = true;
            }

            for (int x = 0; x < Width; x++)
            for (int z = 0; z < Depth; z++)
            {
                int id = plan[x, z];
                if (id == CourtyardId) continue;   // the courtyard has no floors above: it's a light well
                if (id == Rock)
                {
                    Put(x, z, p == 0 ? 0f : y - Slab, y + RoomHeight, palette.Rock, palette.Rock, "Rock");
                    continue;
                }
                if (p > 0) Put(x, z, y - Slab, y, palette.Floor, palette.Ceiling, "Floor");
                if (Rooms[id].Height < RoomHeight) Put(x, z, y + Rooms[id].Height, y + RoomHeight, palette.Rock, palette.Ceiling, "Rock");
            }

            foreach (var layer in layers)
            foreach (var r in Rectangles(layer.Value))
            {
                var (low, high, topMaterial, restMaterial, boxName) = layer.Key;
                Box(boxName, parent, new Vector3(r.center.x * CellSize, (low + high) / 2f, r.center.y * CellSize),
                    new Vector3(r.width * CellSize, high - low, r.height * CellSize), topMaterial, restMaterial);
            }
        }

        /// <summary>The base under level 0 and the mountain above the last one, with the courtyard's hole.</summary>
        static void BuildMountain(Transform root)
        {
            var mountain = new GameObject("Mountain").transform;
            mountain.SetParent(root, false);

            const float Margin = 4f;   // rock around the outer walls
            float width = Width * CellSize, depth = Depth * CellSize;
            float bottom = -2f, ceiling = Levels * LevelHeight - Slab, summit = ceiling + MountainThickness;

            Box("Base", mountain, new Vector3(width / 2f, bottom / 2f, depth / 2f),
                new Vector3(width + 2f * Margin, -bottom, depth + 2f * Margin), palette.Floor, palette.Rock);

            var covered = new bool[Width, Depth];
            for (int x = 0; x < Width; x++)
            for (int z = 0; z < Depth; z++)
                covered[x, z] = !Courtyard.Contains(new Vector2Int(x, z));
            foreach (var r in Rectangles(covered))
                Box("Top", mountain, new Vector3(r.center.x * CellSize, (ceiling + summit) / 2f, r.center.y * CellSize),
                    new Vector3(r.width * CellSize, summit - ceiling, r.height * CellSize), palette.Rock, palette.Ceiling);

            // The four sides, from the base to the top.
            float height = summit - bottom, yMiddle = (bottom + summit) / 2f;
            Box("Side", mountain, new Vector3(-Margin / 2f, yMiddle, depth / 2f), new Vector3(Margin, height, depth + 2f * Margin), palette.Rock);
            Box("Side", mountain, new Vector3(width + Margin / 2f, yMiddle, depth / 2f), new Vector3(Margin, height, depth + 2f * Margin), palette.Rock);
            Box("Side", mountain, new Vector3(width / 2f, yMiddle, -Margin / 2f), new Vector3(width, height, Margin), palette.Rock);
            Box("Side", mountain, new Vector3(width / 2f, yMiddle, depth + Margin / 2f), new Vector3(width, height, Margin), palette.Rock);
        }

        /// <summary>Merges the marked cells into rectangles (left to right and then toward the back).</summary>
        static List<RectInt> Rectangles(bool[,] mask)
        {
            var remaining = (bool[,])mask.Clone();
            var rectangles = new List<RectInt>();
            for (int z = 0; z < Depth; z++)
            for (int x = 0; x < Width; x++)
            {
                if (!remaining[x, z]) continue;
                int width = 1;
                while (x + width < Width && remaining[x + width, z]) width++;
                int depth = 1;
                while (z + depth < Depth && RowFull(remaining, x, width, z + depth)) depth++;
                for (int i = 0; i < width; i++)
                for (int j = 0; j < depth; j++)
                    remaining[x + i, z + j] = false;
                rectangles.Add(new RectInt(x, z, width, depth));
            }
            return rectangles;
        }

        static bool RowFull(bool[,] mask, int x, int width, int z)
        {
            for (int i = 0; i < width; i++)
                if (!mask[x + i, z]) return false;
            return true;
        }

        // ------------------------------------------------------------------ walls

        /// <summary>
        /// A wall on each edge between two different things (two rooms, room and courtyard, room and rock).
        /// Consecutive plain runs are merged into a single box; edges with an opening are made one by one.
        /// </summary>
        static void BuildWalls(Transform parent, int p, int[,] plan)
        {
            var walls = new GameObject("Walls").transform;
            walls.SetParent(parent, false);
            float y = p * LevelHeight;

            // axis 0: walls along z, on the lines x = line. axis 1: along x, on z = line.
            for (int axis = 0; axis < 2; axis++)
            {
                int lines = axis == 0 ? Width : Depth, length = axis == 0 ? Depth : Width;
                for (int line = 0; line <= lines; line++)
                {
                    int startAt = -1;
                    float runHeight = 0f;
                    bool extendStart = false;

                    for (int t = 0; t <= length; t++)
                    {
                        float height = 0f;
                        Opening opening = Opening.None;
                        bool hasWall = t < length && HasWall(p, plan, axis, line, t, out height, out opening);
                        bool plain = hasWall && opening == Opening.None;

                        // The plain run ends: it's closed with a box.
                        if (startAt >= 0 && (!plain || height != runHeight))
                        {
                            bool extendEnd = !hasWall || opening == Opening.None;
                            WallRun(walls, axis, line, startAt, t, y, runHeight, extendStart, extendEnd);
                            startAt = -1;
                        }
                        if (plain && startAt < 0)
                        {
                            startAt = t;
                            runHeight = height;
                            // Half a wall extra (to close the corner) only if it doesn't touch an opening.
                            extendStart = !(t > 0 && HasWall(p, plan, axis, line, t - 1, out _, out var before) && before != Opening.None);
                        }
                        if (hasWall && opening != Opening.None)
                            WallWithOpening(walls, axis, line, t, y, height, opening);
                    }
                }
            }
        }

        /// <summary>Is there a wall on edge number t of this line? And if so, how tall it is and which opening it has.</summary>
        static bool HasWall(int p, int[,] plan, int axis, int line, int t, out float height, out Opening opening)
        {
            // The two cells on each side of the edge.
            var (ax, az, bx, bz) = axis == 0 ? (line - 1, t, line, t) : (t, line - 1, t, line);
            int a = At(plan, ax, az), b = At(plan, bx, bz);
            height = 0f;
            opening = Opening.None;
            if (a == b) return false;

            height = Mathf.Max(HeightOf(a), HeightOf(b));
            // Next to the courtyard the wall also covers the edge of the floor above; on the top level,
            // it rises to the mountain's summit and forms the walls of the well.
            if (a == CourtyardId || b == CourtyardId)
                height = p == Levels - 1 ? RoomHeight + MountainThickness : LevelHeight;
            opening = OpeningAt(p, ax, az, bx, bz);
            return true;
        }

        static Opening OpeningAt(int p, int ax, int az, int bx, int bz)
        {
            foreach (var h in Openings)
            {
                if (h.level != p) continue;
                if ((h.ax == ax && h.az == az && h.bx == bx && h.bz == bz) ||
                    (h.ax == bx && h.az == bz && h.bx == ax && h.bz == az))
                    return h.kind;
            }
            return Opening.None;
        }

        /// <summary>Plan point (in meters, at floor level) at a distance t along a line.</summary>
        static Vector3 PointOnLine(int axis, int line, float t) =>
            axis == 0 ? new Vector3(line * CellSize, 0f, t * CellSize) : new Vector3(t * CellSize, 0f, line * CellSize);

        static Vector3 WallSize(int axis, float length, float height) =>
            axis == 0 ? new Vector3(WallThickness, height, length) : new Vector3(length, height, WallThickness);

        static void WallRun(Transform parent, int axis, int line, int low, int high, float y, float height, bool extendStart, bool extendEnd)
        {
            // Half a thickness extra at the ends that meet a corner, to close it.
            float a = low * CellSize - (extendStart ? WallThickness / 2f : 0f);
            float b = high * CellSize + (extendEnd ? WallThickness / 2f : 0f);
            Vector3 center = PointOnLine(axis, line, (a + b) / 2f / CellSize) + Vector3.up * (y + height / 2f);
            Box("Wall", parent, center, WallSize(axis, b - a, height), palette.Wall);
        }

        /// <summary>An edge with its door, window, railing or crawlway: jambs at the sides, a lintel above and, if needed, a sill below.</summary>
        static void WallWithOpening(Transform parent, int axis, int line, int t, float y, float height, Opening opening)
        {
            Vector3 center = PointOnLine(axis, line, t + 0.5f);
            Vector3 along = axis == 0 ? Vector3.forward : Vector3.right;

            if (opening == Opening.Railing)
            {
                Box("Railing", parent, center + Vector3.up * (y + RailingHeight / 2f), WallSize(axis, CellSize, RailingHeight), palette.Frame, palette.Wall);
                // Above the room's ceiling, the courtyard well's wall stays closed.
                if (height > RoomHeight)
                    Box("Lintel", parent, center + Vector3.up * (y + (RoomHeight + height) / 2f), WallSize(axis, CellSize, height - RoomHeight), palette.Wall);
                return;
            }

            var (width, bottom, top) = opening switch
            {
                Opening.Door => (DoorWidth, 0f, DoorHeight),
                Opening.Window => (WindowWidth, WindowSill, WindowSill + WindowHeight),
                _ => (CrawlwayWidth, 0f, CrawlwayHeight),
            };

            float jamb = (CellSize - width) / 2f;
            float spacing = (width + jamb) / 2f;
            Box("Wall", parent, center - along * spacing + Vector3.up * (y + height / 2f), WallSize(axis, jamb, height), palette.Wall);
            Box("Wall", parent, center + along * spacing + Vector3.up * (y + height / 2f), WallSize(axis, jamb, height), palette.Wall);
            Box("Lintel", parent, center + Vector3.up * (y + (top + height) / 2f), WallSize(axis, width, height - top), palette.Wall);
            if (bottom > 0f)
                Box("Sill", parent, center + Vector3.up * (y + bottom / 2f), WallSize(axis, width, bottom), palette.Frame, palette.Wall);

            if (opening == Opening.Crawlway) return;

            // Darker stone frame around the opening, sticking out a little on both sides.
            const float Batten = 0.15f, Overhang = 0.08f;
            float frameDepth = WallThickness + 2f * Overhang;
            Vector3 FrameSize(float length, float partHeight) =>
                axis == 0 ? new Vector3(frameDepth, partHeight, length) : new Vector3(length, partHeight, frameDepth);
            float side = width / 2f - Batten / 2f;
            float openingHeight = top - bottom;
            Box("Frame", parent, center - along * side + Vector3.up * (y + bottom + openingHeight / 2f), FrameSize(Batten, openingHeight), palette.Frame, false);
            Box("Frame", parent, center + along * side + Vector3.up * (y + bottom + openingHeight / 2f), FrameSize(Batten, openingHeight), palette.Frame, false);
            Box("Frame", parent, center + Vector3.up * (y + top - Batten / 2f), FrameSize(width, Batten), palette.Frame, false);
        }

        // ------------------------------------------------------------------ decoration

        /// <summary>Columns in the corners, a torch on each long wall and, in Zonai rooms, the green strip.</summary>
        static void DecorateRoom(Transform parent, Room room, int[,] plan)
        {
            if (room.Height < DoorHeight) return;   // the attic isn't decorated: it can't be seen from inside

            var group = new GameObject(room.Name).transform;
            group.SetParent(parent, false);
            float y = room.Level * LevelHeight;
            RectInt r = room.Cells;
            float x0 = r.xMin * CellSize, x1 = r.xMax * CellSize, z0 = r.yMin * CellSize, z1 = r.yMax * CellSize;

            // Columns against the corners, with base and capital. Not in corridors: they would block the doors.
            const float Column = 0.6f;
            float inward = WallThickness / 2f + Column / 2f;
            bool hasColumns = r.width >= 3 && r.height >= 3;
            foreach (var (cx, cz) in new[] { (x0 + inward, z0 + inward), (x1 - inward, z0 + inward), (x0 + inward, z1 - inward), (x1 - inward, z1 - inward) })
            {
                if (!hasColumns) break;
                Box("Column", group, new Vector3(cx, y + room.Height / 2f, cz), new Vector3(Column, room.Height, Column), palette.Frame);
                Box("Column base", group, new Vector3(cx, y + 0.15f, cz), new Vector3(Column + 0.2f, 0.3f, Column + 0.2f), palette.Frame, false);
                Box("Capital", group, new Vector3(cx, y + room.Height - 0.15f, cz), new Vector3(Column + 0.2f, 0.3f, Column + 0.2f), palette.Frame, false);
            }

            // The four sides: (wall axis, line, low, high, inward).
            var sides = new[]
            {
                (axis: 1, line: r.yMin, low: r.xMin, high: r.xMax, inward: Vector3.forward),
                (axis: 1, line: r.yMax, low: r.xMin, high: r.xMax, inward: Vector3.back),
                (axis: 0, line: r.xMin, low: r.yMin, high: r.yMax, inward: Vector3.right),
                (axis: 0, line: r.xMax, low: r.yMin, high: r.yMax, inward: Vector3.left),
            };

            foreach (var side in sides)
            {
                bool IsPlain(int t) => HasWall(room.Level, plan, side.axis, side.line, t, out _, out var h) && h == Opening.None;
                Vector3 face = side.inward * (WallThickness / 2f);

                // Torch on the plain edge closest to the center of each wall of 4 cells or more.
                int length = side.high - side.low;
                if (length >= 4)
                {
                    int middle = side.low + length / 2;
                    foreach (int offset in new[] { 0, -1, 1, -2, 2 })
                    {
                        int t = middle + offset;
                        if (t < side.low || t >= side.high || !IsPlain(t)) continue;
                        PlaceTorch(group, PointOnLine(side.axis, side.line, t + 0.5f) + face + Vector3.up * (y + 2.8f), side.inward);
                        break;
                    }
                }

                // Zonai strip: a line of green light along the wall's plain runs.
                if (!room.Zonai) continue;
                for (int t = side.low; t < side.high; t++)
                {
                    if (!IsPlain(t)) continue;
                    int last = t;
                    while (last + 1 < side.high && IsPlain(last + 1)) last++;
                    // In meters along the side; at the corners it stays 1 m away so as not to overlap the columns.
                    float a = t * CellSize + (t == side.low ? 1f : 0f);
                    float b = (last + 1) * CellSize - (last + 1 == side.high ? 1f : 0f);
                    Vector3 size = side.axis == 0 ? new Vector3(0.04f, 0.08f, b - a) : new Vector3(b - a, 0.08f, 0.04f);
                    Box("Zonai strip", group, PointOnLine(side.axis, side.line, (a + b) / 2f / CellSize) + face + side.inward * 0.02f + Vector3.up * (y + 3.4f),
                        size, palette.Zonai, false);
                    t = last;
                }
            }
        }

        static void PlaceTorch(Transform parent, Vector3 position, Vector3 outward)
        {
            var torch = new GameObject("Torch").transform;
            torch.SetParent(parent, false);
            torch.localPosition = position;
            torch.localRotation = Quaternion.LookRotation(outward);

            Part(PrimitiveType.Cube, "Bracket", torch, new Vector3(0f, -0.2f, 0.12f), new Vector3(0.08f, 0.08f, 0.25f), palette.Iron);
            Part(PrimitiveType.Cylinder, "Bowl", torch, new Vector3(0f, -0.08f, 0.25f), new Vector3(0.22f, 0.06f, 0.22f), palette.Iron);
            var flame = Part(PrimitiveType.Sphere, "Flame", torch, new Vector3(0f, 0.08f, 0.25f), new Vector3(0.16f, 0.3f, 0.16f), palette.Flame);

            var lightSource = new GameObject("Light").AddComponent<Light>();
            lightSource.transform.SetParent(torch, false);
            lightSource.transform.localPosition = new Vector3(0f, 0.2f, 0.45f);
            lightSource.type = LightType.Point;
            lightSource.range = 9f;
            lightSource.intensity = 3f;
            lightSource.color = new Color(1f, 0.62f, 0.3f);
            lightSource.shadows = LightShadows.None;

            torch.gameObject.AddComponent<Torch>().Configure(lightSource, flame.transform);
        }

        /// <summary>Grass, a tree, some bushes and some stones: the only living thing in the dungeon.</summary>
        static void DecorateCourtyard(Transform root)
        {
            var courtyard = new GameObject("Courtyard").transform;
            courtyard.SetParent(root, false);
            var center = new Vector3(Courtyard.center.x * CellSize, 0f, Courtyard.center.y * CellSize);
            var size = new Vector3(Courtyard.width * CellSize, 0.05f, Courtyard.height * CellSize);

            Box("Grass", courtyard, center + Vector3.up * 0.025f, size, palette.Grass, palette.Rock);

            // A tree slightly off center, so it doesn't block the well from the railings.
            var foot = center + new Vector3(0.8f, 0f, 1.2f);
            var trunk = Part(PrimitiveType.Cylinder, "Trunk", courtyard, foot + Vector3.up * 2f, new Vector3(0.35f, 2f, 0.35f), palette.Trunk);
            trunk.AddComponent<CapsuleCollider>();   // the trunk collides; the treetop doesn't
            Part(PrimitiveType.Sphere, "Treetop", courtyard, foot + new Vector3(0f, 4.6f, 0f), new Vector3(2.6f, 2.2f, 2.6f), palette.Leaf);
            Part(PrimitiveType.Sphere, "Treetop", courtyard, foot + new Vector3(0.7f, 4.1f, -0.4f), new Vector3(1.8f, 1.6f, 1.8f), palette.Leaf);
            Part(PrimitiveType.Sphere, "Treetop", courtyard, foot + new Vector3(-0.6f, 4.0f, 0.5f), new Vector3(1.7f, 1.5f, 1.7f), palette.Leaf);

            foreach (var (dx, dz, s) in new[] { (-2f, -3f, 1.1f), (-2.3f, 2.8f, 0.9f), (2.2f, -3.2f, 1f) })
                Part(PrimitiveType.Sphere, "Bush", courtyard, center + new Vector3(dx, s * 0.35f, dz), new Vector3(s, s * 0.75f, s), palette.Leaf);
            foreach (var (dx, dz, s) in new[] { (1.9f, 3.3f, 0.7f), (-1.2f, -1.4f, 0.45f) })
                Part(PrimitiveType.Sphere, "Stone", courtyard, center + new Vector3(dx, s * 0.2f, dz), new Vector3(s, s * 0.5f, s * 0.8f), palette.Rock);
        }

        /// <summary>A Unity primitive without a collider (decoration).</summary>
        static GameObject Part(PrimitiveType shape, string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var part = GameObject.CreatePrimitive(shape);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part;
        }

        // ------------------------------------------------------------------ boxes

        /// <summary>
        /// A box with a collider (the Ascend's rays and checks collide with it).
        /// The top face has <paramref name="face"/> and the others <paramref name="rest"/>.
        /// </summary>
        static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material face, Material rest, bool collider = true)
        {
            var box = new GameObject(name);
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size);
            box.AddComponent<MeshRenderer>().sharedMaterials = new[] { face, rest };
            if (collider) box.AddComponent<BoxCollider>().size = size;
            box.isStatic = true;
            return box;
        }

        static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material, bool collider = true) =>
            Box(name, parent, position, size, material, material, collider);

        /// <summary>
        /// A box of this size with texture coordinates in meters: a texture covers
        /// <see cref="CellSize"/> m on every face, so the ashlars measure the same on a long
        /// wall as on a jamb. Two submeshes: 0 = top face, 1 = the rest.
        /// </summary>
        static Mesh BoxMesh(Vector3 size)
        {
            var key = Vector3Int.RoundToInt(size * 1000f);
            if (meshes.TryGetValue(key, out var mesh)) return mesh;

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var top = new List<int>();
            var rest = new List<int>();
            Vector3 middle = size / 2f;

            // Each face: its normal and the axis acting as "up" in the texture.
            foreach (var (normal, ev) in new[]
                     {
                         (Vector3.up, Vector3.forward), (Vector3.down, Vector3.forward),
                         (Vector3.right, Vector3.up), (Vector3.left, Vector3.up),
                         (Vector3.forward, Vector3.up), (Vector3.back, Vector3.up),
                     })
            {
                // With eu = normal x ev, going through the corners like this leaves the face visible from outside.
                Vector3 eu = Vector3.Cross(normal, ev);
                float lu = Mathf.Abs(Vector3.Dot(eu, size)), lv = Mathf.Abs(Vector3.Dot(ev, size));
                Vector3 faceCenter = Vector3.Scale(normal, middle);
                int firstVertex = vertices.Count;
                foreach (var (su, sv) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) })
                {
                    vertices.Add(faceCenter + eu * (su * lu / 2f) + ev * (sv * lv / 2f));
                    normals.Add(normal);
                    // On walls, v starts at the bottom: the ashlar courses start from the floor.
                    float v = normal.y == 0f ? (sv + 1f) * lv / 2f : sv * lv / 2f;
                    uvs.Add(new Vector2(su * lu / 2f, v) / CellSize);
                }
                var triangles = normal == Vector3.up ? top : rest;
                triangles.AddRange(new[] { firstVertex, firstVertex + 1, firstVertex + 2, firstVertex, firstVertex + 2, firstVertex + 3 });
            }

            mesh = new Mesh { name = $"Box {size.x:0.##}x{size.y:0.##}x{size.z:0.##}" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(top, 0);
            mesh.SetTriangles(rest, 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            meshes[key] = mesh;
            return mesh;
        }

        /// <summary>The box meshes are saved in a single file, next to the prefab that uses them.</summary>
        static void SaveMeshes()
        {
            AssetDatabase.DeleteAsset(MeshesPath);
            bool isFirst = true;
            foreach (var mesh in meshes.Values)
            {
                if (isFirst) AssetDatabase.CreateAsset(mesh, MeshesPath);
                else AssetDatabase.AddObjectToAsset(mesh, MeshesPath);
                isFirst = false;
            }
        }

        // ------------------------------------------------------------------ textures

        // Each texture covers CellSize x CellSize meters (2 x 2) and tiles seamlessly.
        const int TextureSize = 256;

        static Texture2D BakeTexture(string name, System.Func<int, int, Color> pixel)
        {
            string path = $"{TexturesFolder}/{name}.png";
            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
            var pixels = new Color[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            for (int x = 0; x < TextureSize; x++)
                pixels[y * TextureSize + x] = pixel(x, y);
            texture.SetPixels(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Ashlar wall: 0.5 m courses with 1 m blocks, each course offset by half a block.</summary>
        static Color AshlarPixel(int x, int y)
        {
            const int CourseHeight = TextureSize / 4, BlockWidth = TextureSize / 2, Joint = 4;
            int course = y / CourseHeight;
            int xd = (x + (course % 2) * BlockWidth / 2) % TextureSize;
            int block = xd / BlockWidth;
            int u = xd % BlockWidth, v = y % CourseHeight;
            if (u < Joint || v < Joint) return new Color(0.28f, 0.28f, 0.3f);

            float tone = 0.82f + 0.3f * Hash01(block, course, 1);
            float grain = 0.85f + 0.3f * Fbm(x, y, 2);
            // Slightly darker edges: each block appears to have volume.
            float edge = Mathf.Min(Mathf.Min(u - Joint, BlockWidth - u), Mathf.Min(v - Joint, CourseHeight - v));
            float edgeShade = Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(edge / 6f));
            return new Color(0.52f, 0.54f, 0.56f) * (tone * grain * edgeShade);
        }

        /// <summary>Floor of 1 x 1 m slabs, each a slightly different tone.</summary>
        static Color SlabPixel(int x, int y)
        {
            const int Side = TextureSize / 2, Joint = 3;
            int u = x % Side, v = y % Side;
            if (u < Joint || v < Joint) return new Color(0.25f, 0.23f, 0.2f);
            float tone = 0.8f + 0.3f * Hash01(x / Side, y / Side, 3);
            float grain = 0.85f + 0.3f * Fbm(x, y, 4);
            return new Color(0.6f, 0.54f, 0.45f) * (tone * grain);
        }

        static Color RockPixel(int x, int y)
        {
            float n = Fbm(x, y, 5);
            return Color.Lerp(new Color(0.2f, 0.19f, 0.19f), new Color(0.42f, 0.4f, 0.38f), n);
        }

        static Color GrassPixel(int x, int y)
        {
            float n = Fbm(x, y, 6), blade = Hash01(x, y, 7);
            return Color.Lerp(new Color(0.18f, 0.32f, 0.12f), new Color(0.38f, 0.58f, 0.22f), n * 0.7f + blade * 0.3f);
        }

        /// <summary>A number between 0 and 1 that always comes out the same for the same data.</summary>
        static float Hash01(int a, int b, int seed)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393 + b * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>Smooth noise in several layers that repeats every <see cref="TextureSize"/> pixels (seamless).</summary>
        static float Fbm(int x, int y, int seed)
        {
            float sum = 0f, weight = 0.5f, total = 0f;
            for (int cells = 8; cells <= 64; cells *= 2)
            {
                sum += weight * SmoothNoise(x * cells / (float)TextureSize, y * cells / (float)TextureSize, cells, seed);
                total += weight;
                weight *= 0.5f;
            }
            return sum / total;
        }

        static float SmoothNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = Mathf.SmoothStep(0f, 1f, x - x0), fy = Mathf.SmoothStep(0f, 1f, y - y0);
            float Corner(int i, int j) => Hash01((x0 + i) % period, (y0 + j) % period, seed + period);
            return Mathf.Lerp(Mathf.Lerp(Corner(0, 0), Corner(1, 0), fx), Mathf.Lerp(Corner(0, 1), Corner(1, 1), fx), fy);
        }

        // ------------------------------------------------------------------ resources

        /// <summary>Bloom so the torches, the Zonai strip and the arm glow; vignette to close the shot.</summary>
        static VolumeProfile PostProcessProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProcessPath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, PostProcessPath);
            }
            if (!profile.TryGet(out Bloom bloom))
            {
                bloom = profile.Add<Bloom>(true);
                AssetDatabase.AddObjectToAsset(bloom, profile);
            }
            bloom.threshold.Override(1f);
            bloom.intensity.Override(1.2f);

            if (!profile.TryGet(out Vignette vignette))
            {
                vignette = profile.Add<Vignette>(true);
                AssetDatabase.AddObjectToAsset(vignette, profile);
            }
            vignette.intensity.Override(0.3f);
            vignette.smoothness.Override(0.4f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>The Ascend profile: created with default values the first time and respected afterward.</summary>
        static AscendProfile Profile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<AscendProfile>(ProfilePath);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<AscendProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
            return profile;
        }

        static GameObject Place(string prefabPath, Vector3 position, float turnSpeed)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) { Debug.LogError($"[DungeonGenerator] {prefabPath} is missing: generate it with the character kit (Bake)."); return null; }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, turnSpeed, 0f));
            return instance;
        }

        static GameObject SavePrefab(GameObject root, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static Material Mat(string name, Texture2D texture, Color color, float smoothness, Color? emission = null)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
