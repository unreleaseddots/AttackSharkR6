using System.Windows.Threading;
using AttackSharkR6.Core;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AttackSharkR6.ViewModels;

public partial class MouseViewModel : ObservableObject
{
    private readonly HidLayer _hid;
    private readonly Protocolo _protocolo;
    private DispatcherTimer? _timerBateria;
    private DispatcherTimer? _timerReconectar;
    private byte _ultimaBateria = 0xFF;
    private bool _ajustandoPerfil;

    [ObservableProperty] private bool _conectado;
    [ObservableProperty] private byte _perfil = 1;
    [ObservableProperty] private string _statusTexto = "Desconectado";
    [ObservableProperty] private bool _statusOk;
    [ObservableProperty] private string _bateriaTexto = "";
    [ObservableProperty] private bool _bateriaBaixa;

    public event Action<string, string>? NotificacaoRequested;
    public event Action? Reconectado;
    public event Action<byte>? PerfilAlterado;

    public MouseViewModel(HidLayer hid, Protocolo protocolo)
    {
        _hid = hid;
        _protocolo = protocolo;
    }

    public async Task InicializarAsync()
    {
        await ConectarAsync();
        IniciarTimerReconectar();
    }

    public async Task ConectarAsync()
    {
        StatusTexto = "Conectando...";
        StatusOk = false;
        await Task.Run(() => _hid.Conectar());
        if (_hid.Conectado)
        {
            StatusTexto = string.IsNullOrEmpty(_hid.UltimoErro) ? "R6 Conectado" : "R6 (sem ACK)";
            StatusOk = true;
            Conectado = true;
            await SincronizarPerfilAsync();
            IniciarTimerBateria();
        }
        else
        {
            StatusTexto = "Não encontrado";
            Conectado = false;
        }
    }

    private void IniciarTimerReconectar()
    {
        _timerReconectar = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _timerReconectar.Tick += async (_, _) => await TentarReconectarAsync();
        _timerReconectar.Start();
    }

    private async Task TentarReconectarAsync()
    {
        if (_hid.Conectado) return;
        bool ok = await Task.Run(() => _hid.Conectar());
        if (!ok)
        {
            StatusTexto = "Não encontrado";
            StatusOk = false;
            Conectado = false;
            return;
        }
        StatusTexto = string.IsNullOrEmpty(_hid.UltimoErro) ? "R6 Conectado" : "R6 (sem ACK)";
        StatusOk = true;
        Conectado = true;
        await SincronizarPerfilAsync();
        IniciarTimerBateria();
        Reconectado?.Invoke();
    }

    public async Task SincronizarPerfilAsync()
    {
        try
        {
            var pid = await Task.Run(() => _protocolo.GetProfileAtivo());
            _ajustandoPerfil = true;
            Perfil = pid;
            _ajustandoPerfil = false;
        }
        catch { }
    }

    public async Task SetPerfilAsync(byte pid)
    {
        if (_ajustandoPerfil || !_protocolo.Conectado) return;
        await Task.Run(() => _protocolo.SetProfileAtivo(pid));
        PerfilAlterado?.Invoke(pid);
    }

    private void IniciarTimerBateria()
    {
        if (_timerBateria != null) return;
        _ = AtualizarBateriaAsync();
        _timerBateria = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _timerBateria.Tick += async (_, _) => await AtualizarBateriaAsync();
        _timerBateria.Start();
    }

    public async Task AtualizarBateriaAsync()
    {
        if (!_protocolo.Conectado) return;
        try
        {
            var (chargeStatus, percent) = await Task.Run(() => _protocolo.GetBateria());
            if (percent == 0) return;
            BateriaTexto = chargeStatus == 1 ? $"{percent}% chr" : $"{percent}%";
            BateriaBaixa = percent <= 20;
            if (chargeStatus != 1)
            {
                if (percent <= 10 && _ultimaBateria > 10)
                    NotificacaoRequested?.Invoke("Bateria Crítica", $"R6: {percent}% — conecte o cabo USB!");
                else if (percent <= 20 && _ultimaBateria > 20)
                    NotificacaoRequested?.Invoke("Bateria Fraca", $"R6: {percent}% restantes.");
            }
            _ultimaBateria = percent;
        }
        catch { }
    }
}
