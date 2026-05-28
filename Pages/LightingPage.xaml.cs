using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AttackSharkR6.Core;
using AttackSharkR6.ViewModels;

namespace AttackSharkR6.Pages;

public partial class LightingPage : Page
{
    private readonly LightingViewModel _vm;
    private bool _sincronizando;

    public LightingPage(Protocolo protocolo)
    {
        // Must be set before InitializeComponent — CmbEfeito fires SelectionChanged during XAML init
        _vm = new LightingViewModel(protocolo);
        InitializeComponent();
        DataContext = _vm;
        Loaded   += async (_, _) => { await _vm.CarregarAsync(); SincronizarUI(); };
        Unloaded += (_, _) => _vm.StopTimer();
    }

    private void SincronizarUI()
    {
        _sincronizando = true;
        foreach (ComboBoxItem item in CmbEfeito.Items)
            if (item.Tag?.ToString() == _vm.Effect.ToString())
            { CmbEfeito.SelectedItem = item; break; }
        SliderVelocidade.Value = _vm.Speed;
        SliderBrilho.Value     = _vm.Brightness;
        TxtCorHex.Text         = _vm.HexColor;
        _sincronizando = false;
        AtualizarVisibilidade();
        AtualizarPreviewCor(_vm.HexColor);
    }

    private void AtualizarVisibilidade()
    {
        if (PainelCor == null || PainelVelocidade == null) return;
        PainelCor.Visibility        = _vm.CorVisivel        ? Visibility.Visible : Visibility.Collapsed;
        PainelVelocidade.Visibility = _vm.VelocidadeVisivel ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AtualizarPreviewCor(string hex)
    {
        if (PreviewCorBrush == null) return;
        var h = hex.TrimStart('#');
        if (h.Length == 6 && TryParseHex(h, out var color))
            PreviewCorBrush.Color = color;
    }

    private void CmbEfeito_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_sincronizando) return;
        if (CmbEfeito.SelectedItem is ComboBoxItem item && byte.TryParse(item.Tag?.ToString(), out byte eff))
        {
            _vm.Effect = eff;
            AtualizarVisibilidade();
        }
    }

    private void TxtCorHex_Changed(object sender, TextChangedEventArgs e)
    {
        if (_sincronizando) return;
        _vm.HexColor = TxtCorHex.Text;
        AtualizarPreviewCor(TxtCorHex.Text);
    }

    private void SliderVelocidade_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TxtVelocidade != null)
            TxtVelocidade.Text = ((int)SliderVelocidade.Value).ToString();
        if (!_sincronizando) _vm.Speed = (int)SliderVelocidade.Value;
    }

    private void SliderBrilho_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TxtBrilho != null)
            TxtBrilho.Text = $"{(int)SliderBrilho.Value}%";
        if (!_sincronizando) _vm.Brightness = (int)SliderBrilho.Value;
    }

    private async void BtnAplicar_Click(object sender, RoutedEventArgs e)
    {
        _vm.StopTimer();
        BtnAplicar.IsEnabled = false;
        await _vm.AplicarAsync();
        BtnAplicar.IsEnabled = true;
    }

    private static bool TryParseHex(string hex, out Color color)
    {
        color = Colors.Black;
        try
        {
            color = Color.FromRgb(
                Convert.ToByte(hex[0..2], 16),
                Convert.ToByte(hex[2..4], 16),
                Convert.ToByte(hex[4..6], 16));
            return true;
        }
        catch { return false; }
    }
}
