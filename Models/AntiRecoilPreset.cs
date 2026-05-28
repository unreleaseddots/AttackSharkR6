namespace AttackSharkR6.Models;

public class AntiRecoilPreset
{
    public string Name { get; set; } = "Novo Preset";
    public List<AntiRecoilStep> Steps { get; set; } = new();
    public ushort MacroID { get; set; } = 100;
    public int HwButtonIndex { get; set; } = 0;
    public string Shortcut { get; set; } = "";
}
