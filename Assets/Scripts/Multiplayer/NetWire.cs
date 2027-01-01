using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

/// <summary>
/// What goes over the wire, the same on every platform (PC and Android play together): each message is UTF-8 text with
/// a 1-byte flag and an explicit length, deflated when that is smaller. No struct is ever copied as raw bytes, so byte
/// order and padding cannot differ. Protocol goes up when an existing message changes shape.
/// </summary>
public static class NetWire
{
    /// <summary>Both players must have the same number (NetHandshake).</summary>
    public const int Protocol = 2;
    /// <summary>Largest message after unpacking (characters are at least one byte each): protects against decompression bombs.</summary>
    public const int MaxText = 1 << 20;
    /// <summary>Host: longest message accepted from a guest (a shared blueprint is the longest).</summary>
    public const int MaxFromGuest = 32768;
    /// <summary>Unreliable messages must fit one packet on mobile networks.</summary>
    public const int MaxUnreliable = 1000;
    private const byte Plain = 0, Deflated = 1;
    private const int CompressFrom = 200;

    public static byte[] Pack(string msg)
    {
        byte[] body = Encoding.UTF8.GetBytes(msg ?? "");
        byte flag = Plain;
        if (body.Length >= CompressFrom)
        {
            byte[] small = Deflate(body);
            if (small.Length < body.Length) { body = small; flag = Deflated; }
        }
        var all = new byte[body.Length + 5];
        all[0] = flag;
        for (int i = 0; i < 4; i++) all[1 + i] = (byte)(body.Length >> (8 * i));   // written byte by byte: no platform byte order
        Buffer.BlockCopy(body, 0, all, 5, body.Length);
        return all;
    }

    /// <summary>Null when the data is damaged, too large or not ours.</summary>
    public static string Unpack(byte[] data)
    {
        if (data == null || data.Length < 5) return null;
        int n = data[1] | (data[2] << 8) | (data[3] << 16) | (data[4] << 24);
        if (n < 0 || n > data.Length - 5 || data[0] > Deflated) return null;
        try
        {
            if (data[0] == Plain) return n > MaxText ? null : Encoding.UTF8.GetString(data, 5, n);
            using (var input = new DeflateStream(new MemoryStream(data, 5, n), CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                var buf = new byte[4096];
                int r;
                while ((r = input.Read(buf, 0, buf.Length)) > 0)
                {
                    if (output.Length + r > MaxText) return null;
                    output.Write(buf, 0, r);
                }
                return Encoding.UTF8.GetString(output.ToArray());
            }
        }
        catch (Exception) { return null; }
    }

    private static byte[] Deflate(byte[] raw)
    {
        using (var ms = new MemoryStream())
        {
            using (var d = new DeflateStream(ms, CompressionMode.Compress, true)) d.Write(raw, 0, raw.Length);
            return ms.ToArray();
        }
    }

    /// <summary>FNV-1a over UTF-16 units: the same on every platform (string.GetHashCode is not).</summary>
    public static uint Hash(string s)
    {
        uint h = 2166136261;
        if (s != null) foreach (char c in s) { h = (h ^ (byte)c) * 16777619; h = (h ^ (byte)(c >> 8)) * 16777619; }
        return h;
    }
}

/// <summary>Numbers and positions as text, the same in every language and on every platform. Use these in actions and sections.</summary>
public static class NetText
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Three decimals.</summary>
    public static string F(float v) => NetProtocol.F(v);
    public static string I(long v) => NetProtocol.I(v);
    /// <summary>Position to the centimetre.</summary>
    public static string V(Vector3 v) => v.x.ToString("0.##", Inv) + "," + v.y.ToString("0.##", Inv) + "," + v.z.ToString("0.##", Inv);
    /// <summary>Angle in whole degrees, 0-359.</summary>
    public static string A(float degrees) => I(((Mathf.RoundToInt(degrees) % 360) + 360) % 360);

    public static float PF(string s) => NetProtocol.PF(s);
    public static int PI(string s) => NetProtocol.PI(s);
    public static Vector3 PV(string s) => FarmNet.PV(s);
    /// <summary>Argument i, or "" when the sender left it out.</summary>
    public static string Arg(string[] a, int i) => NetProtocol.Field(a, i);

    /// <summary>Any text made safe to put in a field: control characters (the wire separators, tabs, new lines) become \hh.</summary>
    public static string Escape(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new StringBuilder(s.Length + 8);
        foreach (char c in s)
            if (c < ' ' || c == '\\') sb.Append('\\').Append(((int)c).ToString("x2", Inv));
            else sb.Append(c);
        return sb.ToString();
    }

    public static string Unescape(string s)
    {
        if (string.IsNullOrEmpty(s) || s.IndexOf('\\') < 0) return s ?? "";
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            int v;
            if (s[i] == '\\' && i + 2 < s.Length && int.TryParse(s.Substring(i + 1, 2), NumberStyles.HexNumber, Inv, out v)) { sb.Append((char)v); i += 2; }
            else sb.Append(s[i]);
        }
        return sb.ToString();
    }
}

/// <summary>Token bucket: how many messages of one kind a guest may send.</summary>
public class NetRate
{
    private readonly float perSecond, burst;
    private float tokens, last;
    public NetRate(float perSecond, float burst) { this.perSecond = perSecond; this.burst = burst; tokens = burst; last = float.NaN; }

    public bool Take(float now)
    {
        if (!float.IsNaN(last)) tokens = Mathf.Min(burst, tokens + Mathf.Max(0f, now - last) * perSecond);
        last = now;
        if (tokens < 1f) return false;
        tokens -= 1f;
        return true;
    }
}
