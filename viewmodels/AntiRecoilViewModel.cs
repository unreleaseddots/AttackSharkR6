using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using AttackSharkR6.Core;
using AttackSharkR6.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AttackSharkR6.ViewModels;

public partial class AntiRecoilViewModel : ObservableObject
{
    private readonly Protocolo? _protocolo;
    private CancellationTokenSource? _cts;

    public ObservableCollection<AntiRecoilStep> Steps { get; } = new();
    public volatile AntiRecoilStep[] Snapshot = [];

    [ObservableProperty] private bool _ativo;
    [ObservableProperty] private double _multiplicador = 1.0;
    [ObservableProperty] private int _vkGatilho = 0x01;
    [ObservableProperty] private string _macroId = "100";
    [ObservableProperty] private int _hwButtonIndex;
    [ObservableProperty] private string _shortcut = "";
    [ObservableProperty] private int _presetIdx = -1;

    public ObservableCollection<string> PresetNames { get; } = new();

    public bool Conectado => _protocolo?.Conectado == true;

    private List<AntiRecoilPreset> _presets = new();
    private bool _sincronizandoPreset;

    private static readonly JsonSerializerOptions _json = new() { WriteIndented = true };

    private static string PresetPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                     "AttackSharkR6", "antirecoil_presets.json");

    public AntiRecoilViewModel(Protocolo? protocolo)
    {
        _protocolo = protocolo;
        Steps.CollectionChanged += (_, _) => Snapshot = [.. Steps];
    }

    // ── Anti-recoil loop (Win32) ──────────────────────────────────────────────
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
    [DllImport("user32.dll")] private static extern uint SendInput(uint n, INPUT[] p, int cb);

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT { public uint type; public MOUSEINPUT mi; }

    private const uint MOUSEEVENTF_MOVE = 0x0001;

    private static void MoverMouse(int dx, int dy)
    {
        if (dx == 0 && dy == 0) return;
        var inp = new[] { new INPUT { type = 0, mi = new MOUSEINPUT { dx = dx, dy = dy, dwFlags = MOUSEEVENTF_MOVE } } };
        SendInput(1, inp, Marshal.SizeOf<INPUT>());
    }

    public void IniciarLoop()
    {
        _cts = new CancellationTokenSource();
        Task.Run(() => Loop(_cts.Token));
    }

    public void PararLoop() => _cts?.Cancel();

    private void Loop(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            if ((GetAsyncKeyState(VkGatilho) & 0x8000) != 0)
            {
                var steps = Snapshot;
                // Apply each step once per trigger press — no infinite cycling
                for (int i = 0; i < steps.Length; i++)
                {
                    if (token.IsCancellationRequested) break;
                    if ((GetAsyncKeyState(VkGatilho) & 0x8000) == 0) break;
                    var s = steps[i];
                    if (s == null) continue;
#pragma warning disable MVVMTK0034
                    MoverMouse((int)(s.Dx * _multiplicador), (int)(s.Dy * _multiplicador));
#pragma warning restore MVVMTK0034
                    Thread.Sleep(Math.Max(1, s.DelayMs));
                }
                // Wait for trigger release before allowing re-application
                while (!token.IsCancellationRequested && (GetAsyncKeyState(VkGatilho) & 0x8000) != 0)
                    Thread.Sleep(5);
            }
            else
            {
                Thread.Sleep(5);
            }
        }
    }

    public void Toggle()
    {
        Ativo = !Ativo;
        if (Ativo) IniciarLoop();
        else PararLoop();
    }

    // Called on UI thread via Dispatcher from keyboard hook
    public void ToggleViaPreset(AntiRecoilPreset preset)
    {
        Steps.Clear();
        foreach (var s in preset.Steps) Steps.Add(s);
        Snapshot = [.. Steps];
        Toggle();
    }

    public static bool ParseShortcut(string shortcut, out int[] modVKs, out int mainVK)
    {
        modVKs = [];
        mainVK = 0;
        var parts = shortcut.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return false;

        var mods = new List<int>();
        for (int i = 0; i < parts.Length - 1; i++)
        {
            int? vk = parts[i].ToUpper() switch
            {
                "ALT"               => 0x12,
                "CTRL" or "CONTROL" => 0x11,
                "SHIFT"             => 0x10,
                "WIN"               => 0x5B,
                _                   => null,
            };
            if (vk == null) return false;
            mods.Add(vk.Value);
        }

        var keyStr = parts[^1].ToUpper();
        int? keyVk = keyStr.Length == 1 && (char.IsLetter(keyStr[0]) || char.IsDigit(keyStr[0]))
            ? (int)keyStr[0]
            : keyStr switch
            {
                "F1"  => 0x70, "F2"  => 0x71, "F3"  => 0x72, "F4"  => 0x73,
                "F5"  => 0x74, "F6"  => 0x75, "F7"  => 0x76, "F8"  => 0x77,
                "F9"  => 0x78, "F10" => 0x79, "F11" => 0x7A, "F12" => 0x7B,
                _ => null,
            };

        if (keyVk == null) return false;
        modVKs = mods.ToArray();
        mainVK = keyVk.Value;
        return true;
    }

    // ── Presets ───────────────────────────────────────────────────────────────
    public void CarregarPresets()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PresetPath)!);
            if (File.Exists(PresetPath))
            {
                var loaded = JsonSerializer.Deserialize<List<AntiRecoilPreset>>(File.ReadAllText(PresetPath), _json);
                _presets = loaded?.Where(p => p != null).ToList() ?? new();
            }
        }
        catch { }

        AtualizarPresetNames();
        if (_presets.Count > 0)
        {
            _sincronizandoPreset = true;
            PresetIdx = 0;
            _sincronizandoPreset = false;
            CarregarPreset(0);
        }
    }

    public void SalvarPresets()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PresetPath)!);
            File.WriteAllText(PresetPath, JsonSerializer.Serialize(_presets, _json));
        }
        catch { }
    }

    private void AtualizarPresetNames()
    {
        PresetNames.Clear();
        foreach (var p in _presets) PresetNames.Add(p.Name);
    }

    public void CarregarPreset(int idx)
    {
        if (idx < 0 || idx >= _presets.Count) return;
        var preset = _presets[idx];
        if (preset == null) return;
        _sincronizandoPreset = true;
        Steps.Clear();
        foreach (var s in preset.Steps)
            if (s != null) Steps.Add(s);
        MacroId      = preset.MacroID.ToString();
        HwButtonIndex = Math.Clamp(preset.HwButtonIndex, 0, 4);
        Shortcut     = preset.Shortcut;
        _sincronizandoPreset = false;
    }

    public void SelecionarPreset(int idx)
    {
        if (_sincronizandoPreset || idx < 0 || idx >= _presets.Count) return;
        PresetIdx = idx;
        CarregarPreset(idx);
    }

    public AntiRecoilPreset CapturarPreset(string nome)
    {
        ushort.TryParse(MacroId, out ushort macroID);
        return new AntiRecoilPreset
        {
            Name          = nome,
            Steps         = Steps.ToList(),
            MacroID       = macroID == 0 ? (ushort)100 : macroID,
            HwButtonIndex = Math.Max(0, HwButtonIndex),
            Shortcut      = Shortcut,
        };
    }

    public void SalvarPresetAtual()
    {
        if (PresetIdx < 0 || PresetIdx >= _presets.Count) return;
        var nome = _presets[PresetIdx].Name;
        _presets[PresetIdx] = CapturarPreset(nome);
        SalvarPresets();
    }

    public void NovoPreset(string nome)
    {
        _presets.Add(CapturarPreset(nome));
        AtualizarPresetNames();
        _sincronizandoPreset = true;
        PresetIdx = _presets.Count - 1;
        _sincronizandoPreset = false;
        SalvarPresets();
    }

    public void RenomearPreset(int idx, string nome)
    {
        if (idx < 0 || idx >= _presets.Count || string.IsNullOrWhiteSpace(nome)) return;
        _presets[idx].Name = nome.Trim();
        AtualizarPresetNames();
        _sincronizandoPreset = true;
        PresetIdx = idx;
        _sincronizandoPreset = false;
        SalvarPresets();
    }

    public void DeletarPreset(int idx)
    {
        if (idx < 0 || idx >= _presets.Count) return;
        _presets.RemoveAt(idx);
        AtualizarPresetNames();
        var newIdx = _presets.Count > 0 ? 0 : -1;
        _sincronizandoPreset = true;
        PresetIdx = newIdx;
        _sincronizandoPreset = false;
        if (newIdx >= 0) CarregarPreset(newIdx);
        SalvarPresets();
    }

    public void UpdateShortcut(string shortcut)
    {
        Shortcut = shortcut;
        if (!_sincronizandoPreset && PresetIdx >= 0 && PresetIdx < _presets.Count)
        {
            _presets[PresetIdx].Shortcut = shortcut;
            SalvarPresets();
        }
    }

    // ── Hardware upload ───────────────────────────────────────────────────────
    public async Task<bool> GravarNoMouseAsync(ushort macroID, byte hwButtonId)
    {
        if (_protocolo == null || !_protocolo.Conectado) return false;
        var data = StepsToMacroBytes([.. Steps], Multiplicador);
        bool ok = await Task.Run(() => _protocolo.UploadMacro(macroID, data));
        if (!ok) return false;
        byte profileID = await Task.Run(() => _protocolo.GetProfileAtivo());
        await Task.Run(() => _protocolo.BindMacroLoop(profileID, hwButtonId, macroID));
        return true;
    }

    // ── Static helpers ────────────────────────────────────────────────────────
    public static byte[] StepsToMacroBytes(AntiRecoilStep[] steps, double mult)
    {
        var bytes = new List<byte>();
        foreach (var s in steps)
        {
            ushort udx = (ushort)(int)(s.Dx * mult);
            ushort udy = (ushort)(int)(s.Dy * mult);
            bytes.Add(0x08);
            bytes.Add((byte)(udx >> 8));
            bytes.Add((byte)(udx & 0xFF));
            bytes.Add((byte)(udy >> 8));
            bytes.Add((byte)(udy & 0xFF));
            int ms = Math.Max(1, s.DelayMs);
            if (ms <= 255) { bytes.Add(0x20); bytes.Add((byte)ms); }
            else           { bytes.Add(0x21); bytes.Add((byte)(ms >> 8)); bytes.Add((byte)(ms & 0xFF)); }
        }
        return bytes.ToArray();
    }

    public void GerarPassosDeDesenho(List<Point> pontos)
    {
        if (pontos.Count < 2) return;

        double totalLen = 0;
        for (int i = 1; i < pontos.Count; i++)
        {
            double ddx = pontos[i].X - pontos[i - 1].X, ddy = pontos[i].Y - pontos[i - 1].Y;
            totalLen += Math.Sqrt(ddx * ddx + ddy * ddy);
        }
        int nPts = Math.Clamp((int)(totalLen / 8.0) + 2, 4, 51);
        var amostras = ResamplearPath(pontos, nPts);

        var novos = new List<AntiRecoilStep>();
        for (int i = 1; i < amostras.Count; i++)
        {
            // Negate: user draws the recoil path (e.g. upward for upward kick),
            // the system applies the inverse compensation (downward movement).
            int dx = -(int)Math.Round(amostras[i].X - amostras[i - 1].X);
            int dy = -(int)Math.Round(amostras[i].Y - amostras[i - 1].Y);
            if (dx == 0 && dy == 0) continue;
            novos.Add(new AntiRecoilStep { Dx = dx, Dy = dy, DelayMs = 15 });
        }

        if (novos.Count == 0) return;
        Steps.Clear();
        foreach (var s in novos) Steps.Add(s);
    }

    public static List<Point> ResamplearPath(List<Point> pts, int n)
    {
        if (n < 2 || pts.Count < 2)
            return [pts[0], pts[^1]];

        var arc = new double[pts.Count];
        for (int i = 1; i < pts.Count; i++)
        {
            double ddx = pts[i].X - pts[i - 1].X, ddy = pts[i].Y - pts[i - 1].Y;
            arc[i] = arc[i - 1] + Math.Sqrt(ddx * ddx + ddy * ddy);
        }
        double total = arc[^1];
        if (total < 0.5) return [pts[0], pts[^1]];

        var result = new List<Point>(n);
        int seg = 0;
        for (int j = 0; j < n; j++)
        {
            double target = total * j / (n - 1);
            while (seg + 1 < pts.Count - 1 && arc[seg + 1] <= target) seg++;
            double segLen = arc[seg + 1] - arc[seg];
            double t = segLen > 1e-9 ? Math.Clamp((target - arc[seg]) / segLen, 0, 1) : 0;
            result.Add(new Point(
                pts[seg].X + t * (pts[seg + 1].X - pts[seg].X),
                pts[seg].Y + t * (pts[seg + 1].Y - pts[seg].Y)));
        }
        return result;
    }
}
