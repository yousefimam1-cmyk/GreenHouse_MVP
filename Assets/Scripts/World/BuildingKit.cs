using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Doors, windows, spouts, tanks, balconies... of our building kit (Tools/blender/build_buildkit.py), all on one atlas
/// material. They are merged into a place's own mesh, so a whole village of them costs one draw call and no objects.
/// A piece stands with its back on a wall: x = to the viewer's right, y up, +z out of the wall, origin bottom middle.
/// </summary>
public static class BuildingKit
{
    public class Piece { public Vector3[] v; public Vector2[] uv; public int[] t; }
    private static Dictionary<string, Piece> all;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => all = null;

    public static Piece Get(string name)
    {
        if (all == null) Load();
        return all.TryGetValue(name, out var p) ? p : null;
    }

    private static void Load()
    {
        all = new Dictionary<string, Piece>();
        var data = Resources.Load<TextAsset>("Data/buildkit");
        if (data == null || data.bytes == null) return;
        using (var r = new BinaryReader(new MemoryStream(data.bytes)))
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                string name = System.Text.Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
                int nv = r.ReadInt32(), ni = r.ReadInt32();
                var p = new Piece { v = new Vector3[nv], uv = new Vector2[nv], t = new int[ni] };
                for (int i = 0; i < nv; i++)
                {
                    p.v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    r.ReadSingle(); r.ReadSingle(); r.ReadSingle();   // normals are made again with the merged mesh
                    p.uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                }
                for (int i = 0; i < ni; i++) p.t[i] = r.ReadUInt16();
                all[name] = p;
            }
    }

    /// <summary>Put a piece into a mesh. False when the kit or its texture is not in the build: the caller draws plain boxes then.</summary>
    public static bool Put(WorldMesh m, string name, Vector3 at, Quaternion q, float sx = 1f, float sy = 1f, float sz = 1f)
    {
        var p = Get(name);
        if (p == null || !LookLibrary.IsTextured(LookMat.BuildKit)) return false;
        m.AddPiece(LookLibrary.Get(LookMat.BuildKit), p.v, p.uv, p.t, at, q, new Vector3(sx, sy, sz));
        return true;
    }
}
