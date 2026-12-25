using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>What the loaded textures and meshes weigh (estimated from their size and format, so it also works in release builds).</summary>
public static class MemoryReport
{
    /// <summary>Bits per pixel of a texture format (block-compressed formats included).</summary>
    public static int Bits(TextureFormat f)
    {
        string n = f.ToString();
        if (n == "DXT1" || n == "DXT1Crunched" || n == "BC4") return 4;
        if (n.StartsWith("DXT5") || n.StartsWith("BC") || n == "R8" || n == "Alpha8") return 8;
        if (n.StartsWith("ASTC")) return n.EndsWith("4x4") ? 8 : n.EndsWith("6x6") ? 4 : 2;
        if (n.Contains("Half") || n == "RGBA64") return 64;
        if (n.Contains("Float")) return 128;
        if (n == "R16" || n == "RG16" || n == "RGB565" || n == "RGBA4444") return 16;
        return 32;
    }

    public static float TextureMb(int w, int h, TextureFormat f, bool mips, bool readable) => (float)w * h * Bits(f) / 8f * (mips ? 1.333f : 1f) * (readable ? 2f : 1f) / 1048576f;

    public static string Text(int top)
    {
        var sb = new StringBuilder();
        var rows = new List<KeyValuePair<float, string>>(); float sum = 0f; int n = 0;
        foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>())
        {
            if (t == null) continue;
            float mb = TextureMb(t.width, t.height, t.format, t.mipmapCount > 1, t.isReadable);
            sum += mb; n++; rows.Add(new KeyValuePair<float, string>(mb, t.name + " " + t.width + "x" + t.height + " " + t.format + (t.isReadable ? " (readable: counted twice)" : "")));
        }
        List(sb, "Textures", n, sum, rows, top);
        rows.Clear(); sum = 0f; n = 0; long tris = 0;
        foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>())
        {
            if (m == null) continue;
            float mb = m.vertexCount * 48f * (m.isReadable ? 2f : 1f) / 1048576f; sum += mb; n++; tris += m.vertexCount;
            rows.Add(new KeyValuePair<float, string>(mb, m.name + " " + m.vertexCount + " vertices" + (m.isReadable ? " (readable: counted twice)" : "")));
        }
        List(sb, "Meshes (" + (tris / 1000) + "k vertices)", n, sum, rows, top);
        return sb.ToString();
    }

    private static void List(StringBuilder sb, string what, int n, float sum, List<KeyValuePair<float, string>> rows, int top)
    {
        rows.Sort((a, b) => b.Key.CompareTo(a.Key));
        sb.Append("\n").Append(what).Append(": ").Append(n).Append(", about ").Append(sum.ToString("0")).Append(" MB\n");
        for (int i = 0; i < rows.Count && i < top; i++) sb.Append("- ").Append(rows[i].Key.ToString("0.0")).Append(" MB  ").Append(rows[i].Value).Append('\n');
    }
}
