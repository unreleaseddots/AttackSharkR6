using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using AttackSharkR6.Core;
using AttackSharkR6.ViewModels;

namespace AttackSharkR6.Pages;

public partial class PerformancePage : Page
{
    private readonly PerformanceViewModel _vm;
    private int _stageAtivo = 0;
    private DropShadowEffect[] _glows = null!;
    private System.Windows.Shapes.Ellipse[] _setas = null!;
    private System.Windows.Controls.TextBlock[] _txts = null!;
    private SolidColorBrush[] _stageBrushes = null!;
    private DispatcherTimer? _timerDpi;
    private bool _editandoDpi;

    private readonly Protocolo _protocolo;

    public PerformancePage(Protocolo protocolo)
    {
        _vm = new PerformanceViewModel(protocolo);
        _protocolo = protocolo;
        InitializeComponent();
        DataContext = _vm;
        Loaded   += async (_, _) => await InicializarRefs();
        Unloaded += (_, _) => _timerDpi?.Stop();
    }

    private async Task InicializarRefs()
    {
        _glows        = new[] { Stage1Glow, Stage2Glow, Stage3Glow, Stage4Glow, Stage5Glow, Stage6Glow };
        _setas        = new[] { Stage1Seta, Stage2Seta, Stage3Seta, Stage4Seta, Stage5Seta, Stage6Seta };
        _txts         = new[] { Stage1Txt,  Stage2Txt,  Stage3Txt,  Stage4Txt,  Stage5Txt,  Stage6Txt  };
        _stageBrushes = new[] { Stage1Cor,  Stage2Cor,  Stage3Cor,  Stage4Cor,  Stage5Cor,  Stage6Cor  };

        for (int i = 0; i < 6; i++)
        {
            if (_protocolo.Conectado) { await _vm.CarregarAsync(); break; }
            await Task.Delay(500);
        }

        for (int i = 0; i < 6; i++)
        {
            _txts[i].Text = _vm.DpiValues[i].ToString();
            var cor = _vm.StageColors[i];
            if (cor != default)
            {
                _stageBrushes[i].Color = cor;
                _glows[i].Color        = cor;
            }
            else
            {
                _glows[i].Color = _stageBrushes[i].Color;
            }
        }

        AtualizarStage(_vm.ActiveStage);
        IniciarTimerDpi();
    }

    private void IniciarTimerDpi()
    {
        _timerDpi = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _timerDpi.Tick += async (_, _) => await PollDpiAtivo();
        _timerDpi.Start();
    }

    private async Task PollDpiAtivo()
    {
        var idx = await _vm.GetStageAtivoAsync();
        if (idx >= 0 && idx != _stageAtivo)
            AtualizarStage(idx);
    }

    private void AtualizarStage(int idx)
    {
        if (_setas == null) return;

        for (int i = 0; i < 6; i++)
        {
            _setas[i].Fill   = i == idx
                ? new SolidColorBrush(Color.FromRgb(0xA8, 0x55, 0xF7))
                : new SolidColorBrush(Colors.Transparent);
            _glows[i].BlurRadius = i == idx ? 18 : 0;
            _glows[i].Opacity    = i == idx ? 0.9 : 0;
        }

        _stageAtivo      = idx;
        SliderDpi.Value  = _vm.DpiValues[idx];
        TxtDpiAtual.Text = _vm.DpiValues[idx].ToString();
        TxtDpiCor.Color  = _stageBrushes[idx].Color;
        DpiGlow.Color    = _stageBrushes[idx].Color;
        if (SwatchCorBrush != null)
        {
            SwatchCorBrush.Color = _stageBrushes[idx].Color;
            SwatchGlow.Color     = _stageBrushes[idx].Color;
        }
    }

    private void Stage_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is System.Windows.Controls.Border b && b.Tag is string tag)
            AtualizarStage(int.Parse(tag));
    }

    private void SliderDpi_Changed(object sender, System.Windows.RoutedPropertyChangedEventArgs<double> e)
    {
        if (_editandoDpi || TxtDpiAtual == null || _txts == null) return;
        _editandoDpi = true;
        var val = (int)SliderDpi.Value;
        _vm.DpiValues[_stageAtivo] = val;
        TxtDpiAtual.Text           = val.ToString();
        _txts[_stageAtivo].Text    = val.ToString();
        _editandoDpi = false;
    }

    private void CmbGrade_Changed(object sender, SelectionChangedEventArgs e) { }

    private void SwatchCor_Click(object sender, MouseButtonEventArgs e)
    {
        var result = WpfColorDialog.Show(_stageBrushes[_stageAtivo].Color, Window.GetWindow(this));
        if (result == null) return;
        var c = result.Value;
        _stageBrushes[_stageAtivo].Color = c;
        _glows[_stageAtivo].Color        = c;
        SwatchCorBrush.Color             = c;
        SwatchGlow.Color                 = c;
        TxtDpiCor.Color                  = c;
        DpiGlow.Color                    = c;
    }

    private void TxtDpiAtual_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(char.IsDigit);
    }

    private void TxtDpiAtual_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_editandoDpi || _txts == null) return;
        if (!int.TryParse(TxtDpiAtual.Text, out int val) || val < 50) return;
        val = Math.Min(val, 42000);
        _editandoDpi = true;
        _vm.DpiValues[_stageAtivo] = val;
        SliderDpi.Value            = val;
        _txts[_stageAtivo].Text    = val.ToString();
        TxtDpiCor.Color            = _stageBrushes[_stageAtivo].Color;
        DpiGlow.Color              = _stageBrushes[_stageAtivo].Color;
        _editandoDpi = false;
    }

    private async void BtnSalvar_Click(object sender, RoutedEventArgs e)
    {
        BtnSalvar.IsEnabled = false;
        await SalvarDPINoDispositivo();
        BtnSalvar.IsEnabled = true;
    }

    public async Task SalvarDPINoDispositivo()
    {
        var colorsCopy = _stageBrushes.Select(b => b.Color).ToArray();
        await _vm.SalvarAsync(_stageAtivo, _vm.DpiValues.ToArray(), colorsCopy);
    }
}
