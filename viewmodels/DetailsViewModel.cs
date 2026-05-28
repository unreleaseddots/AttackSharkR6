using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AttackSharkR6.Core;

namespace AttackSharkR6.ViewModels;

public partial class DetailsViewModel : ObservableObject
{
    private readonly Protocolo _p;
    private byte _profileID;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RecarregarCommand))]
    private bool _carregando = true;

    [ObservableProperty] private string _firmware    = "--";
    [ObservableProperty] private byte   _pollingRate  = 1;
    [ObservableProperty] private int    _liftOff      = 1;
    [ObservableProperty] private bool   _angleSnap;
    [ObservableProperty] private bool   _motionSync;
    [ObservableProperty] private bool   _ripple;
    [ObservableProperty] private bool   _autoStart;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SleepText), nameof(SliderSleepEnabled))]
    private bool _sleepNunca;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SleepText))]
    private int _sleepTime = 60;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DebounceText))]
    private int _debounce;

    public string SleepText        => SleepNunca ? "Nunca" : FormatSleep(SleepTime);
    public string DebounceText     => $"{Debounce}ms";
    public bool   SliderSleepEnabled => !SleepNunca;

    public DetailsViewModel(Protocolo protocolo) => _p = protocolo;

    public async Task CarregarAsync()
    {
        Carregando = true;
        CarregarAutoStart();
        try
        {
            if (!_p.Conectado) return;

            var (fw, polling, sleep, pid, deb, lod, snap, sync, ripple) = await Task.Run(() =>
            {
                var id = _p.GetProfileAtivo();
                return (_p.GetVersaoFirmware(), _p.GetPollingRate(), _p.GetSleepTime(), id,
                        _p.GetDebounce(id), _p.GetLiftOff(), _p.GetAngleSnap(),
                        _p.GetMotionSync(), _p.GetRippleControl());
            });

            _profileID  = pid;
            Firmware    = fw;

            // Access backing fields directly to bypass OnXxxChanged hardware callbacks during load
#pragma warning disable MVVMTK0034
            _pollingRate = polling; OnPropertyChanged(nameof(PollingRate));

            bool nunca = sleep == 0xFFFF;
            _sleepNunca = nunca;
            _sleepTime  = nunca ? 60 : Math.Clamp((int)sleep, 15, 1800);
            OnPropertyChanged(nameof(SleepNunca)); OnPropertyChanged(nameof(SleepTime));
            OnPropertyChanged(nameof(SleepText));  OnPropertyChanged(nameof(SliderSleepEnabled));

            _debounce = Math.Clamp((int)deb, 0, 15);
            OnPropertyChanged(nameof(Debounce)); OnPropertyChanged(nameof(DebounceText));

            _liftOff    = lod > 0 ? lod : 1; OnPropertyChanged(nameof(LiftOff));
            _angleSnap  = snap == 1;          OnPropertyChanged(nameof(AngleSnap));
            _motionSync = sync == 1;          OnPropertyChanged(nameof(MotionSync));
            _ripple     = ripple == 1;        OnPropertyChanged(nameof(Ripple));
#pragma warning restore MVVMTK0034
        }
        catch { }
        finally { Carregando = false; }
    }

    partial void OnSleepTimeChanged(int value)
    {
        if (!Carregando && !SleepNunca) Task.Run(() => _p.SetSleepTime((ushort)value));
    }

    partial void OnSleepNuncaChanged(bool value)
    {
        if (!Carregando) Task.Run(() => _p.SetSleepTime(value ? (ushort)0xFFFF : (ushort)SleepTime));
    }

    partial void OnDebounceChanged(int value)
    {
        if (!Carregando) Task.Run(() => { var pid = _p.GetProfileAtivo(); _p.SetDebounce(pid, (byte)value); });
    }

    partial void OnAngleSnapChanged(bool value)
    {
        if (!Carregando) Task.Run(() => _p.AngleSnapOnOff((byte)(value ? 1 : 0)));
    }

    partial void OnMotionSyncChanged(bool value)
    {
        if (!Carregando) Task.Run(() => _p.MotionSyncOnOff((byte)(value ? 1 : 0)));
    }

    partial void OnRippleChanged(bool value)
    {
        if (!Carregando) Task.Run(() => _p.RippleControlOnOff((byte)(value ? 1 : 0)));
    }

    partial void OnAutoStartChanged(bool value)
    {
        if (Carregando) return;
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
        if (key == null) return;
        if (value) key.SetValue("AttackSharkR6", Environment.ProcessPath ?? "");
        else key.DeleteValue("AttackSharkR6", throwOnMissingValue: false);
    }

    [RelayCommand(CanExecute = nameof(PodeRecarregar))]
    private async Task Recarregar() => await CarregarAsync();
    private bool PodeRecarregar() => !Carregando;

    [RelayCommand]
    private void Default() => Task.Run(() => _p.Default());

    public void SetPollingRate(byte rate) { if (!Carregando) Task.Run(() => _p.SetPollingRate(rate)); }
    public void SetLiftOff(byte lod)     { if (!Carregando) Task.Run(() => _p.SetLiftOff(lod)); }

    private void CarregarAutoStart()
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Run");
        AutoStart = key?.GetValue("AttackSharkR6") != null;
    }

    private static string FormatSleep(int v) => v < 60 ? $"{v}s" : $"{v / 60}min";
}
