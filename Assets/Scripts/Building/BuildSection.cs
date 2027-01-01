/// <summary>Everything players built, for the guests of a shared farm (NET.md section "build"); changes go as small events.</summary>
public class BuildSection : INetSection
{
    public string Id => "build";
    public float Every => 2f;
    public string Capture() => BuildNet.Capture();
    public void Apply(string data) { if (Buildings.Instance != null) { Buildings.Instance.EnterVisit(); BuildNet.Apply(data); } }
    public void OnEvent(string data)
    {
        if (Buildings.Instance == null) return;
        var p = (data ?? "").Split('|');
        if (p.Length >= 3) BuildNet.OnEvent(p[0], p[1], p[2]);
    }
    public void RestoreLocal() { if (Buildings.Instance != null) Buildings.Instance.LeaveVisit(); }
}
