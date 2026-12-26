#if MAZRAA_URP
using UnityEngine;

/// <summary>What each phone tier may cost. The tier is the player's graphics preset (Low, Medium, High; Ultra counts as High).</summary>
public struct MobileLimits
{
    /// <summary>Picture height in pixels the 3D scene is drawn at (short side of the screen); the governor may go down to minLines.</summary>
    public int lines, minLines, msaa, shadowRes, cascades, lights, fps, mipLimit, maxBlobs;
    public float shadowDistance, farClip, pixelError, basemap, minScreenSize, lodBias;
    public bool bloom, clouds, /* HDR grading table: far too dark in the robot's High pictures, so off on every tier */ hdrGrade, terrainDetail;
}

public static class MobileTier
{
    public const int Low = 0, Mid = 1, High = 2;
    /// <summary>Budget the tiers are designed for. Draw calls are SRP-batched set-pass calls plus draws, memory is the whole process.</summary>
    public static readonly int[] DrawCallBudget = { 250, 450, 800 };
    public const int MemoryBudgetMB = 1200;

    private static readonly MobileLimits[] limits =
    {
        // Low: 3-4 GB phones. No sun shadows (blobs), one lamp per object, half-size textures.
        new MobileLimits { lines = 540, minLines = 400, msaa = 1, shadowRes = 512, cascades = 1, lights = 1, fps = 30, mipLimit = 1, maxBlobs = 48,
            shadowDistance = 0f, farClip = 900f, pixelError = 12f, basemap = 50f, minScreenSize = 0.022f, lodBias = 0.7f, bloom = false, clouds = false, hdrGrade = false, terrainDetail = false },
        // Mid: a mid-range phone of 2022 (Snapdragon 695, Helio G99, Exynos 1280): 30 fps.
        new MobileLimits { lines = 720, minLines = 480, msaa = 2, shadowRes = 1024, cascades = 1, lights = 2, fps = 30, mipLimit = 0, maxBlobs = 0,
            shadowDistance = 30f, farClip = 1400f, pixelError = 8f, basemap = 110f, minScreenSize = 0.015f, lodBias = 1f, bloom = false, clouds = true, hdrGrade = false, terrainDetail = true },
        // High: flagships from 2022 on (Snapdragon 8 Gen 1+, Dimensity 9000, Xclipse): 60 fps.
        new MobileLimits { lines = 1000, minLines = 620, msaa = 4, shadowRes = 2048, cascades = 2, lights = 4, fps = 60, mipLimit = 0, maxBlobs = 0,
            shadowDistance = 70f, farClip = 2200f, pixelError = 5f, basemap = 200f, minScreenSize = 0.008f, lodBias = 1.3f, bloom = true, clouds = true, hdrGrade = false, terrainDetail = true },
    };

    public static int Current => Mathf.Clamp(GraphicsEnhancer.Preset, Low, High);
    public static MobileLimits Limits => limits[Current];
    public static MobileLimits LimitsOf(int tier) => limits[Mathf.Clamp(tier, Low, High)];

    /// <summary>First-start guess from memory and GPU name; the player can change it in Settings.</summary>
    public static int Detect(int ramMB, string gpu, bool vulkan)
    {
        gpu = (gpu ?? "").ToLowerInvariant();
        if (ramMB < 3500 || !vulkan) return Low;
        int n = FirstNumber(gpu);
        int tier = Mid;
        if (gpu.Contains("adreno")) tier = n >= 730 ? High : n >= 610 ? Mid : Low;                        // 730 = 8 Gen 1, 619 = SD 695
        else if (gpu.Contains("mali-t")) tier = Low;
        else if (gpu.Contains("mali-g")) tier = n >= 710 && !gpu.Contains("mc1") && !gpu.Contains("mc2") ? High : n == 31 || n == 51 || n == 52 || n == 71 ? Low : Mid;
        else if (gpu.Contains("immortalis") || gpu.Contains("xclipse")) tier = High;
        else if (gpu.Contains("powervr")) tier = Low;
        if (tier == High && ramMB < 5500) tier = Mid;
        return tier;
    }

    private static int FirstNumber(string s)
    {
        int v = 0; bool any = false;
        foreach (char c in s) { if (c >= '0' && c <= '9') { v = v * 10 + (c - '0'); any = true; } else if (any) break; }
        return v;
    }
}
#endif
