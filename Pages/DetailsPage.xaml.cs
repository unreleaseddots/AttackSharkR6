using System.Windows;
using System.Windows.Controls;
using AttackSharkR6.Core;
using AttackSharkR6.ViewModels;

namespace AttackSharkR6.Pages;

public partial class DetailsPage : Page
{
    private readonly DetailsViewModel _vm;
    private readonly Protocolo _protocolo;

    public DetailsPage(Protocolo protocolo)
    {
        // Must be set before InitializeComponent — CmbPolling fires SelectionChanged during XAML init
        _protocolo = protocolo;
        _vm = new DetailsViewModel(protocolo);
        InitializeComponent();
        DataContext = _vm;
        // Sync tag-based controls whenever a load finishes
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DetailsViewModel.Carregando) && !_vm.Carregando)
                SincronizarControlesNaoBindados();
        };
        Loaded += async (_, _) => await CarregarComRetry();
    }

    private async Task CarregarComRetry()
    {
        for (int i = 0; i < 6; i++)
        {
            if (_protocolo.Conectado) { await _vm.CarregarAsync(); return; }
            await Task.Delay(500);
        }
    }

    private void SincronizarControlesNaoBindados()
    {
        // CmbPolling — detach to suppress hardware call on programmatic select
        CmbPolling.SelectionChanged -= CmbPolling_Changed;
        foreach (ComboBoxItem item in CmbPolling.Items)
            if (item.Tag?.ToString() == _vm.PollingRate.ToString())
            { CmbPolling.SelectedItem = item; break; }
        CmbPolling.SelectionChanged += CmbPolling_Changed;

        // RadioButtons — setting IsChecked doesn't fire Click
        switch (_vm.LiftOff)
        {
            case 2: Lod2.IsChecked = true; break;
            case 3: Lod3.IsChecked = true; break;
            default: Lod1.IsChecked = true; break;
        }
    }

    private void CmbPolling_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (CmbPolling.SelectedItem is ComboBoxItem item && item.Tag is string tag)
            _vm.SetPollingRate(byte.Parse(tag));
    }

    private void Lod_Click(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton rb && rb.Tag is string tag)
            _vm.SetLiftOff(byte.Parse(tag));
    }
}
