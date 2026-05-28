using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AttackSharkR6.Core;
using AttackSharkR6.Models;
using AttackSharkR6.ViewModels;
using Microsoft.Win32;

namespace AttackSharkR6.Pages;

public partial class MacroPage : Page
{
    private readonly MacroViewModel _vm;
    private DateTime _ultimoEvento = DateTime.MinValue;

    // ── Global mouse hook ───────────────────────────────────────────────────
    private const int WH_MOUSE_LL    = 14;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONUP   = 0x0202;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_RBUTTONUP   = 0x0205;
    private const int WM_MBUTTONDOWN = 0x0207;
    private const int WM_MBUTTONUP   = 0x0208;
    private const int WM_MOUSEWHEEL  = 0x020A;
    private const int WM_XBUTTONDOWN = 0x020B;
    private const int WM_XBUTTONUP   = 0x020C;

    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string? lpModuleName);

    [StructLayout(LayoutKind.Sequential)]
    private struct MSLLHOOKSTRUCT { public int ptX, ptY, mouseData, flags, time; public IntPtr dwExtraInfo; }

    private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    private IntPtr _mouseHook = IntPtr.Zero;
    private LowLevelMouseProc? _mouseProc;

    private void SetMouseHook()
    {
        _mouseProc = MouseHookCallback;
        _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, GetModuleHandle(null), 0);
    }

    private void RemoveMouseHook()
    {
        if (_mouseHook != IntPtr.Zero) { UnhookWindowsHookEx(_mouseHook); _mouseHook = IntPtr.Zero; }
        _mouseProc = null;
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _vm.Gravando)
        {
            var s   = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
            int msg = wParam.ToInt32();
            Dispatcher.BeginInvoke(() => ProcessarMouse(msg, s.mouseData));
        }
        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private void ProcessarMouse(int msg, int mouseData)
    {
        if (!_vm.Gravando) return;
        MacroStep? step = null;
        switch (msg)
        {
            case WM_LBUTTONDOWN: step = BtnStep(TipoStep.BotaoMouseDown, 1); break;
            case WM_LBUTTONUP:   step = BtnStep(TipoStep.BotaoMouseUp,   1); break;
            case WM_RBUTTONDOWN: step = BtnStep(TipoStep.BotaoMouseDown, 2); break;
            case WM_RBUTTONUP:   step = BtnStep(TipoStep.BotaoMouseUp,   2); break;
            case WM_MBUTTONDOWN: step = BtnStep(TipoStep.BotaoMouseDown, 3); break;
            case WM_MBUTTONUP:   step = BtnStep(TipoStep.BotaoMouseUp,   3); break;
            case WM_XBUTTONDOWN:
            case WM_XBUTTONUP:
                byte xId = (byte)(((mouseData >> 16) & 0xFFFF) == 1 ? 4 : 5);
                step = BtnStep(msg == WM_XBUTTONDOWN ? TipoStep.BotaoMouseDown : TipoStep.BotaoMouseUp, xId);
                break;
            case WM_MOUSEWHEEL:
                short delta = (short)(mouseData >> 16);
                step = new MacroStep { Tipo = TipoStep.Scroll, Parametro = delta > 0 ? (byte)0x01 : (byte)0xFF };
                break;
        }
        if (step != null) { AdicionarDelay(); AdicionarStep(step); }
    }

    private static MacroStep BtnStep(TipoStep t, byte id) => new() { Tipo = t, Parametro = id };

    // ── Construtor ──────────────────────────────────────────────────────────
    public MacroPage(Protocolo protocolo)
    {
        InitializeComponent();
        _vm = new MacroViewModel(protocolo);

        ListMacros.ItemsSource = _vm.MacrosExistentes;
        ListSteps.ItemsSource  = _vm.Steps;

        TxtMacroId.SetBinding(System.Windows.Controls.TextBox.TextProperty,
            new System.Windows.Data.Binding(nameof(MacroViewModel.MacroId))
            {
                Source = _vm,
                Mode = System.Windows.Data.BindingMode.TwoWay,
                UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged,
            });

        Loaded += async (_, _) => await _vm.CarregarMacrosAsync();
    }

    // ── Gravação ────────────────────────────────────────────────────────────
    private void BtnGravar_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Gravando) PararGravacao();
        else              IniciarGravacao();
    }

    private void IniciarGravacao()
    {
        _vm.LimparSteps();
        _vm.Gravando = true;
        _ultimoEvento = DateTime.MinValue;
        BtnGravar.Content = "Parar";

        var win = Window.GetWindow(this);
        if (win != null) { win.PreviewKeyDown += OnKeyDown; win.PreviewKeyUp += OnKeyUp; }
        SetMouseHook();
    }

    private void PararGravacao()
    {
        _vm.Gravando = false;
        BtnGravar.Content = "Gravar";

        var win = Window.GetWindow(this);
        if (win != null) { win.PreviewKeyDown -= OnKeyDown; win.PreviewKeyUp -= OnKeyUp; }
        RemoveMouseHook();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (!_vm.Gravando) return;
        e.Handled = true;
        AdicionarDelay();
        var step = MacroStep.DeTecla(e.Key, down: true);
        if (step != null) AdicionarStep(step);
    }

    private void OnKeyUp(object sender, KeyEventArgs e)
    {
        if (!_vm.Gravando) return;
        e.Handled = true;
        AdicionarDelay();
        var step = MacroStep.DeTecla(e.Key, down: false);
        if (step != null) AdicionarStep(step);
    }

    private void AdicionarDelay()
    {
        var agora = DateTime.Now;
        if (_ultimoEvento != DateTime.MinValue)
        {
            var ms = (int)(agora - _ultimoEvento).TotalMilliseconds;
            if (ms >= 10) AdicionarStep(MacroStep.DeDelay(ms));
        }
        _ultimoEvento = agora;
    }

    private void AdicionarStep(MacroStep step)
    {
        _vm.AdicionarStep(step);
        if (_vm.Steps.Count > 0)
            ListSteps.ScrollIntoView(_vm.Steps[^1]);
    }

    // ── Lista de macros ─────────────────────────────────────────────────────
    private void NovoMacro_Click(object sender, MouseButtonEventArgs e)
    {
        _vm.NovoMacro();
        ListMacros.SelectedIndex = ListMacros.Items.Count - 1;
    }

    private void ListMacros_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ListMacros.SelectedItem is string item)
            _vm.SelecionarMacro(item);
    }

    // ── Salvar / Carregar / Deletar ─────────────────────────────────────────
    private async void BtnSalvar_Click(object sender, RoutedEventArgs e)
    {
        if (!_vm.Conectado || _vm.Steps.Count == 0) return;

        BtnSalvar.IsEnabled = false;
        try
        {
            bool ok = await _vm.UploadAsync();
            if (!ok)
                MessageBox.Show("Falha ao enviar macro.", "Erro", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { BtnSalvar.IsEnabled = true; }
    }

    private async void BtnCarregar_Click(object sender, RoutedEventArgs e)
    {
        if (!_vm.Conectado)
        {
            MessageBox.Show("Mouse nao conectado.", "Erro", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        BtnCarregar.IsEnabled = false;
        BtnCarregar.Content = "Carregando...";
        try
        {
            if (_vm.Gravando) PararGravacao();

            var steps = await _vm.CarregarDoMouseAsync();
            if (steps == null)
            {
                MessageBox.Show("Macro nao encontrado no mouse.", "Aviso", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (steps.Count == 0)
            {
                MessageBox.Show("Macro existe mas nao contem steps reconheciveis (pode ser anti-recoil).", "Aviso", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _vm.LimparSteps();
            foreach (var s in steps) AdicionarStep(s);
        }
        finally { BtnCarregar.IsEnabled = true; BtnCarregar.Content = "Carregar"; }
    }

    private void BtnDeletar_Click(object sender, RoutedEventArgs e)
    {
        _vm.DeletarMacroAtual();
        if (ListMacros.SelectedItem is string item)
            _vm.MacrosExistentes.Remove(item);
        _vm.LimparSteps();
    }

    // ── Import / Export ─────────────────────────────────────────────────────
    private void BtnImportar_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Macro JSON (*.json)|*.json|Todos os arquivos (*.*)|*.*", Title = "Importar Macro" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var steps = _vm.ImportarJson(File.ReadAllText(dlg.FileName));
            if (steps == null || steps.Count == 0)
            {
                MessageBox.Show("Arquivo vazio ou formato invalido.", "Importar", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (_vm.Gravando) PararGravacao();
            _vm.LimparSteps();
            foreach (var s in steps) AdicionarStep(s);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Erro ao importar: {ex.Message}", "Erro", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BtnExportar_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Steps.Count == 0)
        {
            MessageBox.Show("Nenhum step gravado para exportar.", "Exportar", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var dlg = new SaveFileDialog { Filter = "Macro JSON (*.json)|*.json", FileName = $"macro_{_vm.MacroId}.json" };
        if (dlg.ShowDialog() != true) return;
        try { File.WriteAllText(dlg.FileName, _vm.ExportarJson()); }
        catch (Exception ex)
        {
            MessageBox.Show($"Erro ao exportar: {ex.Message}", "Erro", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
