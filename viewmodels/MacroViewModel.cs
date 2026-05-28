using System.Collections.ObjectModel;
using AttackSharkR6.Core;
using AttackSharkR6.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AttackSharkR6.ViewModels;

public partial class MacroViewModel : ObservableObject
{
    private readonly Protocolo _protocolo;

    [ObservableProperty] private bool _gravando;
    [ObservableProperty] private string _macroId = "1";

    public ObservableCollection<MacroStep> Steps { get; } = new();
    public ObservableCollection<string> MacrosExistentes { get; } = new();

    public bool Conectado => _protocolo.Conectado;

    public MacroViewModel(Protocolo protocolo) => _protocolo = protocolo;

    public async Task CarregarMacrosAsync()
    {
        if (!_protocolo.Conectado) return;
        try
        {
            var (ids, _) = await Task.Run(() => _protocolo.GetMacrosExistentes());
            foreach (var id in ids)
            {
                var label = $"Macro {id:D4}";
                if (!MacrosExistentes.Contains(label))
                    MacrosExistentes.Add(label);
            }
        }
        catch { }
    }

    public void AdicionarStep(MacroStep step) => Steps.Add(step);

    public void LimparSteps() => Steps.Clear();

    public async Task<bool> UploadAsync()
    {
        if (!_protocolo.Conectado || Steps.Count == 0) return false;
        if (!ushort.TryParse(MacroId, out var id)) return false;
        var data = MacroStep.SerializarLista(Steps.ToList());
        return await Task.Run(() => _protocolo.UploadMacro(id, data));
    }

    public async Task<List<MacroStep>?> CarregarDoMouseAsync()
    {
        if (!_protocolo.Conectado) return null;
        if (!ushort.TryParse(MacroId, out var id)) return null;
        var raw = await Task.Run(() => _protocolo.GetMacroData(id));
        return raw == null ? null : MacroStep.FromBytes(raw);
    }

    public void DeletarMacroAtual()
    {
        if (!ushort.TryParse(MacroId, out var id)) return;
        Task.Run(() => _protocolo.DeletarMacro(id));
    }

    public void NovoMacro()
    {
        var id = (ushort)(MacrosExistentes.Count + 1);
        MacrosExistentes.Add($"Macro {id:D4}");
        MacroId = id.ToString("D4");
    }

    public void SelecionarMacro(string item) => MacroId = item.Replace("Macro ", "");

    public List<MacroStep>? ImportarJson(string json) => MacroStep.DeserializarListaJson(json);

    public string ExportarJson() => MacroStep.SerializarListaJson(Steps.ToList());
}
