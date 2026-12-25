using UnityEngine;

/// <summary>
/// Guests may gather, craft and build on a shared farm when the host gave them the level for it (NET.md): gathering,
/// crafting, building, improving and repairing need a Helper (the default for friends); taking down or moving what
/// others built and claiming camps need a Partner; doors are for everyone. The host does every change and pays from the
/// farm's store; everyone gets the result as sections.
/// </summary>
public static class CoopMaking
{
    public static void Register()
    {
        foreach (var id in CraftNet.Actions)
        {
            string a = id;
            NetActions.Register(a, a == "craft.sell" ? NetPermission.Partner : NetPermission.Helper, (who, args) => CraftNet.Handle(who.Position, a, args));
        }
        CraftNet.Send = (a, args) => NetActions.Do(a, args);
        NetWorld.Register(new TextSection("craft", 1f, () => Crafting.Instance != null ? Crafting.Instance.Capture() : null, t => { if (Crafting.Instance != null) Crafting.Instance.Apply(t); }, () => { if (Crafting.Instance != null) Crafting.Instance.ReloadLocal(); }));
        NetWorld.Register(new TextSection("gather", 0.5f, () => GatherNodes.Instance != null ? GatherNodes.Instance.Capture() : null, t => { if (GatherNodes.Instance != null) GatherNodes.Instance.Apply(t); }, () => { if (GatherNodes.Instance != null) GatherNodes.Instance.ReloadLocal(); }));

        foreach (var id in BuildNet.Actions)
        {
            string a = id;
            var need = a == "door" ? NetPermission.Visitor : a == "camp" ? NetPermission.Partner : NetPermission.Helper;
            NetActions.Register("build." + a, need, (who, args) => BuildNet.ForGuest(who, a, args));
        }
        NetWorld.Register(new BuildSection());
    }

    /// <summary>A section made of three functions.</summary>
    private sealed class TextSection : INetSection
    {
        private readonly System.Func<string> capture; private readonly System.Action<string> apply; private readonly System.Action restore; private string last;
        public TextSection(string id, float every, System.Func<string> capture, System.Action<string> apply, System.Action restore) { Id = id; Every = every; this.capture = capture; this.apply = apply; this.restore = restore; }
        public string Id { get; private set; }
        public float Every { get; private set; }
        public string Capture() => capture();
        public void Apply(string data) { if (data == last) return; last = data; apply(data); }
        public void OnEvent(string data) { }
        public void RestoreLocal() { last = null; restore(); }
    }
}
