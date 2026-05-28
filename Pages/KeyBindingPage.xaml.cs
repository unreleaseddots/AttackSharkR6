using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AttackSharkR6.Core;
using AttackSharkR6.ViewModels;

namespace AttackSharkR6.Pages;

public partial class KeyBindingPage : Page
{
    private readonly KeyBindingViewModel _vm;
    private readonly Dictionary<string, System.Windows.Shapes.Path> _highlights;
    private readonly Dictionary<string, System.Windows.Shapes.Rectangle> _highlightRects;
    private readonly Dictionary<string, Border> _cards;
    private readonly Dictionary<string, TextBlock> _labels;

    private static readonly (string label, byte funcId, byte[] data)[] Opcoes =
    {
        ("Left Button",     1,    new byte[] { 1  }),
        ("Right Button",    1,    new byte[] { 2  }),
        ("Middle Button",   1,    new byte[] { 3  }),
        ("Forward",         1,    new byte[] { 5  }),
        ("Backward",        1,    new byte[] { 4  }),
        ("Scroll Up",       1,    new byte[] { 16 }),
        ("Scroll Down",     1,    new byte[] { 17 }),
        ("DPI Loop",        7,    new byte[] { 0  }),
        ("DPI Up",          7,    new byte[] { 1  }),
        ("DPI Down",        7,    new byte[] { 2  }),
        ("Disabled",        0,    Array.Empty<byte>()),
        ("Macro Nx...",     0x10, Array.Empty<byte>()),
        ("Macro Loop...",   0x11, Array.Empty<byte>()),
        ("Macro Toggle...", 0x12, Array.Empty<byte>()),
    };

    private string _tagAtual = "";
    private bool _abrindoPopup;
    private int _macroTipoIdx = -1;

    public KeyBindingPage(Protocolo protocolo)
    {
        InitializeComponent();
        _vm = new KeyBindingViewModel(protocolo);

        _highlights = new() { { "1", HighlightBtn1 }, { "2", HighlightBtn2 } };
        _highlightRects = new()
        {
            { "3", HighlightBtn3 }, { "4", HighlightBtn4 },
            { "5", HighlightBtn5 }, { "6", HighlightBtn6 }, { "7", HighlightBtn7 },
        };
        _cards = new()
        {
            { "1", CardBtn1 }, { "2", CardBtn2 }, { "3", CardBtn3 },
            { "4", CardBtn4 }, { "5", CardBtn5 }, { "6", CardBtn6 }, { "7", CardBtn7 },
        };
        _labels = new()
        {
            { "1", LblBtn1 }, { "2", LblBtn2 }, { "3", LblBtn3 },
            { "4", LblBtn4 }, { "5", LblBtn5 }, { "6", LblBtn6 }, { "7", LblBtn7 },
        };

        // registered after _labels is initialized
        _vm.LabelAtualizado += (tag, label) =>
        {
            if (_labels.TryGetValue(tag, out var lbl)) lbl.Text = label;
        };

        foreach (var (label, _, _) in Opcoes)
            PopupLista.Items.Add(label);

        Loaded += async (_, _) => await CarregarComRetry();
    }

    private async Task CarregarComRetry()
    {
        for (int i = 0; i < 6; i++)
        {
            if (_vm.Conectado) { await _vm.CarregarAsync(); return; }
            await Task.Delay(500);
        }
    }

    private void Btn_Click(object sender, MouseButtonEventArgs e)
    {
        string tag = sender switch
        {
            Border b => b.Tag?.ToString() ?? "",
            System.Windows.Shapes.Path p => p.Tag?.ToString() ?? "",
            System.Windows.Shapes.Rectangle r => r.Tag?.ToString() ?? "",
            _ => "",
        };
        if (string.IsNullOrEmpty(tag)) return;

        _tagAtual = tag;
        _macroTipoIdx = -1;
        PainelMacro.Visibility = Visibility.Collapsed;
        PainelLista.Visibility = Visibility.Visible;
        PopupTitulo.Text = "ATRIBUIR FUNÇÃO";
        PopupSub.Text = "Selecione a função para este botão";
        _abrindoPopup = true;
        PopupLista.SelectedIndex = -1;
        _abrindoPopup = false;
        PopupOverlay.Visibility = Visibility.Visible;
    }

    private async void PopupLista_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_abrindoPopup) return;
        int idx = PopupLista.SelectedIndex;
        if (idx < 0 || string.IsNullOrEmpty(_tagAtual)) return;

        if (idx >= 11)
        {
            _macroTipoIdx = idx;
            PainelLista.Visibility = Visibility.Collapsed;
            PainelRepetir.Visibility = (idx == 11) ? Visibility.Visible : Visibility.Collapsed;
            PopupTitulo.Text = "CONFIGURAR MACRO";
            PopupSub.Text = Opcoes[idx].label.Replace("...", "");
            PainelMacro.Visibility = Visibility.Visible;
            return;
        }

        PopupOverlay.Visibility = Visibility.Collapsed;
        var (label, funcId, data) = Opcoes[idx];
        await _vm.SetBindingAsync(_tagAtual, funcId, data, label);
    }

    private void BtnVoltarMacro_Click(object sender, RoutedEventArgs e)
    {
        PainelMacro.Visibility = Visibility.Collapsed;
        PainelLista.Visibility = Visibility.Visible;
        PopupTitulo.Text = "ATRIBUIR FUNÇÃO";
        PopupSub.Text = "Selecione a função para este botão";
        _macroTipoIdx = -1;
    }

    private async void BtnAplicarMacro_Click(object sender, RoutedEventArgs e)
    {
        if (_macroTipoIdx < 0 || string.IsNullOrEmpty(_tagAtual)) return;
        if (!ushort.TryParse(TxtMacroId.Text.Trim(), out var macroId) || macroId == 0) return;

        byte funcId = Opcoes[_macroTipoIdx].funcId;
        byte[] data;
        string label;

        if (funcId == 0x10)
        {
            if (!byte.TryParse(TxtRepetir.Text.Trim(), out var count) || count == 0) count = 1;
            data  = new byte[] { (byte)(macroId >> 8), (byte)(macroId & 0xFF), count };
            label = $"Macro×{count}-{macroId:D4}";
        }
        else
        {
            data  = new byte[] { (byte)(macroId >> 8), (byte)(macroId & 0xFF) };
            label = funcId == 0x11 ? $"Macro Loop-{macroId:D4}" : $"Macro Toggle-{macroId:D4}";
        }

        FecharPopup();
        await _vm.SetBindingAsync(_tagAtual, funcId, data, label);
    }

    private void BtnPopupFechar_Click(object sender, RoutedEventArgs e) => FecharPopup();
    private void PopupFundo_MouseDown(object sender, MouseButtonEventArgs e) => FecharPopup();

    private void FecharPopup()
    {
        PopupOverlay.Visibility = Visibility.Collapsed;
        PainelMacro.Visibility = Visibility.Collapsed;
        PainelLista.Visibility = Visibility.Visible;
        _macroTipoIdx = -1;
    }

    private void BtnCard_Enter(object sender, MouseEventArgs e)
    {
        if (sender is Border b)
        {
            b.BorderBrush = new SolidColorBrush(Color.FromRgb(0xA7, 0x8B, 0xFA));
            var tag = b.Tag?.ToString() ?? "";
            if (_highlights.TryGetValue(tag, out var h)) h.Opacity = 1;
            if (_highlightRects.TryGetValue(tag, out var r))
                r.Fill = new SolidColorBrush(Color.FromArgb(0x40, 0xA7, 0x8B, 0xFA));
        }
    }

    private void BtnCard_Leave(object sender, MouseEventArgs e)
    {
        if (sender is Border b)
        {
            b.BorderBrush = new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x2E));
            var tag = b.Tag?.ToString() ?? "";
            if (_highlights.TryGetValue(tag, out var h)) h.Opacity = 0;
            if (_highlightRects.TryGetValue(tag, out var r))
                r.Fill = new SolidColorBrush(Color.FromRgb(0x11, 0x11, 0x20));
        }
    }

    private void MouseShape_Enter(object sender, MouseEventArgs e)
    {
        var tag = "";
        if (sender is System.Windows.Shapes.Path p) { p.Opacity = 1; tag = p.Tag?.ToString() ?? ""; }
        if (sender is System.Windows.Shapes.Rectangle r)
        {
            r.Fill = new SolidColorBrush(Color.FromArgb(0x60, 0xA7, 0x8B, 0xFA));
            tag = r.Tag?.ToString() ?? "";
        }
        if (_cards.TryGetValue(tag, out var card))
            card.BorderBrush = new SolidColorBrush(Color.FromRgb(0xA7, 0x8B, 0xFA));
    }

    private void MouseShape_Leave(object sender, MouseEventArgs e)
    {
        var tag = "";
        if (sender is System.Windows.Shapes.Path p) { p.Opacity = 0; tag = p.Tag?.ToString() ?? ""; }
        if (sender is System.Windows.Shapes.Rectangle r)
        {
            r.Fill = new SolidColorBrush(Color.FromRgb(0x11, 0x11, 0x20));
            tag = r.Tag?.ToString() ?? "";
        }
        if (_cards.TryGetValue(tag, out var card))
            card.BorderBrush = new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x2E));
    }
}
