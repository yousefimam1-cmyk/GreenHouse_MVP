using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace UnityRoom
{
    public class SaveData { public int coins, sales; public float goldenIn; public bool goldenReady; }

    /// <summary>Small versioned JSON file. A broken file is set aside and the .bak copy (or a fresh start) used.</summary>
    public static class Save
    {
        public const int Version = 1;
        public const string FileName = "unity-room-save.json";

        public static string ToJson(SaveData d) => string.Format(CultureInfo.InvariantCulture,
            "{{\"version\":{0},\"coins\":{1},\"sales\":{2},\"goldenIn\":{3:0.##},\"goldenReady\":{4}}}",
            Version, d.coins, d.sales, d.goldenIn, d.goldenReady ? "true" : "false");

        /// <summary>Null if the text is cut off, from another version or has bad values.</summary>
        public static SaveData Parse(string json)
        {
            if (json == null) return null;
            json = json.Trim();
            if (!json.StartsWith("{") || !json.EndsWith("}")) return null;
            if (!Int(json, "version", out int v) || v != Version) return null;
            var d = new SaveData();
            if (!Int(json, "coins", out d.coins) || !Int(json, "sales", out d.sales)) return null;
            if (!float.TryParse(Value(json, "goldenIn"), NumberStyles.Float, CultureInfo.InvariantCulture, out d.goldenIn)) return null;
            if (!(d.goldenIn >= -60 && d.goldenIn <= 3600)) return null;
            d.goldenReady = Value(json, "goldenReady") == "true";
            return d;
        }

        public static SaveData Load(string path)
        {
            var d = Read(path);
            if (d != null) return d;
            try { if (File.Exists(path)) File.Copy(path, path + ".broken", true); } catch (Exception) { }
            return Read(path + ".bak") ?? new SaveData();
        }

        public static bool Write(string path, SaveData data)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                File.WriteAllText(path + ".tmp", ToJson(data));
                if (Read(path) != null) File.Copy(path, path + ".bak", true);   // keep only good backups
                File.Copy(path + ".tmp", path, true);
                File.Delete(path + ".tmp");
                return true;
            }
            catch (Exception) { return false; }
        }

        static SaveData Read(string path)
        {
            try { return File.Exists(path) ? Parse(File.ReadAllText(path)) : null; }
            catch (Exception) { return null; }
        }

        static string Value(string json, string key) => Regex.Match(json, "\"" + key + "\"\\s*:\\s*([^,}\\s]+)").Groups[1].Value;
        static bool Int(string json, string key, out int n) =>
            int.TryParse(Value(json, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n >= 0;
    }
}
