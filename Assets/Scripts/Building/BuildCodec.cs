using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

/// <summary>
/// Building parts as text: the save and the co-op state ("1" + base64: id table, owners, then one record per part) and
/// blueprints, which players can send to each other as a short code (MZ1-...). Numbers are written byte by byte, so
/// every platform reads the same thing; everything read is checked, because a blueprint code comes from other people.
/// </summary>
public static class BuildCodec
{
    public const string BlueprintPrefix = "MZ1-";

    private sealed class W
    {
        public readonly List<byte> b = new List<byte>();
        public void U8(int v) => b.Add((byte)v);
        public void VarU(uint v) { while (v >= 128) { b.Add((byte)(v | 128)); v >>= 7; } b.Add((byte)v); }
        public void Var(int v) => VarU((uint)((v << 1) ^ (v >> 31)));
        public void Str(string s) { var u = Encoding.UTF8.GetBytes(s ?? ""); VarU((uint)u.Length); b.AddRange(u); }
    }
    private sealed class R
    {
        public byte[] b; public int at;
        public int U8() { if (at >= b.Length) throw new FormatException("short"); return b[at++]; }
        public uint VarU() { uint v = 0; int s = 0; while (true) { int x = U8(); v |= (uint)(x & 127) << s; if (x < 128) return v; s += 7; if (s > 28) throw new FormatException("number"); } }
        public int Var() { uint v = VarU(); return (int)(v >> 1) ^ -(int)(v & 1); }
        public string Str(int max) { int n = (int)VarU(); if (n > max || at + n > b.Length) throw new FormatException("text"); at += n; return Encoding.UTF8.GetString(b, at - n, n); }
    }

    private static int Mm(float v) => Mathf.RoundToInt(v * 1000f);

    /// <summary>Parts with uid, owner and condition.</summary>
    public static string Encode(ICollection<BuildPiece> parts)
    {
        var w = new W(); var ids = new List<string>(); var owners = new List<string>(); var idAt = new Dictionary<string, int>(); var ownerAt = new Dictionary<string, int>();
        foreach (var p in parts)
        {
            if (!idAt.ContainsKey(p.def.id)) { idAt[p.def.id] = ids.Count; ids.Add(p.def.id); }
            if (!ownerAt.ContainsKey(p.owner ?? "")) { ownerAt[p.owner ?? ""] = owners.Count; owners.Add(p.owner ?? ""); }
        }
        w.VarU((uint)ids.Count); foreach (var s in ids) w.Str(s);
        w.VarU((uint)owners.Count); foreach (var s in owners) w.Str(s);
        w.VarU((uint)parts.Count);
        int uid = 0, x = 0, y = 0, z = 0;
        foreach (var p in parts)
        {
            w.VarU((uint)idAt[p.def.id]);
            w.Var(p.uid - uid); uid = p.uid;
            int px = Mm(p.pos.x), py = Mm(p.pos.y), pz = Mm(p.pos.z);
            w.Var(px - x); w.Var(py - y); w.Var(pz - z); x = px; y = py; z = pz;   // neighbours are close: small numbers
            w.VarU((uint)(Mathf.RoundToInt(p.yaw * 10f) % 3600));
            w.U8((p.kit & 1) | ((p.tier & 3) << 1) | (p.grounded ? 8 : 0) | (p.open ? 16 : 0));
            w.Var(Mathf.RoundToInt(p.ext * 100f));
            w.U8(Mathf.Clamp(Mathf.CeilToInt(p.hp), 0, 100));
            w.VarU((uint)ownerAt[p.owner ?? ""]);
        }
        return "1" + Convert.ToBase64String(w.b.ToArray());
    }

    /// <summary>Parts from Encode. Unknown part ids (a later version) are left out; a damaged text gives null.</summary>
    public static List<BuildPiece> Decode(string text)
    {
        var l = new List<BuildPiece>();
        if (string.IsNullOrEmpty(text)) return l;
        if (text[0] != '1') return null;
        try
        {
            var r = new R { b = Convert.FromBase64String(text.Substring(1)) };
            var defs = new PartDef[r.VarU()]; for (int i = 0; i < defs.Length; i++) defs[i] = BuildData.Find(r.Str(60));
            var owners = new string[r.VarU()]; for (int i = 0; i < owners.Length; i++) owners[i] = r.Str(200);
            int n = (int)r.VarU();
            if (n > 20000) return null;
            int uid = 0, x = 0, y = 0, z = 0;
            for (int i = 0; i < n; i++)
            {
                var p = new BuildPiece { def = defs[r.VarU()] };
                uid += r.Var(); p.uid = uid;
                x += r.Var(); y += r.Var(); z += r.Var();
                p.pos = new Vector3(x / 1000f, y / 1000f, z / 1000f);
                p.yaw = r.VarU() / 10f;
                int f = r.U8(); p.kit = f & 1; p.tier = (f >> 1) & 3; p.grounded = (f & 8) != 0; p.open = (f & 16) != 0;
                p.ext = Mathf.Clamp(r.Var() / 100f, -6f, 6f);
                p.hp = Mathf.Clamp(r.U8(), 1, 100);
                p.owner = owners[r.VarU()];
                if (p.def != null) l.Add(p);
            }
            return l;
        }
        catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException || e is ArgumentException || e is OverflowException) { return null; }
    }

    // ------------------------------------------------------------------ blueprints

    /// <summary>A plan for BuildSite.Lay: poses relative to the first foundation (its place, height and angle become zero).</summary>
    public static List<BuildPiece> Plan(List<BuildPiece> parts)
    {
        var r = new List<BuildPiece>();
        if (parts == null || parts.Count == 0) return r;
        BuildPiece root = null;
        foreach (var p in parts) if (p.def.type == PartClass.Foundation && (root == null || p.uid < root.uid)) root = p;
        if (root == null) root = parts[0];
        foreach (var p in parts)
        {
            var c = p.Copy(); c.pos = root.Local(p.pos); c.yaw = Mathf.Repeat(p.yaw - root.yaw, 360f); c.uid = 0; c.owner = ""; c.hp = 100f; c.open = false;
            r.Add(c);
        }
        return r;
    }

    /// <summary>A plan as a code to share. Column by column in centimetres, then deflated: a small house is about 200 letters.</summary>
    public static string ToCode(List<BuildPiece> plan)
    {
        if (plan == null || plan.Count == 0 || plan.Count > BuildSite.MaxBlueprint) return "";
        var l = new List<BuildPiece>(plan);
        l.Sort((a, b) => { int c = string.CompareOrdinal(a.def.id, b.def.id); if (c == 0) c = a.pos.y.CompareTo(b.pos.y); if (c == 0) c = a.pos.x.CompareTo(b.pos.x); return c != 0 ? c : a.pos.z.CompareTo(b.pos.z); });
        var w = new W(); var ids = new List<string>();
        foreach (var p in l) if (!ids.Contains(p.def.id)) ids.Add(p.def.id);
        w.VarU((uint)ids.Count); foreach (var s in ids) w.Str(s);
        w.VarU((uint)l.Count);
        foreach (var p in l) w.U8(ids.IndexOf(p.def.id));
        foreach (var p in l) w.U8((p.kit & 1) | ((p.tier & 3) << 1) | (p.grounded ? 8 : 0));
        foreach (var p in l) w.VarU((uint)(Mathf.RoundToInt(p.yaw * 10f) % 3600));
        int last = 0; foreach (var p in l) { int v = Mathf.RoundToInt(p.pos.y * 100f); w.Var(v - last); last = v; }
        last = 0; foreach (var p in l) { int v = Mathf.RoundToInt(p.pos.x * 100f); w.Var(v - last); last = v; }
        last = 0; foreach (var p in l) { int v = Mathf.RoundToInt(p.pos.z * 100f); w.Var(v - last); last = v; }
        int sum = 7; foreach (var b in w.b) sum = (sum * 31 + b) & 255;
        w.U8(sum);
        using (var ms = new MemoryStream())
        {
            using (var z = new DeflateStream(ms, CompressionMode.Compress, true)) z.Write(w.b.ToArray(), 0, w.b.Count);
            return BlueprintPrefix + Convert.ToBase64String(ms.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }
    }

    /// <summary>Plan from a code, or null when it is not a valid blueprint (typing error, unknown parts, too big).</summary>
    public static List<BuildPiece> FromCode(string code)
    {
        try
        {
            code = (code ?? "").Trim();
            if (!code.StartsWith(BlueprintPrefix, StringComparison.Ordinal) || code.Length > 20000) return null;
            string s = code.Substring(BlueprintPrefix.Length).Replace('-', '+').Replace('_', '/');
            var packed = Convert.FromBase64String(s + new string('=', (4 - s.Length % 4) % 4));
            var buf = new List<byte>();
            using (var z = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress))
            {
                var part = new byte[4096]; int n;
                while ((n = z.Read(part, 0, part.Length)) > 0) { for (int i = 0; i < n; i++) buf.Add(part[i]); if (buf.Count > 65536) return null; }
            }
            if (buf.Count < 3) return null;
            int sum = 7; for (int i = 0; i < buf.Count - 1; i++) sum = (sum * 31 + buf[i]) & 255;
            if (sum != buf[buf.Count - 1]) return null;
            var r = new R { b = buf.ToArray() };
            uint kinds = r.VarU(); if (kinds == 0 || kinds > 200) return null;
            var defs = new PartDef[kinds]; for (int i = 0; i < kinds; i++) { defs[i] = BuildData.Find(r.Str(60)); if (defs[i] == null) return null; }
            int count = (int)r.VarU(); if (count < 1 || count > BuildSite.MaxBlueprint) return null;
            var l = new List<BuildPiece>(count);
            for (int i = 0; i < count; i++) l.Add(new BuildPiece { def = defs[r.U8()] });
            foreach (var p in l) { int f = r.U8(); p.kit = f & 1; p.tier = (f >> 1) & 3; p.grounded = (f & 8) != 0; }
            foreach (var p in l) p.yaw = r.VarU() % 3600 / 10f;
            var v = new int[3][];
            for (int a = 0; a < 3; a++) { v[a] = new int[count]; int at = 0; for (int i = 0; i < count; i++) { at += r.Var(); if (Mathf.Abs(at) > 20000) return null; v[a][i] = at; } }
            for (int i = 0; i < count; i++) l[i].pos = new Vector3(v[1][i] / 100f, v[0][i] / 100f, v[2][i] / 100f);
            return l;
        }
        catch (Exception e) when (e is FormatException || e is InvalidDataException || e is IndexOutOfRangeException || e is ArgumentException || e is OverflowException || e is IOException) { return null; }
    }
}
