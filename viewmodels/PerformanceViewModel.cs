using System.Windows.Media;
using AttackSharkR6.Core;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AttackSharkR6.ViewModels;

public partial class PerformanceViewModel : ObservableObject
{
    private readonly Protocolo _p;

    // Color[] uses value-type Color struct — no DependencyObject thread ownership issues
    public int[]   DpiValues   { get; } = { 1200, 2400, 3200, 5600, 8000, 42000 };
    public Color[] StageColors { get; } = new Color[6];
    public byte    ProfileID   { get; private set; }
    public int     ActiveStage { get; private set; }

    [ObservableProperty] private bool _carregando;

    public PerformanceViewModel(Protocolo p) => _p = p;

    public async Task CarregarAsync()
    {
        Carregando = true;
        try
        {
            if (!_p.Conectado) return;

            var (pid, values, stageAtivo, colorData) = await Task.Run(() =>
            {
                var id = _p.GetProfileAtivo();
                var (v, s) = _p.GetDPIStages(id);
                return (id, v, s, _p.GetDPIStageColors(id));
            });

            ProfileID = pid;
            for (int i = 0; i < values.Length && i < 6; i++) DpiValues[i] = values[i];

            for (int i = 0; i < 6; i++)
            {
                int ci = i * 3;
                if (ci + 2 < colorData.Length && (colorData[ci] | colorData[ci+1] | colorData[ci+2]) != 0)
                    StageColors[i] = Color.FromRgb(colorData[ci], colorData[ci+1], colorData[ci+2]);
            }

            ActiveStage = stageAtivo > 0 ? Math.Clamp(stageAtivo - 1, 0, 5) : 0;
        }
        catch { }
        finally { Carregando = false; }
    }

    public async Task<int> GetStageAtivoAsync()
    {
        if (!_p.Conectado) return -1;
        try
        {
            var s = await Task.Run(() => _p.GetDPIAtivo(ProfileID));
            return s > 0 ? Math.Clamp(s - 1, 0, 5) : 0;
        }
        catch { return -1; }
    }

    public async Task SalvarAsync(int activeStage, int[] dpiCopy, Color[] colorsCopy)
    {
        if (!_p.Conectado) return;
        try
        {
            var colorData = new byte[18];
            for (int i = 0; i < 6; i++)
            {
                colorData[i * 3    ] = colorsCopy[i].R;
                colorData[i * 3 + 1] = colorsCopy[i].G;
                colorData[i * 3 + 2] = colorsCopy[i].B;
            }
            byte stageAtual = (byte)(activeStage + 1);
            await Task.Run(() =>
            {
                var pid = _p.GetProfileAtivo();
                _p.SetDPIStages(pid, dpiCopy);
                _p.SetDPIAtivo(pid, stageAtual);
                _p.SetDPIStageColors(pid, colorData);
            });
        }
        catch { }
    }
}
