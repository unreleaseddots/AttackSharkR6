using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AttackSharkR6.Core;
using AttackSharkR6.Pages;
using AttackSharkR6.ViewModels;

namespace AttackSharkR6.Views;

public partial class MainWindow : Window
{
    private readonly HidLayer _hid = new();
    private readonly Protocolo _protocolo;
    private readonly MouseViewModel _mouseVm;
    private Button? _btnAtivo;
    private bool _sincronizandoPerfil;

    public MainWindow()
    {
        InitializeComponent();
        _protocolo = new Protocolo(_hid);
        _mouseVm = new MouseViewModel(_hid, _protocolo);
        _mouseVm.PropertyChanged += MouseVm_PropertyChanged;
        _mouseVm.NotificacaoRequested += (t, m) => (Application.Current as App)?.MostrarNotificacao(t, m);
        _mouseVm.Reconectado += RecarregarPaginaAtual;
        _mouseVm.PerfilAlterado += pid =>
        {
            _sincronizandoPerfil = true;
            CmbProfile.SelectedIndex = Math.Clamp(pid - 1, 0, 3);
            _sincronizandoPerfil = false;
            RecarregarPaginaAtual();
        };

        _btnAtivo = BtnDetails;
        for (int i = 1; i <= 4; i++) CmbProfile.Items.Add($"Perfil {i}");
        CmbProfile.SelectedIndex = 0;
        Loaded += async (_, _) => await InicializarAsync();
    }

    private void MouseVm_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MouseViewModel.StatusTexto):
                StatusTexto.Text = _mouseVm.StatusTexto;
                StatusTexto.ToolTip = _hid.UltimoErro;
                break;
            case nameof(MouseViewModel.StatusOk):
                var cor = _mouseVm.StatusOk
                    ? Color.FromRgb(0xA7, 0x8B, 0xFA)
                    : Color.FromRgb(0x3A, 0x3A, 0x5C);
                StatusLedColor.Color = cor;
                StatusTexto.Foreground = new SolidColorBrush(cor);
                break;
            case nameof(MouseViewModel.BateriaTexto):
                TxtBateria.Text = _mouseVm.BateriaTexto;
                break;
            case nameof(MouseViewModel.BateriaBaixa):
                TxtBateria.Foreground = _mouseVm.BateriaBaixa
                    ? new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44))
                    : new SolidColorBrush(Color.FromRgb(0x3A, 0x3A, 0x5C));
                break;
            case nameof(MouseViewModel.Perfil):
                _sincronizandoPerfil = true;
                CmbProfile.SelectedIndex = Math.Clamp(_mouseVm.Perfil - 1, 0, 3);
                _sincronizandoPerfil = false;
                break;
        }
    }

    private async Task InicializarAsync()
    {
        await _mouseVm.InicializarAsync();
        ConteudoFrame.Navigate(new DetailsPage(_protocolo));
    }

    private async void CmbProfile_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_sincronizandoPerfil) return;
        int idx = CmbProfile.SelectedIndex;
        if (idx < 0) return;
        await _mouseVm.SetPerfilAsync((byte)(idx + 1));
    }

    private void RecarregarPaginaAtual()
    {
        Page pagina = _btnAtivo?.Tag?.ToString() switch
        {
            "Details"     => new DetailsPage(_protocolo),
            "KeyBinding"  => new KeyBindingPage(_protocolo),
            "Macro"       => new MacroPage(_protocolo),
            "Performance" => new PerformancePage(_protocolo),
            "Lighting"    => new LightingPage(_protocolo),
            "AntiRecoil"  => new AntiRecoilPage(_protocolo),
            _             => new DetailsPage(_protocolo),
        };
        ConteudoFrame.Navigate(pagina);
    }

    private void NavBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        if (_btnAtivo != null)
            _btnAtivo.Style = (Style)FindResource("NavButton");
        btn.Style = (Style)FindResource("NavButtonAtivo");
        _btnAtivo = btn;
        RecarregarPaginaAtual();
    }

    private void TituloBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left) DragMove();
    }

    private void BtnFechar_Click(object sender, RoutedEventArgs e) => Hide();
    private void BtnMinimizar_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState.Minimized;
}
