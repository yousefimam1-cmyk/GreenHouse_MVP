using UnityEngine;

/// <summary>
/// Shader warm-up during the loading screen, so the first look at a new material does not hitch mid-game.
/// Uses Resources/Shaders/MazraaShaders.shadervariants when it exists (record it in the editor: Project Settings >
/// Graphics > Shader Loading > "Save to asset..." after playing through farm, town and menus), warmed a few variants
/// per frame (WarmUpProgressively) while LoadingOverlay is up. Without a collection it does nothing: a blanket
/// Shader.WarmupAllShaders on HDRP takes far too long on a loading screen.
/// </summary>
public static class ShaderPrewarm
{
    public const string CollectionPath = "Shaders/MazraaShaders";
    public const int VariantsPerFrame = 8;
    private static ShaderVariantCollection collection;
    private static bool looked;

    public static bool Done { get; private set; }
    public static bool HasCollection => collection != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { collection = null; looked = false; Done = false; }

    /// <summary>Warm a few more variants; true when finished (or there is nothing to warm).</summary>
    public static bool Step()
    {
        if (Done) return true;
        if (!looked)
        {
            looked = true;
            collection = Resources.Load<ShaderVariantCollection>(CollectionPath);
            if (collection == null) { Done = true; return true; }
        }
        if (collection == null || collection.isWarmedUp) { Done = true; return true; }
        Done = collection.WarmUpProgressively(VariantsPerFrame);
        return Done;
    }
}
