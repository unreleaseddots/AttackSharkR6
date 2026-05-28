using AttackSharkR6.Core;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AttackSharkR6.ViewModels;

public partial class KeyBindingViewModel : ObservableObject
{
    private readonly Protocolo _protocolo;

    private static readonly Dictionary<string, byte> HwButtonId = new()
    {
        { "1", 1 }, { "2", 2 }, { "3", 3 },
        { "4", 4 }, { "5", 5 },   // upper side = hwId 4, lower side = hwId 5
        { "6", 16 }, { "7", 17 },
    };

    [ObservableProperty] private byte _profileId;

    public bool Conectado => _protocolo.Conectado;

    private readonly Dictionary<string, string> _labels = new()
    {
        {"1","..."}, {"2","..."}, {"3","..."}, {"4","..."}, {"5","..."}, {"6","..."}, {"7","..."}
    };

    public event Action<string, string>? LabelAtualizado;

    public KeyBindingViewModel(Protocolo protocolo) => _protocolo = protocolo;

    public async Task CarregarAsync()
    {
        if (!_protocolo.Conectado) return;
        try { ProfileId = await Task.Run(() => _protocolo.GetProfileAtivo()); }
        catch { return; }

        foreach (var (tag, hwId) in HwButtonId)
        {
            try
            {
                var resp = await Task.Run(() => _protocolo.GetButton(ProfileId, hwId));
                AtualizarLabel(tag, DescricaoBotao(resp));
            }
            catch { }
        }
    }

    public async Task SetBindingAsync(string tag, byte funcId, byte[] data, string label)
    {
        AtualizarLabel(tag, label);
        if (_protocolo.Conectado && HwButtonId.TryGetValue(tag, out var hwId))
            try { await Task.Run(() => _protocolo.SetButton(ProfileId, hwId, funcId, data)); } catch { }
    }

    private void AtualizarLabel(string tag, string label)
    {
        _labels[tag] = label;
        LabelAtualizado?.Invoke(tag, label);
    }

    public static string DescricaoBotao(byte[] resp)
    {
        if (resp == null || resp.Length < 14) return "?";
        if (resp[1] != 0xA1) return "--";
        // DEBUG: show raw bytes so we can identify the actual layout
        return $"[{resp[7]:X2} {resp[8]:X2} | {resp[9]:X2} {resp[10]:X2} {resp[11]:X2} {resp[12]:X2} {resp[13]:X2}]";
#pragma warning disable CS0162
        return resp[9] switch
        {
            0 => "Disabled",
            1 => resp[11] switch
            {
                1  => "Left Button",
                2  => "Right Button",
                3  => "Middle Button",
                4  => "Backward",
                5  => "Forward",
                16 => "Scroll Up",
                17 => "Scroll Down",
                _  => $"Button {resp[11]}",
            },
            7 => resp[11] switch
            {
                0 => "DPI Loop",
                1 => "DPI Up",
                2 => "DPI Down",
                _ => "DPI",
            },
            0x10 => $"Macro×{resp[13]}-{(resp[11] << 8 | resp[12]):D4}",
            0x11 => $"Macro Loop-{(resp[11] << 8 | resp[12]):D4}",
            0x12 => $"Macro Toggle-{(resp[11] << 8 | resp[12]):D4}",
            _ => $"Func {resp[9]}",
        };
#pragma warning restore CS0162
    }
}
