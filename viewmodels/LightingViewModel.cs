using System.Windows.Threading;
using AttackSharkR6.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AttackSharkR6.ViewModels;

public partial class LightingViewModel : ObservableObject
{
    private readonly Protocolo _p;
    private byte _profileID;
    private readonly DispatcherTimer _debounce;

    [ObservableProperty] private bool _carregando = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CorVisivel), nameof(VelocidadeVisivel))]
    private byte _effect;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpeedText))]
    private int _speed = 128;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BrightnessText))]
    private int _brightness = 100;

    [ObservableProperty] private string _hexColor = "#FF0000";

    public string SpeedText         => Speed.ToString();
    public string BrightnessText    => $"{Brightness}%";
    public bool   CorVisivel        => Effect == 4 || Effect == 5;
    public bool   VelocidadeVisivel => Effect >= 1 && Effect != 4;

    public LightingViewModel(Protocolo p)
    {
        _p = p;
        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _debounce.Tick += async (_, _) => { _debounce.Stop(); await AplicarAsync(); };
    }

    public async Task CarregarAsync()
    {
        Carregando = true;
        try
        {
            if (!_p.Conectado) return;

            var (pid, effect, speed, colorData, brightness) = await Task.Run(() =>
            {
                var id = _p.GetProfileAtivo();
                var (_, eff, _, spd, cd) = _p.GetLightingEffect(id, 3);
                return (id, eff, spd, cd, _p.GetLightingBrightness(id));
            });

            _profileID  = pid;
            // Access backing fields directly to bypass OnXxxChanged preview callbacks during load
#pragma warning disable MVVMTK0034
            _effect     = effect; OnPropertyChanged(nameof(Effect));
                                  OnPropertyChanged(nameof(CorVisivel));
                                  OnPropertyChanged(nameof(VelocidadeVisivel));
            _speed      = speed;  OnPropertyChanged(nameof(Speed)); OnPropertyChanged(nameof(SpeedText));
            _brightness = Math.Clamp((int)brightness, 0, 100);
            OnPropertyChanged(nameof(Brightness)); OnPropertyChanged(nameof(BrightnessText));

            if (colorData.Length >= 3 && (colorData[0] | colorData[1] | colorData[2]) != 0)
                _hexColor = $"#{colorData[0]:X2}{colorData[1]:X2}{colorData[2]:X2}";
            OnPropertyChanged(nameof(HexColor));
#pragma warning restore MVVMTK0034
        }
        catch { }
        finally { Carregando = false; }
    }

    public void TriggerPreview()
    {
        if (Carregando) return;
        _debounce.Stop();
        _debounce.Start();
    }

    public void StopTimer() => _debounce.Stop();

    [RelayCommand]
    public async Task AplicarAsync()
    {
        if (!_p.Conectado) return;
        try
        {
            byte effect = Effect, speed = (byte)Speed, brightness = (byte)Brightness;
            var hex = HexColor.TrimStart('#');
            byte r = 0xFF, g = 0, b = 0;
            if (hex.Length == 6)
            {
                r = Convert.ToByte(hex[0..2], 16);
                g = Convert.ToByte(hex[2..4], 16);
                b = Convert.ToByte(hex[4..6], 16);
            }
            await Task.Run(() =>
            {
                _p.SetLightingEffect(_profileID, 1, effect, 0, speed, new[] { r, g, b });
                _p.SetLightingBrightness(_profileID, brightness);
            });
        }
        catch { }
    }

    partial void OnSpeedChanged(int value)     { TriggerPreview(); }
    partial void OnBrightnessChanged(int value) { TriggerPreview(); }
    partial void OnHexColorChanged(string value){ TriggerPreview(); }
    partial void OnEffectChanged(byte value)    { TriggerPreview(); }
}
