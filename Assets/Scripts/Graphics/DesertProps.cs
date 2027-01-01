using UnityEngine;

/// <summary>
/// Builders for Al-Qassim desert props: date palm, acacia (talh/samur), ghaf, sidr tree, Najdi mud-brick farmhouse and
/// evaporative cooling pads / exhaust fans for greenhouse walls. A model dropped at Resources/Models/DatePalm,
/// Acacia, Sidr or NajdiHouse replaces the built-in version automatically.
/// Graphics makeover: trees are the procedural LOD trees of Vegetation (real bark, CC0 leaf atlases, wind) and the
/// buildings use the PBR look materials (mud brick, lime plaster, weathered wood, galvanised steel; LookLibrary).
/// Prop colliders use the Ignore Raycast layer so ground-following raycasts (actors, vehicles) never land on them.
/// </summary>
public static class DesertProps
{
    public const int PropLayer = 2; // Ignore Raycast

    private static Material M(float r, float g, float b, float smooth = 0.1f) => Build.Mat(new Color(r, g, b), smooth);
    /// <summary>A PBR look material tinted (1 = the texture's own colour).</summary>
    private static Material L(LookMat m, float r = 1f, float g = 1f, float b = 1f) => LookLibrary.Tinted(m, new Color(r, g, b));

    /// <summary>Procedural LOD tree (Vegetation) under an existing root, unless a model replaced it.</summary>
    private static void Tree(GameObject root, TreeType type, System.Random rnd) => Vegetation.Assemble(root, type, rnd.Next(FoliageMeshes.Variants));

    private static void Blocker(GameObject go, Vector3 center, Vector3 size)
    {
        var c = go.AddComponent<BoxCollider>();
        c.center = center; c.size = size;
        go.layer = PropLayer;
    }

    // ------------------------------------------------------------------ date palm
    public static GameObject DatePalm(Transform parent, Vector3 pos, System.Random rnd)
    {
        var root = new GameObject("Date Palm");
        root.transform.SetParent(parent, true);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
        float height = 5.5f + (float)rnd.NextDouble() * 3.5f;
        root.transform.localScale = Vector3.one * (0.85f + height / 9f * 0.3f);
        if (Build.TryModel("DatePalm", root.transform, 0f, 0f) == null) Tree(root, TreeType.DatePalm, rnd);
        Blocker(root, new Vector3(0f, 1.5f, 0f), new Vector3(0.6f, 3f, 0.6f));
        return root;
    }

    // ------------------------------------------------------------------ acacia / sidr
    public static GameObject Acacia(Transform parent, Vector3 pos, System.Random rnd)
    {
        var root = new GameObject("Acacia");
        root.transform.SetParent(parent, true);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
        float s = 0.8f + (float)rnd.NextDouble() * 0.6f;
        root.transform.localScale = Vector3.one * s;
        if (Build.TryModel("Acacia", root.transform, 0f, 0f) == null) Tree(root, TreeType.Acacia, rnd);
        if (!WorldSolids.Shape(root, WorldSolids.Wood)) Blocker(root, new Vector3(0f, 1f, 0f), new Vector3(0.5f, 2f, 0.5f));
        return root;
    }

    public static GameObject Sidr(Transform parent, Vector3 pos, System.Random rnd)
    {
        var root = new GameObject("Sidr");
        root.transform.SetParent(parent, true);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
        float s = 0.8f + (float)rnd.NextDouble() * 0.5f;
        root.transform.localScale = Vector3.one * s;
        if (Build.TryModel("Sidr", root.transform, 0f, 0f) == null) Tree(root, TreeType.Sidr, rnd);
        if (!WorldSolids.Shape(root, WorldSolids.Wood)) Blocker(root, new Vector3(0f, 1f, 0f), new Vector3(0.6f, 2f, 0.6f));
        return root;
    }

    /// <summary>Ghaf (Prosopis cineraria): drought-proof desert tree with a drooping grey-green crown.</summary>
    public static GameObject Ghaf(Transform parent, Vector3 pos, System.Random rnd)
    {
        var root = new GameObject("Ghaf");
        root.transform.SetParent(parent, true);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
        root.transform.localScale = Vector3.one * (0.85f + (float)rnd.NextDouble() * 0.4f);
        if (Build.TryModel("Ghaf", root.transform, 0f, 0f) == null) Tree(root, TreeType.Ghaf, rnd);
        if (!WorldSolids.Shape(root, WorldSolids.Wood)) Blocker(root, new Vector3(0f, 1.2f, 0f), new Vector3(0.55f, 2.4f, 0.55f));
        return root;
    }

    /// <summary>Any species of TreeSpecies (athel, casuarina, mulberry...): model Resources/Models/&lt;name&gt; when there is one.</summary>
    public static GameObject Species(Transform parent, Vector3 pos, System.Random rnd, TreeType type)
    {
        if (type == TreeType.DatePalm) return DatePalm(parent, pos, rnd);
        if (type == TreeType.Acacia) return Acacia(parent, pos, rnd);
        if (type == TreeType.Sidr) return Sidr(parent, pos, rnd);
        if (type == TreeType.Eucalyptus) return Eucalyptus(parent, pos, rnd);
        var d = TreeSpecies.Of(type);
        var root = new GameObject(Vegetation.DisplayName(type));
        root.transform.SetParent(parent, true);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
        root.transform.localScale = d.scale * (0.85f + (float)rnd.NextDouble() * 0.35f);
        if (Build.TryModel(type.ToString(), root.transform, 0f, 0f) == null) Tree(root, type, rnd);
        if (!d.shrub && !WorldSolids.Shape(root, WorldSolids.Wood)) Blocker(root, new Vector3(0f, 1.2f, 0f), new Vector3(0.55f, 2.4f, 0.55f));
        return root;
    }

    /// <summary>Low desert shrub (green) or dry grass clump: no collider, walk-through.</summary>
    public static GameObject Shrub(Transform parent, Vector3 pos, System.Random rnd, bool dry)
    {
        var root = new GameObject(dry ? "Dry Shrub" : "Shrub");
        root.transform.SetParent(parent, true);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
        root.transform.localScale = Vector3.one * (0.7f + (float)rnd.NextDouble() * 0.6f);
        // CC0 scanned shrub (model catalog: Shrub / DryShrub), else the procedural one
        if (Build.TryModel(dry ? "DryShrub" : "Shrub", root.transform, 0f, 0f) == null) Tree(root, dry ? TreeType.DryShrub : TreeType.Shrub, rnd);
        return root;
    }

    // ------------------------------------------------------------------ Najdi farmhouse
    /// <summary>Mud-brick (tin) farmhouse: thick walls, stepped crenellations, rows of triangular vents, wooden door,
    /// water spouts and a corner tower. Footprint about 11 x 9 m; front (door) faces +Z of rot.</summary>
    public static GameObject NajdiHouse(Transform parent, Vector3 pos, Quaternion rot)
    {
        var root = new GameObject("Najdi Farmhouse");
        root.transform.SetParent(parent, true);
        root.transform.SetPositionAndRotation(pos, rot);
        var t = root.transform;
        if (Build.TryModel("NajdiHouse", t, 11f, 0f) == null)
        {
            var mud = L(LookMat.MudBrick, 1.04f, 1f, 0.95f); var mudDark = L(LookMat.MudBrick, 0.86f, 0.8f, 0.74f);
            var plaster = L(LookMat.Plaster, 0.96f, 0.9f, 0.8f); var hole = M(0.12f, 0.08f, 0.06f, 0f);
            var wood = L(LookMat.Wood, 0.9f, 0.75f, 0.6f); var woodLight = L(LookMat.Wood, 1.35f, 1.15f, 0.9f);
            var tri = ProcMesh.TrianglePrism();

            // main block, base band, parapet
            Build.Part(PrimitiveType.Cube, t, new Vector3(0f, 2.2f, 0f), new Vector3(10f, 4.4f, 8f), mud, "Walls");
            Build.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.35f, 0f), new Vector3(10.2f, 0.7f, 8.2f), mudDark, "Base");
            Build.Part(PrimitiveType.Cube, t, new Vector3(0f, 4.55f, 0f), new Vector3(10.15f, 0.3f, 8.15f), plaster, "Band");
            // corner tower (back-left)
            Build.Part(PrimitiveType.Cube, t, new Vector3(-4.2f, 3.3f, -3.2f), new Vector3(3f, 6.6f, 3f), mud, "Tower");
            Build.Part(PrimitiveType.Cube, t, new Vector3(-4.2f, 6.7f, -3.2f), new Vector3(3.1f, 0.25f, 3.1f), plaster, "TowerBand");

            // stepped/triangular crenellations (shurafat) along the roof edge and tower
            Crenels(t, tri, plaster, new Vector3(-5f, 4.7f, 4f), new Vector3(5f, 4.7f, 4f), 0f);
            Crenels(t, tri, plaster, new Vector3(-5f, 4.7f, -4f), new Vector3(-2.7f, 4.7f, -4f), 0f);
            Crenels(t, tri, plaster, new Vector3(5f, 4.7f, -4f), new Vector3(5f, 4.7f, 4f), 90f);
            Crenels(t, tri, plaster, new Vector3(-5f, 4.7f, -1.7f), new Vector3(-5f, 4.7f, 4f), 90f);
            Crenels(t, tri, plaster, new Vector3(-5.7f, 6.85f, -1.7f), new Vector3(-2.7f, 6.85f, -1.7f), 0f);

            // rows of triangular vents high on the walls (front, sides) and on the tower
            for (int i = 0; i < 7; i++)
                Shape(t, tri, hole, new Vector3(-3.6f + i * 1.2f, 3.6f, 4.02f), new Vector3(0.45f, 0.5f, 0.06f), 0f);
            for (int i = 0; i < 5; i++)
            {
                Shape(t, tri, hole, new Vector3(5.02f, 3.6f, -2.6f + i * 1.3f), new Vector3(0.45f, 0.5f, 0.06f), 90f);
                Shape(t, tri, hole, new Vector3(-5.02f, 3.6f, -0.2f + i * 1.0f), new Vector3(0.45f, 0.5f, 0.06f), 90f);
            }
            for (int i = 0; i < 3; i++)
                Shape(t, tri, hole, new Vector3(-5.2f + i * 1f, 5.6f, -1.68f), new Vector3(0.4f, 0.45f, 0.06f), 0f);

            // wooden door with a painted frame (Najdi doors are decorated), small windows with shutters
            Build.Part(PrimitiveType.Cube, t, new Vector3(1.2f, 1.3f, 4.03f), new Vector3(1.9f, 2.6f, 0.08f), plaster, "DoorFrame");
            Build.Part(PrimitiveType.Cube, t, new Vector3(1.2f, 1.2f, 4.07f), new Vector3(1.5f, 2.4f, 0.08f), wood, "Door");
            for (int i = 0; i < 4; i++)
                Build.Part(PrimitiveType.Cube, t, new Vector3(1.2f, 0.4f + i * 0.55f, 4.12f), new Vector3(1.4f, 0.06f, 0.03f), woodLight, "DoorBand");
            Shape(t, tri, woodLight, new Vector3(1.2f, 2.45f, 4.1f), new Vector3(1.2f, 0.45f, 0.05f), 0f);
            foreach (float x in new[] { -3f, 3.8f })
            {
                Build.Part(PrimitiveType.Cube, t, new Vector3(x, 1.8f, 4.03f), new Vector3(0.9f, 0.9f, 0.06f), plaster, "WindowFrame");
                Build.Part(PrimitiveType.Cube, t, new Vector3(x, 1.8f, 4.07f), new Vector3(0.7f, 0.7f, 0.06f), wood, "Shutter");
            }
            // wooden water spouts (marazim) and protruding roof beams
            foreach (float x in new[] { -3.5f, 0f, 3.5f })
                Build.Part(PrimitiveType.Cube, t, new Vector3(x, 4.25f, 4.35f), new Vector3(0.18f, 0.14f, 0.8f), wood, "Spout");
            for (int i = 0; i < 6; i++)
                Build.Part(PrimitiveType.Cylinder, t, new Vector3(5.15f, 4.15f, -3f + i * 1.2f), new Vector3(0.1f, 0.2f, 0.1f), wood, "Beam", new Vector3(0f, 0f, 90f));
            // low courtyard wall stub and a bench (dakka) by the door
            Build.Part(PrimitiveType.Cube, t, new Vector3(-0.8f, 0.3f, 4.5f), new Vector3(2f, 0.6f, 0.8f), mudDark, "Dakka");
        }
        var c = root.AddComponent<BoxCollider>(); c.center = new Vector3(0f, 2.3f, 0f); c.size = new Vector3(10.2f, 4.6f, 8.2f);
        var tower = new GameObject("TowerCollider"); tower.transform.SetParent(t, false);
        var tc = tower.AddComponent<BoxCollider>(); tc.center = new Vector3(-4.2f, 3.3f, -3.2f); tc.size = new Vector3(3f, 6.6f, 3f);
        var bench = new GameObject("DakkaCollider"); bench.transform.SetParent(t, false);
        var bc = bench.AddComponent<BoxCollider>(); bc.center = new Vector3(-0.8f, 0.3f, 4.5f); bc.size = new Vector3(2f, 0.6f, 0.8f);
        root.layer = PropLayer; tower.layer = PropLayer; bench.layer = PropLayer;
        return root;
    }

    private static void Crenels(Transform t, Mesh tri, Material mat, Vector3 from, Vector3 to, float yaw)
    {
        float len = Vector3.Distance(from, to);
        int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.9f));
        for (int i = 0; i <= n; i++)
        {
            Vector3 p = Vector3.Lerp(from, to, i / (float)n);
            Shape(t, tri, mat, p, new Vector3(0.55f, 0.6f, 0.25f), yaw);
        }
    }

    /// <summary>A triangle prism part (scale.x = base width, scale.y = height, scale.z = depth).</summary>
    public static GameObject Shape(Transform parent, Mesh mesh, Material mat, Vector3 localPos, Vector3 scale, float yaw)
    {
        var go = new GameObject("Triangle");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.transform.localEulerAngles = new Vector3(0f, yaw, 0f);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    // ------------------------------------------------------------------ greenhouse cooling
    /// <summary>
    /// Evaporative cooling pad (wet cellulose honeycomb with water pipe and gutter) on one long wall and exhaust fans on
    /// the opposite wall of a greenhouse, from its world bounds. Visual only (no colliders), mounted flush on the wall.
    /// </summary>
    public static GameObject CoolingPads(Transform parent, Bounds b, float groundY)
    {
        var root = new GameObject("Cooling Pads");
        root.transform.SetParent(parent, true);
        bool longX = b.size.x >= b.size.z;
        float length = longX ? b.size.x : b.size.z;
        float depth = longX ? b.size.z : b.size.x;
        float wallH = Mathf.Clamp(b.max.y - groundY, 2.5f, 8f);
        Vector3 along = longX ? Vector3.right : Vector3.forward;
        Vector3 outward = longX ? Vector3.forward : Vector3.right;
        Vector3 centre = new Vector3(b.center.x, groundY, b.center.z);
        var pad = M(0.42f, 0.33f, 0.22f, 0.2f); var padDark = M(0.3f, 0.23f, 0.15f, 0.2f);   // wet cellulose: dark brown, not a beige tarp
        var steel = Build.Mat(new Color(0.56f, 0.58f, 0.6f), 0.5f, 0.6f); var dark = M(0.12f, 0.12f, 0.13f, 0.4f);
        float padLen = length * 0.7f, padH = Mathf.Min(1.4f, wallH * 0.35f);
        Quaternion face = Quaternion.LookRotation(outward);

        // pad wall (+outward side)
        var padRoot = new GameObject("Pad").transform; padRoot.SetParent(root.transform, false);
        padRoot.SetPositionAndRotation(centre + outward * (depth * 0.5f + 0.08f), face);
        Build.Part(PrimitiveType.Cube, padRoot, new Vector3(0f, 0.4f + padH * 0.5f, 0f), new Vector3(padLen, padH, 0.12f), pad, "Cellulose");
        int strips = Mathf.Max(4, Mathf.RoundToInt(padLen / 0.6f));
        for (int i = 0; i <= strips; i++)
            Build.Part(PrimitiveType.Cube, padRoot, new Vector3(-padLen * 0.5f + i * padLen / strips, 0.4f + padH * 0.5f, 0.07f), new Vector3(0.04f, padH, 0.02f), padDark, "Flute");
        Build.Part(PrimitiveType.Cylinder, padRoot, new Vector3(0f, 0.5f + padH, 0.04f), new Vector3(0.12f, padLen * 0.5f, 0.12f), steel, "WaterPipe", new Vector3(0f, 0f, 90f));
        Build.Part(PrimitiveType.Cube, padRoot, new Vector3(0f, 0.32f, 0.08f), new Vector3(padLen, 0.16f, 0.25f), steel, "Gutter");
        Build.Part(PrimitiveType.Cube, padRoot, new Vector3(padLen * 0.5f + 0.4f, 0.45f, 0.4f), new Vector3(0.6f, 0.9f, 0.6f), steel, "PumpTank");

        // exhaust fans (-outward side)
        var fanRoot = new GameObject("Fans").transform; fanRoot.SetParent(root.transform, false);
        fanRoot.SetPositionAndRotation(centre - outward * (depth * 0.5f + 0.08f), Quaternion.LookRotation(-outward));
        int fans = Mathf.Clamp(Mathf.RoundToInt(length / 8f), 2, 4);
        for (int i = 0; i < fans; i++)
        {
            float x = (i - (fans - 1) * 0.5f) * (length * 0.7f / fans);
            Build.Part(PrimitiveType.Cube, fanRoot, new Vector3(x, 1.3f, 0f), new Vector3(1.3f, 1.3f, 0.14f), L(LookMat.Metal, 1.1f, 1.1f, 1.1f), "FanBox");
            Build.Part(PrimitiveType.Cylinder, fanRoot, new Vector3(x, 1.3f, 0.06f), new Vector3(1.1f, 0.02f, 1.1f), dark, "Fan", new Vector3(90f, 0f, 0f));
            for (int k = 0; k < 4; k++)
                Build.Part(PrimitiveType.Cube, fanRoot, new Vector3(x, 1.3f, 0.09f), new Vector3(1.15f, 0.04f, 0.02f), steel, "Guard", new Vector3(0f, 0f, k * 45f));
        }
        return root;
    }

    // ------------------------------------------------------------------ Nile Delta props (primitives, shared cached materials)
    /// <summary>Eucalyptus (kafour): tall pale trunk with a narrow, open blue-green crown; planted as windbreaks along Delta
    /// canals and roads. A model at Resources/Models/Eucalyptus replaces it.</summary>
    public static GameObject Eucalyptus(Transform parent, Vector3 pos, System.Random rnd)
    {
        var root = new GameObject("Eucalyptus");
        root.transform.SetParent(parent, true);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
        float s = 0.85f + (float)rnd.NextDouble() * 0.4f;
        root.transform.localScale = Vector3.one * s;
        if (Build.TryModel("Eucalyptus", root.transform, 0f, 0f) == null) Tree(root, TreeType.Eucalyptus, rnd);
        if (!WorldSolids.Shape(root, WorldSolids.Wood)) Blocker(root, new Vector3(0f, 1.5f, 0f), new Vector3(0.5f, 3f, 0.5f));
        return root;
    }

    /// <summary>Delta dovecote (burg hamam): a tapering mud-brick tower with rows of clay pots for pigeons, about 7 m high.</summary>
    public static GameObject PigeonTower(Transform parent, Vector3 pos)
    {
        var root = new GameObject("Pigeon Tower");
        root.transform.SetParent(parent, true);
        root.transform.position = pos;
        if (Build.TryModel("PigeonTower", root.transform, 0f, 0f) == null)
        {
            var mud = L(LookMat.MudBrick, 0.95f, 0.92f, 0.86f); var lime = L(LookMat.Plaster); var pot = M(0.24f, 0.17f, 0.12f);
            Build.Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 1.5f, 0f), new Vector3(3.2f, 1.5f, 3.2f), mud, "Base");
            Build.Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 4.2f, 0f), new Vector3(2.5f, 1.2f, 2.5f), lime, "Tower");
            Build.Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 6.1f, 0f), new Vector3(1.7f, 0.7f, 1.7f), lime, "Top");
            Build.Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 7f, 0f), new Vector3(1.4f, 0.9f, 1.4f), mud, "Dome");
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 45f + ring * 22.5f, r = ring == 0 ? 1.27f : 0.87f, y = ring == 0 ? 4f : 6f;
                    Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                    Build.Part(PrimitiveType.Cube, root.transform, d * r + new Vector3(0f, y, 0f), new Vector3(0.22f, 0.22f, 0.06f), pot, "Nest", new Vector3(0f, a, 0f));
                }
        }
        Blocker(root, new Vector3(0f, 1.5f, 0f), new Vector3(3f, 3f, 3f));
        return root;
    }

    /// <summary>Small market building with a flat roof and a coloured awning (cotton gin, rice mill, souq stall); door faces +Z of rot
    /// (toward the farm road). About 7 x 5 m.</summary>
    public static GameObject SellPoint(Transform parent, Vector3 pos, Quaternion rot, Color color)
    {
        var root = new GameObject("Sell Point");
        root.transform.SetParent(parent, true);
        root.transform.SetPositionAndRotation(pos, rot);
        var wall = LookLibrary.Tinted(LookMat.Plaster, color); var roof = L(LookMat.Concrete, 0.6f, 0.55f, 0.5f); var door = L(LookMat.Wood, 0.8f, 0.65f, 0.5f);
        var awning = Build.Mat(new Color(Mathf.Clamp01(color.r * 0.6f + 0.3f), color.g * 0.45f, color.b * 0.35f), 0.2f);
        Build.Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 1.7f, 0f), new Vector3(7f, 3.4f, 5f), wall, "Walls");
        Build.Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 3.5f, 0f), new Vector3(7.4f, 0.2f, 5.4f), roof, "Roof");
        Build.Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 1.1f, 2.51f), new Vector3(1.8f, 2.2f, 0.05f), door, "Door");
        Build.Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 2.6f, 3.1f), new Vector3(5.5f, 0.08f, 1.4f), awning, "Awning", new Vector3(-12f, 0f, 0f));
        for (int i = 0; i < 3; i++)
            Build.Part(PrimitiveType.Cube, root.transform, new Vector3(-2.2f + i * 2.2f, 0.4f, 3.3f), new Vector3(0.8f, 0.8f, 0.8f), L(LookMat.Hessian, 1.1f, 1.05f, 1f), "Sack");
        Blocker(root, new Vector3(0f, 1.7f, 0f), new Vector3(7f, 3.4f, 5f)); for (int i = 0; i < 3; i++) Blocker(root, new Vector3(-2.2f + i * 2.2f, 0.4f, 3.3f), new Vector3(0.8f, 0.8f, 0.8f));
        return root;
    }
}
