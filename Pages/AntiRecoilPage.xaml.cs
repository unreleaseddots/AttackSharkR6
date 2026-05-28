using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using AttackSharkR6.Core;
using AttackSharkR6.Models;
using AttackSharkR6.ViewModels;
using Microsoft.Win32;

namespace AttackSharkR6.Pages;

public partial class AntiRecoilPage : Page
{
    private readonly AntiRecoilViewModel _vm;

    private static readonly (string label, byte hwId)[] BotoesHw =
    {
        ("X1 (Forward)", 5), ("X2 (Backward)", 4),
        ("LMB", 1), ("RMB", 2), ("MMB", 3),
    };

    // ── RegisterHotKey ────────────────────────────────────────────────────────
    private const int  WM_HOTKEY    = 0x0312;
    private const int  HotKeyId     = 0x4001;
    private const uint MOD_NOREPEAT = 0x4000;

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private IntPtr _hwnd;
    private bool   _hookAdded;
    private bool   _capturandoAtalho;

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == HotKeyId)
        {
            Dispatcher.InvokeAsync(() => _vm.Toggle());
            handled = true;
        }
        return IntPtr.Zero;
    }

    // ── Construtor ────────────────────────────────────────────────────────────
    public AntiRecoilPage(Protocolo? protocolo = null)
    {
        // Must be before InitializeComponent — CmbGatilho and SliderMult fire events during XAML init
        _vm = new AntiRecoilViewModel(protocolo);
        InitializeComponent();
        _vm.PropertyChanged += Vm_PropertyChanged;

        GridSteps.ItemsSource = _vm.Steps;
        _vm.Steps.CollectionChanged += (_, _) => AtualizarPreview();

        CmbPresets.ItemsSource = _vm.PresetNames;

        foreach (var (label, _) in BotoesHw)
            CmbBotaoHw.Items.Add(label);

        BtnGravar.IsEnabled = _vm.Conectado;
        BtnGravar.ToolTip   = _vm.Conectado ? null : "Mouse nao conectado";

        Loaded   += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        BtnGravar.IsEnabled = _vm.Conectado;

        if (!_hookAdded)
        {
            var source = (HwndSource)PresentationSource.FromVisual(Window.GetWindow(this));
            _hwnd = source.Handle;
            source.AddHook(WndProc);
            _hookAdded = true;
        }

        _vm.CarregarPresets();
        SincronizarUI();
        RegistrarAtalho();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_capturandoAtalho) CancelarCaptura();
        _vm.PararLoop();
        if (_hwnd != IntPtr.Zero) UnregisterHotKey(_hwnd, HotKeyId);
    }

    private void Vm_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AntiRecoilViewModel.Ativo):
                if (!IsLoaded) break;
                BtnAtivar.Content = _vm.Ativo ? "ATIVO" : "INATIVO";
                BtnAtivar.Style   = (Style)FindResource(_vm.Ativo ? "BtnPrimario" : "BtnSecundario");
                break;
            case nameof(AntiRecoilViewModel.PresetIdx):
                _sincronizandoCmb = true;
                CmbPresets.SelectedIndex = _vm.PresetIdx;
                _sincronizandoCmb = false;
                break;
        }
    }

    private void SincronizarUI()
    {
        TxtMacroID.Text          = _vm.MacroId;
        CmbBotaoHw.SelectedIndex = _vm.HwButtonIndex;
        AtualizarBotaoAtalho(_vm.Shortcut);
    }

    private void AtualizarBotaoAtalho(string shortcut)
        => BtnAtalho.Content = string.IsNullOrWhiteSpace(shortcut) ? "Clique para definir" : shortcut;

    // ── Toggle ────────────────────────────────────────────────────────────────
    private void BtnAtivar_Click(object sender, RoutedEventArgs e) => _vm.Toggle();

    // ── Controles ─────────────────────────────────────────────────────────────
    private void CmbGatilho_Changed(object sender, SelectionChangedEventArgs e)
    {
        _vm.VkGatilho = CmbGatilho.SelectedIndex switch
        {
            0 => 0x01, 1 => 0x02, 2 => 0x04, 3 => 0x05, 4 => 0x06, _ => 0x01,
        };
    }

    private void SliderMult_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        _vm.Multiplicador = Math.Round(SliderMult.Value, 1);
        if (TxtMult != null) TxtMult.Text = $"{_vm.Multiplicador:F1}x";
    }

    // ── Preset combo ──────────────────────────────────────────────────────────
    private bool _sincronizandoCmb;

    private void CmbPresets_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_sincronizandoCmb) return;
        _vm.SelecionarPreset(CmbPresets.SelectedIndex);
        SincronizarUI();
        RegistrarAtalho();
    }

    private void BtnSalvarPreset_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.PresetIdx < 0) { BtnNovoPreset_Click(sender, e); return; }
        _vm.SalvarPresetAtual();
    }

    private void BtnNovoPreset_Click(object sender, RoutedEventArgs e)
    {
        var nome = InputDialog("Novo Preset", "Nome do preset:", $"Preset {_vm.PresetNames.Count + 1}");
        if (nome == null) return;
        _vm.NovoPreset(nome);
        _sincronizandoCmb = true;
        CmbPresets.SelectedIndex = _vm.PresetIdx;
        _sincronizandoCmb = false;
    }

    private void BtnRenomearPreset_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.PresetIdx < 0) return;
        var nome = InputDialog("Renomear", "Novo nome:", CmbPresets.SelectedItem?.ToString() ?? "");
        if (nome == null) return;
        _vm.RenomearPreset(_vm.PresetIdx, nome);
        _sincronizandoCmb = true;
        CmbPresets.SelectedIndex = _vm.PresetIdx;
        _sincronizandoCmb = false;
    }

    private void BtnDeletarPreset_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.PresetIdx < 0) return;
        var nome = CmbPresets.SelectedItem?.ToString() ?? "";
        if (MessageBox.Show($"Deletar preset \"{nome}\"?", "Confirmar",
                MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        _vm.DeletarPreset(_vm.PresetIdx);
        _sincronizandoCmb = true;
        CmbPresets.SelectedIndex = _vm.PresetIdx;
        _sincronizandoCmb = false;
        SincronizarUI();
        RegistrarAtalho();
    }

    // ── Shortcut capture ──────────────────────────────────────────────────────
    private void BtnAtalho_Click(object sender, RoutedEventArgs e)
    {
        if (_capturandoAtalho) { CancelarCaptura(); return; }
        _capturandoAtalho = true;
        BtnAtalho.Content = "Aguardando tecla... (Esc cancela)";
        Window.GetWindow(this).PreviewKeyDown += OnCapturarKeyDown;
    }

    private void BtnLimparAtalho_Click(object sender, RoutedEventArgs e)
    {
        if (_capturandoAtalho) CancelarCaptura();
        if (_hwnd != IntPtr.Zero) UnregisterHotKey(_hwnd, HotKeyId);
        _vm.UpdateShortcut("");
        AtualizarBotaoAtalho("");
    }

    private void CancelarCaptura()
    {
        _capturandoAtalho = false;
        Window.GetWindow(this).PreviewKeyDown -= OnCapturarKeyDown;
        AtualizarBotaoAtalho(_vm.Shortcut);
    }

    private void OnCapturarKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        // Let modifier-only presses through so Keyboard.Modifiers stays accurate
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
                 or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            return;

        e.Handled = true;

        if (key == Key.Escape) { CancelarCaptura(); return; }

        uint mods = 0;
        var parts = new List<string>();
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) { mods |= 0x0002; parts.Add("Ctrl"); }
        if ((Keyboard.Modifiers & ModifierKeys.Alt)     != 0) { mods |= 0x0001; parts.Add("Alt"); }
        if ((Keyboard.Modifiers & ModifierKeys.Shift)   != 0) { mods |= 0x0004; parts.Add("Shift"); }
        parts.Add(key.ToString());
        var shortcut = string.Join("+", parts);
        uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);

        _capturandoAtalho = false;
        Window.GetWindow(this).PreviewKeyDown -= OnCapturarKeyDown;

        UnregisterHotKey(_hwnd, HotKeyId);
        if (RegisterHotKey(_hwnd, HotKeyId, mods | MOD_NOREPEAT, vk))
        {
            _vm.UpdateShortcut(shortcut);
            AtualizarBotaoAtalho(shortcut);
        }
        else
        {
            BtnAtalho.Content = "Tecla ocupada — tente outra";
        }
    }

    private void RegistrarAtalho()
    {
        if (_hwnd == IntPtr.Zero) return;
        UnregisterHotKey(_hwnd, HotKeyId);
        if (string.IsNullOrWhiteSpace(_vm.Shortcut)) return;
        if (ParseHotKey(_vm.Shortcut, out uint mods, out uint vk))
            RegisterHotKey(_hwnd, HotKeyId, mods | MOD_NOREPEAT, vk);
    }

    private static bool ParseHotKey(string shortcut, out uint mods, out uint vk)
    {
        mods = 0; vk = 0;
        if (!AntiRecoilViewModel.ParseShortcut(shortcut, out var modVKs, out int mainVK)) return false;
        vk = (uint)mainVK;
        foreach (var m in modVKs)
            mods |= m switch { 0x12 => 0x0001u, 0x11 => 0x0002u, 0x10 => 0x0004u, 0x5B => 0x0008u, _ => 0u };
        return vk != 0;
    }

    // ── Edição de passos ──────────────────────────────────────────────────────
    private void BtnAddStep_Click(object sender, RoutedEventArgs e)
        => _vm.Steps.Add(new AntiRecoilStep { Dx = 0, Dy = 5, DelayMs = 15 });

    private void BtnRemStep_Click(object sender, RoutedEventArgs e)
    {
        if (GridSteps.SelectedItem is AntiRecoilStep s)
            _vm.Steps.Remove(s);
        else if (_vm.Steps.Count > 0)
            _vm.Steps.RemoveAt(_vm.Steps.Count - 1);
    }

    private void GridSteps_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        => Dispatcher.InvokeAsync(() => { _vm.Snapshot = [.. _vm.Steps]; AtualizarPreview(); });

    // ── Import / Export ───────────────────────────────────────────────────────
    private static readonly JsonSerializerOptions _json = new() { WriteIndented = true };

    private void BtnImportar_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "JSON (*.json)|*.json", Title = "Importar Padrao" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var list = JsonSerializer.Deserialize<List<AntiRecoilStep>>(File.ReadAllText(dlg.FileName), _json);
            list = list?.Where(s => s != null).ToList();
            if (list == null || list.Count == 0) { MessageBox.Show("Arquivo vazio ou invalido."); return; }
            _vm.Steps.Clear();
            foreach (var s in list) _vm.Steps.Add(s);
        }
        catch (Exception ex) { MessageBox.Show($"Erro: {ex.Message}"); }
    }

    private void BtnExportar_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Steps.Count == 0) { MessageBox.Show("Padrao vazio."); return; }
        var dlg = new SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = "antirecoil.json" };
        if (dlg.ShowDialog() != true) return;
        try { File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(_vm.Steps.ToList(), _json)); }
        catch (Exception ex) { MessageBox.Show($"Erro: {ex.Message}"); }
    }

    // ── Hardware upload ───────────────────────────────────────────────────────
    private async void BtnGravar_Click(object sender, RoutedEventArgs e)
    {
        if (!_vm.Conectado) return;
        if (_vm.Steps.Count == 0) { MessageBox.Show("Padrao vazio."); return; }
        if (!ushort.TryParse(TxtMacroID.Text, out ushort macroID) || macroID == 0)
        {
            MessageBox.Show("ID de macro invalido (1-65535)."); return;
        }

        int btnIdx = CmbBotaoHw.SelectedIndex;
        if (btnIdx < 0) return;
        byte hwButtonId = BotoesHw[btnIdx].hwId;

        _vm.MacroId       = macroID.ToString();
        _vm.HwButtonIndex = btnIdx;

        BtnGravar.IsEnabled = false;
        BtnGravar.Content   = "Gravando...";
        try
        {
            bool ok = await _vm.GravarNoMouseAsync(macroID, hwButtonId);
            if (!ok) { MessageBox.Show("Falha ao enviar macro."); return; }
            MessageBox.Show($"Gravado! Macro {macroID} → {BotoesHw[btnIdx].label} (loop enquanto pressionado).");
            _vm.SalvarPresetAtual();
        }
        catch (Exception ex) { MessageBox.Show($"Erro: {ex.Message}"); }
        finally { BtnGravar.IsEnabled = true; BtnGravar.Content = "Gravar no Mouse"; }
    }

    // ── Draw mode ─────────────────────────────────────────────────────────────
    private bool _modoDesenho;
    private bool _desenhando;
    private readonly List<Point> _pontosDesenho = new();

    private void BtnDesenhar_Click(object sender, RoutedEventArgs e)
    {
        _modoDesenho = !_modoDesenho;
        if (_modoDesenho)
        {
            BtnDesenhar.Content  = "Cancelar";
            PreviewCanvas.Cursor = Cursors.Cross;
        }
        else
        {
            _desenhando = false;
            PreviewCanvas.ReleaseMouseCapture();
            BtnDesenhar.Content  = "Desenhar";
            PreviewCanvas.Cursor = Cursors.Arrow;
            AtualizarPreview();
        }
    }

    private void PreviewCanvas_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_modoDesenho) return;
        _desenhando = true;
        _pontosDesenho.Clear();
        _pontosDesenho.Add(e.GetPosition(PreviewCanvas));
        PreviewCanvas.CaptureMouse();
        PreviewCanvas.Children.Clear();
        var dot = new Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(Colors.White), Opacity = 0.8 };
        Canvas.SetLeft(dot, _pontosDesenho[0].X - 3.5);
        Canvas.SetTop(dot,  _pontosDesenho[0].Y - 3.5);
        PreviewCanvas.Children.Add(dot);
        e.Handled = true;
    }

    private void PreviewCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_modoDesenho || !_desenhando) return;
        var pt = e.GetPosition(PreviewCanvas);
        _pontosDesenho.Add(pt);
        if (_pontosDesenho.Count >= 2)
        {
            var prev = _pontosDesenho[^2];
            PreviewCanvas.Children.Add(new Line
            {
                X1 = prev.X, Y1 = prev.Y, X2 = pt.X, Y2 = pt.Y,
                Stroke = new SolidColorBrush(Color.FromArgb(0xCC, 0xA8, 0x55, 0xF7)),
                StrokeThickness = 2,
            });
        }
    }

    private void PreviewCanvas_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_modoDesenho || !_desenhando) return;
        _desenhando = false;
        PreviewCanvas.ReleaseMouseCapture();
        _vm.GerarPassosDeDesenho(_pontosDesenho);
        _modoDesenho = false;
        BtnDesenhar.Content  = "Desenhar";
        PreviewCanvas.Cursor = Cursors.Arrow;
        e.Handled = true;
    }

    // ── Preview ───────────────────────────────────────────────────────────────
    private void PreviewCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => AtualizarPreview();

    private void AtualizarPreview()
    {
        Dispatcher.InvokeAsync(() =>
        {
            PreviewCanvas.Children.Clear();
            var steps = _vm.Snapshot;
            if (steps.Length == 0) return;

            double cw = PreviewCanvas.ActualWidth, ch = PreviewCanvas.ActualHeight;
            if (cw < 1 || ch < 1) return;

            double cx = 0, cy = 0;
            var pts = new List<(double x, double y)> { (cx, cy) };
            foreach (var s in steps) { cx += s.Dx; cy += s.Dy; pts.Add((cx, cy)); }

            double minX = pts.Min(p => p.x), maxX = pts.Max(p => p.x);
            double minY = pts.Min(p => p.y), maxY = pts.Max(p => p.y);
            double rX = Math.Max(maxX - minX, 20.0), rY = Math.Max(maxY - minY, 20.0);
            double scale = Math.Min((cw - 20) / rX, (ch - 20) / rY);
            double offX = cw / 2 - (minX + maxX) / 2 * scale;
            double offY = 10 - minY * scale;

            var purple    = new SolidColorBrush(Color.FromRgb(0xA8, 0x55, 0xF7));
            var purpleDim = new SolidColorBrush(Color.FromArgb(0x60, 0xA8, 0x55, 0xF7));

            for (int i = 1; i < pts.Count; i++)
                PreviewCanvas.Children.Add(new Line
                {
                    X1 = pts[i - 1].x * scale + offX, Y1 = pts[i - 1].y * scale + offY,
                    X2 = pts[i].x * scale + offX,     Y2 = pts[i].y * scale + offY,
                    Stroke = purpleDim, StrokeThickness = 1.5,
                });

            foreach (var (x, y) in pts)
            {
                var dot = new Ellipse { Width = 5, Height = 5, Fill = purple };
                Canvas.SetLeft(dot, x * scale + offX - 2.5);
                Canvas.SetTop(dot,  y * scale + offY - 2.5);
                PreviewCanvas.Children.Add(dot);
            }

            var start = new Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(Colors.White), Opacity = 0.8 };
            Canvas.SetLeft(start, pts[0].x * scale + offX - 3.5);
            Canvas.SetTop(start,  pts[0].y * scale + offY - 3.5);
            PreviewCanvas.Children.Add(start);
        });
    }

    // ── InputDialog ───────────────────────────────────────────────────────────
    private static string? InputDialog(string title, string prompt, string defaultValue = "")
    {
        var win = new Window
        {
            Title = title, Width = 300, Height = 140,
            WindowStyle = WindowStyle.ToolWindow, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = new SolidColorBrush(Color.FromRgb(0x09, 0x09, 0x1F)),
        };
        var tb = new TextBox
        {
            Text = defaultValue, Height = 26, Padding = new Thickness(4, 2, 4, 2),
            Background = new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x35)),
            Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE2, 0xF0)),
            BorderThickness = new Thickness(0),
        };
        var btnOk     = new Button { Content = "OK",       Width = 80, IsDefault = true };
        var btnCancel = new Button { Content = "Cancelar", Width = 80, IsCancel  = true };
        string? result = null;
        btnOk.Click     += (_, _) => { result = tb.Text; win.Close(); };
        btnCancel.Click += (_, _) => win.Close();
        var panel = new StackPanel { Margin = new Thickness(12) };
        panel.Children.Add(new TextBlock { Text = prompt, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8) });
        panel.Children.Add(tb);
        var btns = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0),
        };
        btns.Children.Add(btnOk);
        btns.Children.Add(new Rectangle { Width = 8 });
        btns.Children.Add(btnCancel);
        panel.Children.Add(btns);
        win.Content = panel;
        win.ShowDialog();
        return result;
    }
}
