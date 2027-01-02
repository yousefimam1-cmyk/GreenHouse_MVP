using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace UnityRoom
{
    public static partial class RoomBuild
    {
        const float X = 5, Z = 8, H = 3.2f, Wall = .2f, Door = 1.6f, Glass = 2.6f;
        static readonly Dictionary<string, Mesh> boxes = new Dictionary<string, Mesh>();

        static void Build()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            boxes.Clear();
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, .8f, .62f);
            sun.intensity = .55f;
            sun.shadows = LightShadows.Soft;
            sun.lightmapBakeType = LightmapBakeType.Baked; // low evening sun, no cost at run time
            sun.transform.rotation = Quaternion.Euler(16, 35, 0);
            RenderSettings.sun = sun;

            var street = StreetKit.Build();
            foreach (var r in street.GetComponentsInChildren<MeshRenderer>()) r.scaleInLightmap = .2f;

            var room = new GameObject("Room").transform;
            Shell(room);
            Furnish(room);
            Lamps(room);
            Probes(room);
            Post();

            var type = Type.GetType("UnityRoom.Game, Assembly-CSharp");
            var game = new GameObject("Game");
            if (type != null) game.AddComponent(type);
            else Debug.LogWarning("ROOM: UnityRoom.Game does not exist yet, the scene has no game");

            int slots = Object.FindObjectsByType<ShelfSlot>(FindObjectsSortMode.None).Length;
            Need(slots >= 80, "only " + slots + " shelf slots");
            foreach (Spot.Kind kind in Enum.GetValues(typeof(Spot.Kind)))
                Need(Object.FindObjectsByType<Spot>(FindObjectsSortMode.None).Any(s => s.kind == kind), "no spot " + kind);
            Keep();
            Need(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath), "scene not saved");
            Debug.Log($"ROOM {slots} shelf slots");
        }

        // ------------------------------------------------------------ shell

        static void Shell(Transform room)
        {
            var shell = new GameObject("Shell").transform;
            shell.SetParent(room, false);
            float mid = Z / 2, outer = 2 * X + 2 * Wall;
            Box(shell, "tile", "Floor", 0, -.1f, mid, 2 * X, .2f, Z);
            Box(shell, "ceiling", "Ceiling", 0, H + .1f, mid, outer, .2f, Z + 2 * Wall);
            Box(shell, "wall", "WallLeft", -X - Wall / 2, H / 2, mid, Wall, H, Z + 2 * Wall);
            Box(shell, "wall", "WallRight", X + Wall / 2, H / 2, mid, Wall, H, Z + 2 * Wall);
            Box(shell, "wall", "WallBack", 0, H / 2, Z + Wall / 2, 2 * X, H, Wall);

            // glass front: fascia, plinth, mullions, panes, brass door frame
            Box(shell, "green", "Fascia", 0, (Glass + H) / 2, 0, 2 * X, H - Glass, .2f);
            foreach (int s in new[] { -1, 1 })
            {
                float from = Door / 2, width = X - from, centre = s * (from + width / 2);
                Box(shell, "green", "Plinth", centre, .09f, 0, width, .18f, .14f);
                for (int i = 0; i <= 3; i++)
                {
                    bool jamb = i == 0;
                    float w = jamb ? .07f : .045f, x = s * Mathf.Clamp(from + width * i / 3, from + w / 2, X - w / 2);
                    Box(shell, jamb ? "brass" : "dark", "Mullion", x, (.18f + Glass) / 2, 0, w, Glass - .18f, .08f, false);
                    if (i < 3)
                        Box(shell, "glass", "Pane", s * (from + width * (i + .5f) / 3), (.18f + Glass) / 2, 0, width / 3 - .03f, Glass - .18f, .012f, false);
                }
                Solid(shell, "FrontSolid", centre, H / 2, 0, width, H, .14f);
            }
            Box(shell, "brass", "DoorHead", 0, Glass - .02f, 0, Door, .04f, .1f, false);
            Box(shell, "dark", "Mat", 0, .004f, .62f, 1.5f, .008f, .9f, false);

            // skirting, accent wall behind the till
            Box(shell, "oak", "Skirting", -X + .0075f, .05f, mid, .015f, .1f, Z, false);
            Box(shell, "oak", "Skirting", X - .0075f, .05f, mid, .015f, .1f, Z, false);
            Box(shell, "oak", "Skirting", 0, .05f, Z - .0075f, 2 * X, .1f, .015f, false);
            Box(shell, "green", "Accent", 2.9f, 1.45f, Z - .0125f, 3.6f, 2.7f, .025f, false);
            var slats = new GameObject("Slats").transform;
            slats.SetParent(shell, false);
            for (int i = 0; i < 25; i++) Box(slats, "oak", "Slat", 1.25f + i * .1375f, 1.45f, Z - .04f, .035f, 2.7f, .03f, false);
            Merge(slats);

            // band over the wall shelves, so they read as built in
            Box(shell, "green", "Band", -X + .18f, 2.53f, 4.3f, .36f, .62f, 6.4f);
            Box(shell, "green", "Band", -1.3f, 2.53f, Z - .18f, 4.8f, .62f, .36f);
            Box(shell, "brass", "BandTrim", -X + .365f, 2.23f, 4.3f, .01f, .012f, 6.4f, false);
            Box(shell, "brass", "BandTrim", -1.3f, 2.23f, Z - .365f, 4.8f, .012f, .01f, false);

            // large pictures, no text
            Picture(shell, "art1", new Vector3(X, 1.85f, 1.95f), -90, 2.5f, 1.406f);
            Picture(shell, "art2", new Vector3(-X, 1.7f, .58f), 90, .69f, .92f);
        }

        static void Picture(Transform parent, string art, Vector3 at, float turn, float w, float h)
        {
            var frame = new GameObject("Picture").transform;
            frame.SetParent(parent, false);
            frame.SetPositionAndRotation(at, Quaternion.Euler(0, turn, 0));
            Box(frame, "dark", "Frame", 0, 0, .0175f, w + .05f, h + .05f, .035f, false);
            var image = Box(frame, art, "Image", 0, 0, .037f, w, h, .004f, false);
            var mesh = BoxMesh("art", new Vector3(w, h, .004f)); // own mesh: one picture over the whole front
            var uv = mesh.uv;
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(uv[i].x / w, uv[i].y / h);
            mesh.uv = uv;
            image.GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        /// <summary>One mesh per material for small probe-lit parts: far fewer draw calls.</summary>
        static void Merge(Transform root, params string[] only)
        {
            foreach (var group in root.GetComponentsInChildren<MeshRenderer>().Where(r => only.Length == 0 || only.Contains(r.name)).GroupBy(r => r.sharedMaterial).ToList())
            {
                var parts = group.ToList();
                var mesh = new Mesh { name = root.name + "_" + group.Key.name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(parts.Select(r => new CombineInstance { mesh = r.GetComponent<MeshFilter>().sharedMesh, transform = root.worldToLocalMatrix * r.transform.localToWorldMatrix }).ToArray(), true, true, false);
                var go = new GameObject("merged_" + group.Key.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var to = go.AddComponent<MeshRenderer>();
                to.sharedMaterial = group.Key;
                to.shadowCastingMode = parts[0].shadowCastingMode;
                Static(to, (GameObjectUtility.GetStaticEditorFlags(parts[0].gameObject) & StaticEditorFlags.ContributeGI) != 0, false);
                foreach (var r in parts)
                {
                    Object.DestroyImmediate(r.GetComponent<MeshFilter>());
                    Object.DestroyImmediate(r);
                }
            }
        }

        /// <summary>Plain box with UVs in metres; flat walls need no bevel.</summary>
        static GameObject Box(Transform parent, string slot, string name, float x, float y, float z, float w, float h, float d, bool solid = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, y, z);
            bool grain = slot == "oak";
            string key = $"{w:0.####}_{h:0.####}_{d:0.####}{(grain ? "_g" : "")}";
            if (!boxes.TryGetValue(key, out var mesh)) boxes[key] = mesh = BoxMesh(key, new Vector3(w, h, d), grain);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mat(slot);
            bool big = solid || Mathf.Max(w, h) > 1.5f && Mathf.Min(Mathf.Max(w, d), h) > .3f;
            Static(r, slot != "glass", big && slot != "glass");
            if (slot == "glass") r.shadowCastingMode = ShadowCastingMode.Off;
            if (solid) go.AddComponent<BoxCollider>().size = new Vector3(w, h, d);
            return go;
        }

        static void Solid(Transform parent, string name, float x, float y, float z, float w, float h, float d)
        {
            var go = new GameObject(name) { isStatic = true };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, y, z);
            go.AddComponent<BoxCollider>().size = new Vector3(w, h, d);
        }

        static Mesh BoxMesh(string key, Vector3 size, bool grain = false)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            foreach (var f in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                var up = Mathf.Abs(f.y) > .5f ? Vector3.forward : Vector3.up;
                var right = Vector3.Cross(f, up); // seen from outside
                float a = Mathf.Abs(Vector3.Dot(size, right)) / 2, b = Mathf.Abs(Vector3.Dot(size, up)) / 2, c = Mathf.Abs(Vector3.Dot(size, f)) / 2;
                int i = v.Count;
                foreach (var q in new[] { new Vector2(-a, -b), new Vector2(-a, b), new Vector2(a, b), new Vector2(a, -b) })
                {
                    v.Add(f * c + right * q.x + up * q.y);
                    n.Add(f);
                    uv.Add(grain && b > a ? new Vector2(q.y + b, -q.x - a) : q + new Vector2(a, b));
                }
                t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            // the triangles must face outwards, whatever the axes do
            if (Vector3.Dot(Vector3.Cross(v[1] - v[0], v[2] - v[0]), n[0]) < 0)
                for (int i = 0; i < t.Count; i += 3) { int s = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = s; }
            var mesh = new Mesh { name = "Box_" + key };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Unwrapping.GenerateSecondaryUVSet(mesh);
            return mesh;
        }

        static void Static(MeshRenderer r, bool gi, bool mapped)
        {
            gi &= mapped; // only large plain parts go to the light baker; the rest is lit by probes
            var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;
            if (gi) flags |= StaticEditorFlags.ContributeGI;
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags);
            r.receiveGI = gi && mapped ? ReceiveGI.Lightmaps : ReceiveGI.LightProbes;
            r.lightProbeUsage = LightProbeUsage.BlendProbes;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
        }

        // ------------------------------------------------------------ furniture

        static void Furnish(Transform room)
        {
            var set = new GameObject("Furniture").transform;
            set.SetParent(room, false);
            foreach (float z in LeftRun) Put(set, FurnitureKit.Shelf(ShelfW, ShelfH, .35f, 4), -X + .19f, z, 90, true);
            foreach (float x in BackRun) Put(set, FurnitureKit.Shelf(ShelfW, ShelfH, .35f, 4), x, Z - .19f, 180, true);
            Put(set, FurnitureKit.Shelf(ShelfW, ShelfH, .35f, 4), X - .19f, RightShelf, -90, true);
            foreach (float x in new[] { -1.7f, 1.5f }) Trays(Put(set, FurnitureKit.Table(), x, 3.5f, 0, true));
            Put(set, FurnitureKit.Case(1.4f, .6f), 0, 5.4f, 180, true);
            Put(set, FurnitureKit.Case(1.5f, .5f), -2.7f, .72f, 0, true);
            Put(set, FurnitureKit.Counter(), 2.6f, 6.2f, 180, true);

            // waiting corner
            Put(set, FurnitureKit.Sofa(), X - .44f, 1.95f, -90, false);
            Prop(set, "armchair", 2.45f, 1.22f, 76, .95f, .8f);
            Prop(set, "armchair", 2.45f, 2.3f, 100, .95f, .8f);
            Prop(set, "coffee", 3.6f, 1.75f, 0, .62f, .45f);
            Small(set, "plantsmall", 3.6f, .304f, 1.75f, .8f);
            Prop(set, "planttall", X - .4f, .55f, 40, 1.15f, 1.5f);
            Prop(set, "plantlow", X - .42f, 3.3f, 200, .95f, .8f);
            Prop(set, "planttall", -X + .36f, .5f, 120, .9f, 1.2f);
            Small(set, "plantsmall", 3.2f, 1.04f, 6.1f, .8f);
            Put(set, FurnitureKit.MirrorStand(), X - .24f, 4.3f, -90, false);
            Put(set, FurnitureKit.StockBox(), X - .5f, Z - .45f, 180, false);
            Merge(set, "emit", "dark");

            At(room, Spot.Kind.PlayerStart, 0, 2, 0);
            At(room, Spot.Kind.Entry, 0, 1, 0);
            At(room, Spot.Kind.Mirror, X - 1.35f, 4.3f, 90);
            At(room, Spot.Kind.Till, 2.6f, 5.35f, 0);
            At(room, Spot.Kind.TillStaff, 2.6f, 7.05f, 180);
            At(room, Spot.Kind.StockBox, X - .5f, 6.85f, 0);
        }

        const float ShelfW = 1.6f, ShelfH = 2.2f, RightShelf = 5.6f;
        static readonly float[] LeftRun = { 1.9f, 3.5f, 5.1f, 6.7f }, BackRun = { -2.9f, -1.3f, .3f };

        /// <summary>Converted CC0 prop with a box collider; scale in size, height of the collider in metres.</summary>
        static void Prop(Transform parent, string name, float x, float z, float turn, float scale, float solid)
        {
            var go = Small(parent, name, x, 0, z, scale);
            go.transform.localRotation = Quaternion.Euler(0, turn, 0);
            var b = go.GetComponent<MeshFilter>().sharedMesh.bounds.size;
            float keep = name.StartsWith("plant") ? .7f : .96f; // leaves may be brushed, the pot not
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(b.x * keep, solid / scale, b.z * keep);
            box.center = new Vector3(0, solid / scale / 2, 0);
        }

        static GameObject Small(Transform parent, string name, float x, float y, float z, float scale)
        {
            if (!props.TryGetValue(name, out var mesh) || !mesh) props[name] = mesh = PropMesh(name);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, y, z);
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = Enumerable.Range(0, mesh.subMeshCount).Select(i => PropMat(name + i)).ToArray();
            Static(r, true, false);
            return go;
        }

        static readonly Dictionary<string, Mesh> props = new Dictionary<string, Mesh>();

        static Mesh PropMesh(string name)
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>(Props + name + ".bytes");
            Need(file, "prop missing: " + name);
            using (var f = new System.IO.BinaryReader(new System.IO.MemoryStream(file.bytes)))
            {
                int n = f.ReadInt32(), subs = f.ReadInt32();
                Vector3[] v = new Vector3[n], m = new Vector3[n];
                var uv = new Vector2[n];
                for (int i = 0; i < n; i++) v[i] = new Vector3(f.ReadSingle(), f.ReadSingle(), f.ReadSingle());
                for (int i = 0; i < n; i++) m[i] = new Vector3(f.ReadSingle(), f.ReadSingle(), f.ReadSingle());
                for (int i = 0; i < n; i++) uv[i] = new Vector2(f.ReadSingle(), f.ReadSingle());
                var mesh = new Mesh { name = "Prop_" + name, indexFormat = n > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16, vertices = v, normals = m, uv = uv, subMeshCount = subs };
                for (int s = 0; s < subs; s++)
                {
                    var t = new int[f.ReadInt32()];
                    for (int i = 0; i < t.Length; i++) t[i] = f.ReadInt32();
                    mesh.SetTriangles(t, s);
                }
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                return mesh;
            }
        }

        static Material PropMat(string name)
        {
            if (mats.TryGetValue(name, out var m)) return m;
            m = Lit(name, Color.white, 1, name);
            if (name != "plantlow1" && name != "planttall1") return m;
            m.SetFloat("_AlphaClip", 1);
            m.SetFloat("_Cutoff", .5f);
            m.SetFloat("_Cull", 0);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            return m;
        }

        static GameObject Put(Transform parent, GameObject go, float x, float z, float turn, bool mapped)
        {
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, 0, z);
            go.transform.localRotation = Quaternion.Euler(0, turn, 0);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                bool large = r.name == "oak" || r.name == "offwhite" || r.name == "green";
                Static(r, r.name != "emit" && r.name != "glass", mapped && large);
                r.scaleInLightmap = .8f;
                if (r.name == "emit" || r.name == "glass") r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }

        /// <summary>Two rows of four frames on a table, each row looks to its own side.</summary>
        static void Trays(GameObject table)
        {
            for (int row = -1; row <= 1; row += 2)
                for (int i = 0; i < 4; i++)
                {
                    var slot = new GameObject($"slot_{row}_{i}").transform;
                    slot.SetParent(table.transform, false);
                    slot.localPosition = new Vector3((i - 1.5f) * .22f, .755f + FurnitureKit.SlotLift, row * .2f);
                    slot.localRotation = Quaternion.Euler(0, row > 0 ? 0 : 180, 0);
                    slot.gameObject.AddComponent<ShelfSlot>();
                }
        }

        static void At(Transform parent, Spot.Kind kind, float x, float z, float turn)
        {
            var go = new GameObject("Spot_" + kind);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(new Vector3(x, 0, z), Quaternion.Euler(0, turn, 0));
            go.AddComponent<Spot>().kind = kind;
        }

        // ------------------------------------------------------------ light

        static readonly Color Warm = new Color(1f, .955f, .89f); // reads as neutral 4000 K

        static void Lamps(Transform room)
        {
            var set = new GameObject("Lamps").transform;
            set.SetParent(room, false);

            // light line: a frame on the ceiling, its light is baked
            const float a = 2.75f, z0 = 1.5f, z1 = 6.6f, w = .07f;
            foreach (int s in new[] { -1, 1 })
            {
                Line(set, s * a, (z0 + z1) / 2, w, z1 - z0 - w);
                Line(set, 0, s < 0 ? z0 : z1, 2 * a + w, w);
            }

            // LED strip under every board and under the top: baked, reaches the frames through the light probes
            foreach (float z in LeftRun) Strips(set, new Vector3(-X + .19f, 0, z), 90);
            foreach (float x in BackRun) Strips(set, new Vector3(x, 0, Z - .19f), 180);
            Strips(set, new Vector3(X - .19f, 0, RightShelf), -90);

            // one lamp per shelf: soft at run time, gives the frames their highlights
            foreach (float z in LeftRun) Lamp(set, -3.5f, z, new Vector3(-X + .3f, 1.25f, z), 5, 70, true, false);
            foreach (float x in BackRun) Lamp(set, x, 6.5f, new Vector3(x, 1.25f, Z - .3f), 5, 70, true, false);
            Lamp(set, 3.5f, RightShelf, new Vector3(X - .3f, 1.25f, RightShelf), 5, 70, true, false);
            foreach (float x in new[] { 1.9f, 3.3f }) Lamp(set, x, 7.1f, new Vector3(x, 1.3f, Z), 3, 72, false, false);
            Lamp(set, 3.5f, 1.95f, new Vector3(X, 1.8f, 1.95f), 5, 74, false, false);

            // lamps with shadows: tables, case, till, mirror, entry
            Lamp(set, -1.7f, 3.5f, new Vector3(-1.7f, .75f, 3.5f), 6, 62, true, true);
            Lamp(set, 1.5f, 3.5f, new Vector3(1.5f, .75f, 3.5f), 6, 62, true, true);
            Lamp(set, 0, 5.3f, new Vector3(0, .5f, 5.4f), 6, 74, true, true);
            Lamp(set, 2.6f, 5.5f, new Vector3(2.6f, 1, 6.2f), 6, 64, true, true);
            Lamp(set, 3.3f, 4.1f, new Vector3(3.65f, 1.3f, 4.3f), 5, 64, true, true);
            Lamp(set, 0, 1.7f, new Vector3(0, 0, 1.7f), 6, 84, true, true);
            Lamp(set, -2.7f, 1.3f, new Vector3(-2.7f, .9f, .75f), 5, 66, true, false);
            Lamp(set, 3.4f, 2, new Vector3(3.5f, .4f, 1.9f), 5, 74, true, false);
            foreach (var l in set.GetComponentsInChildren<Light>()) l.intensity *= LampScale;
            Merge(set);
        }

        /// <summary>Measured in the cloud: with 1 the mean baked light was 6.876, wanted is Target.</summary>
        const float LampScale = .061f;

        static void Strips(Transform parent, Vector3 at, float turn)
        {
            var rot = Quaternion.Euler(0, turn, 0);
            for (int b = 0; b <= 4; b++)
            {
                float y = b == 4 ? ShelfH : FurnitureKit.BoardTop(ShelfH, 4, b);
                var light = new GameObject("Strip").AddComponent<Light>();
                light.transform.SetParent(parent, false);
                light.transform.SetPositionAndRotation(at + rot * new Vector3(0, y - .036f, .125f), rot * Quaternion.LookRotation(new Vector3(0, -1, -.45f), Vector3.right));
                light.type = LightType.Rectangle;
                light.areaSize = new Vector2(.02f, ShelfW - .1f);
                light.color = Warm;
                light.intensity = 28;
                light.range = 2;
                light.shadows = LightShadows.Soft;
                light.lightmapBakeType = LightmapBakeType.Baked;
            }
        }

        static void Line(Transform parent, float x, float z, float w, float l)
        {
            Box(parent, "dark", "LineHousing", x, H - .02f, z, w, .04f, l, false);
            var glow = Box(parent, "emit", "LineGlow", x, H - .044f, z, w - .02f, .008f, l - .02f, false);
            Static(glow.GetComponent<MeshRenderer>(), false, false);
            var light = new GameObject("LineLight").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.SetPositionAndRotation(new Vector3(x, H - .055f, z), Quaternion.Euler(90, 0, 0));
            light.type = LightType.Rectangle;
            light.areaSize = new Vector2(w, l);
            light.color = Warm;
            light.intensity = 12;
            light.range = 12;
            light.shadows = LightShadows.Soft;
            light.lightmapBakeType = LightmapBakeType.Baked;
        }

        static void Lamp(Transform parent, float x, float z, Vector3 aim, float power, float angle, bool live, bool shadow)
        {
            var lamp = FurnitureKit.SpotLamp();
            lamp.transform.SetParent(parent, false);
            lamp.transform.localPosition = new Vector3(x, H, z);
            foreach (var r in lamp.GetComponentsInChildren<MeshRenderer>())
            {
                Static(r, false, false);
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(lamp.transform, false);
            light.transform.position = new Vector3(x, H - .23f, z);
            light.transform.rotation = Quaternion.LookRotation(aim - light.transform.position, Vector3.forward);
            light.type = LightType.Spot;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * .5f;
            light.range = 6;
            light.color = Warm;
            light.intensity = power;
            light.lightmapBakeType = live ? LightmapBakeType.Mixed : LightmapBakeType.Baked;
            light.shadows = shadow || !live ? LightShadows.Soft : LightShadows.None;
            light.shadowNearPlane = .1f;
            light.gameObject.AddComponent<UniversalAdditionalLightData>();
        }

        static void Probes(Transform room)
        {
            var group = new GameObject("LightProbes").AddComponent<LightProbeGroup>();
            group.transform.SetParent(room, false);
            Physics.SyncTransforms();
            var p = new List<Vector3>();
            for (float x = -4.55f; x < 4.6f; x += .91f)
                for (float z = .4f; z < 7.7f; z += .9f)
                    foreach (float y in new[] { .15f, .9f, 1.7f, 2.7f })
                    {
                        var at = new Vector3(x, y, z);
                        if (!Physics.CheckSphere(at, .05f)) p.Add(at);
                    }
            // rows at the frames on every board, close to the strips
            foreach (var shelf in room.GetComponentsInChildren<Transform>().Where(t => t.name == "Shelf"))
                for (int b = 0; b < 4; b++)
                    foreach (float x in new[] { -.68f, -.23f, .23f, .68f })
                        foreach (float z in new[] { .06f, .24f }) p.Add(shelf.TransformPoint(new Vector3(x, FurnitureKit.BoardTop(ShelfH, 4, b) + .07f, z)));
            group.probePositions = p.ToArray();

            Reflection(room, "RoomReflection", new Vector3(0, 1.6f, 4.6f), new Vector3(0, H / 2, Z / 2), new Vector3(2 * X + .02f, H + .02f, Z + .02f), 512, 2);
            Reflection(room, "StreetReflection", new Vector3(0, 1.8f, -2.6f), new Vector3(0, 3, -6.6f), new Vector3(60, 8, 13), 128, 1);
        }

        static void Reflection(Transform parent, string name, Vector3 at, Vector3 centre, Vector3 size, int pixels, int importance)
        {
            var probe = new GameObject(name).AddComponent<ReflectionProbe>();
            probe.transform.SetParent(parent, false);
            probe.transform.position = at;
            probe.center = centre - at;
            probe.size = size;
            probe.boxProjection = true;
            probe.mode = ReflectionProbeMode.Baked;
            probe.resolution = pixels;
            probe.hdr = true;
            probe.importance = importance;
            probe.nearClipPlane = .1f;
            probe.farClipPlane = 60;
            probe.blendDistance = 0;
        }

        static void Post()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, Gen + "/RoomLook.asset");
            T Add<T>() where T : VolumeComponent
            {
                var c = profile.Add<T>();
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, profile);
                return c;
            }
            Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var bloom = Add<Bloom>();
            bloom.threshold.Override(1.15f);
            bloom.intensity.Override(.12f);
            bloom.scatter.Override(.55f);
            bloom.highQualityFiltering.Override(true);
            var vignette = Add<Vignette>();
            vignette.intensity.Override(.16f);
            vignette.smoothness.Override(.5f);
            var exposure = Add<ColorAdjustments>();
            exposure.contrast.Override(6);
            exposure.saturation.Override(4);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            var volume = new GameObject("Look").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        // ------------------------------------------------------------ save and walk

        /// <summary>Meshes and materials made by code become assets, so the scene file stays small and the build keeps them.</summary>
        static void Keep()
        {
            var box = ScriptableObject.CreateInstance<VolumeProfile>(); // any asset can hold the meshes
            AssetDatabase.CreateAsset(box, Gen + "/Meshes.asset");
            foreach (var f in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                Need(f.sharedMesh, "empty mesh on " + f.name);
                if (!AssetDatabase.Contains(f.sharedMesh)) AssetDatabase.AddObjectToAsset(f.sharedMesh, box);
            }
            int n = 0;
            void Save(Material m)
            {
                if (m && !AssetDatabase.Contains(m)) AssetDatabase.CreateAsset(m, $"{Gen}/{m.name}_{n++}.mat");
            }
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                foreach (var m in r.sharedMaterials)
                {
                    Need(m, "no material on " + r.name);
                    Save(m);
                }
            Save(RenderSettings.skybox);
            AssetDatabase.SaveAssets();
        }

        static void Walk()
        {
            var surface = new GameObject("NavMesh").AddComponent<NavMeshSurface>();
            surface.agentTypeID = 0;
            surface.collectObjects = CollectObjects.Volume; // stops below the ceiling, so no roof is walkable
            surface.center = new Vector3(0, 1.1f, 1.95f);
            surface.size = new Vector3(11.2f, 3.2f, 12.7f);
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~0;
            surface.overrideVoxelSize = true;
            surface.voxelSize = .05f;
            Physics.SyncTransforms();
            surface.BuildNavMesh();
            Need(surface.navMeshData, "no NavMesh");
            AssetDatabase.CreateAsset(surface.navMeshData, Gen + "/NavMesh.asset");

            Need(NavMesh.SamplePosition(new Vector3(4, 0, -3), out var start, .3f, NavMesh.AllAreas), "customers cannot start at (4,0,-3)");
            Need(NavMesh.SamplePosition(new Vector3(-4, 0, -3), out _, .3f, NavMesh.AllAreas), "customers cannot start at (-4,0,-3)");
            foreach (var s in Object.FindObjectsByType<Spot>(FindObjectsSortMode.None)) Reach(start.position, s.transform.position, .15f, s.name);
            foreach (var s in Object.FindObjectsByType<ShelfSlot>(FindObjectsSortMode.None))
            {
                var at = s.transform.position + s.transform.forward * .6f;
                at.y = 0;
                Reach(start.position, at, .35f, s.transform.parent.name + "/" + s.name);
            }
            Need(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath), "scene not saved");
        }

        static void Reach(Vector3 from, Vector3 to, float near, string what)
        {
            Need(NavMesh.SamplePosition(to, out var hit, near, NavMesh.AllAreas), $"nobody can stand at {what} {to}");
            var path = new NavMeshPath();
            Need(NavMesh.CalculatePath(from, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete, $"no way to {what} {to}");
        }
    }
}
