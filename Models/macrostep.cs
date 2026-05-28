using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Input;

namespace AttackSharkR6.Models;

public enum TipoStep
{
    TeclaDown,
    TeclaUp,
    ModificadorDown,
    ModificadorUp,
    BotaoMouseDown,
    BotaoMouseUp,
    Scroll,
    Delay,
}

public class MacroStep
{
    public TipoStep Tipo { get; set; }
    public byte Parametro { get; set; }
    public int DelayMs { get; set; }

    public override string ToString() => Tipo switch
    {
        TipoStep.TeclaDown      => $"[ KEY_DOWN ] {NomeTecla(Parametro)}",
        TipoStep.TeclaUp        => $"[ KEY_UP   ] {NomeTecla(Parametro)}",
        TipoStep.ModificadorDown => $"[ MOD_DOWN ] {NomeModificador(Parametro)}",
        TipoStep.ModificadorUp  => $"[ MOD_UP   ] {NomeModificador(Parametro)}",
        TipoStep.BotaoMouseDown => $"[ BTN_DOWN ] {NomeBotao(Parametro)}",
        TipoStep.BotaoMouseUp   => $"[ BTN_UP   ] {NomeBotao(Parametro)}",
        TipoStep.Scroll         => $"[ SCROLL   ] {(Parametro == 0xFF ? "Down" : "Up")}",
        TipoStep.Delay          => $"[ DELAY    ] {DelayMs}ms",
        _                       => "[ UNKNOWN  ]"
    };

    public byte[] Serializar() => Tipo switch
    {
        TipoStep.TeclaDown       => new[] { (byte)0x02, Parametro },
        TipoStep.TeclaUp         => new[] { (byte)0x03, Parametro },
        TipoStep.ModificadorDown => new[] { (byte)0x09, Parametro },
        TipoStep.ModificadorUp   => new[] { (byte)0x0A, Parametro },
        TipoStep.BotaoMouseDown  => new[] { (byte)0x01, Parametro },
        TipoStep.BotaoMouseUp    => new[] { (byte)0x01, (byte)0x00 },
        TipoStep.Scroll          => new[] { (byte)0x10, Parametro },
        TipoStep.Delay           => SerializarDelay(),
        _                        => Array.Empty<byte>()
    };

    private byte[] SerializarDelay()
    {
        long ms = DelayMs;
        if (ms <= 255)
            return new[] { (byte)0x20, (byte)ms };
        var be = BitConverter.GetBytes(ms).Reverse().ToArray();
        if (ms <= 65535)
            return new[] { (byte)0x21, be[6], be[7] };
        if (ms <= 16777215)
            return new[] { (byte)0x22, be[5], be[6], be[7] };
        return new[] { (byte)0x23, be[4], be[5], be[6], be[7] };
    }

    // Serializa lista de steps em array de bytes para enviar ao firmware.
    public static byte[] SerializarLista(IEnumerable<MacroStep> steps)
    {
        var bytes = new List<byte>();
        foreach (var s in steps)
            bytes.AddRange(s.Serializar());
        return bytes.ToArray();
    }

    // Cria um MacroStep de tecla a partir de uma Key WPF → HID scancode.
    public static MacroStep? DeTecla(Key key, bool down)
    {
        byte? hid = KeyToHid(key);
        if (hid == null) return null;

        if (IsModificador(key))
            return new MacroStep { Tipo = down ? TipoStep.ModificadorDown : TipoStep.ModificadorUp, Parametro = ModificadorByte(key) };

        return new MacroStep { Tipo = down ? TipoStep.TeclaDown : TipoStep.TeclaUp, Parametro = hid.Value };
    }

    public static MacroStep DeDelay(int ms)
        => new() { Tipo = TipoStep.Delay, DelayMs = ms };

    private static readonly JsonSerializerOptions _jsonOpts = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string SerializarListaJson(IEnumerable<MacroStep> steps)
        => JsonSerializer.Serialize(steps, _jsonOpts);

    public static List<MacroStep>? DeserializarListaJson(string json)
        => JsonSerializer.Deserialize<List<MacroStep>>(json, _jsonOpts);

    public static List<MacroStep> FromBytes(byte[] data)
    {
        var steps = new List<MacroStep>();
        int i = 0;
        while (i < data.Length)
        {
            byte b = data[i++];
            switch (b)
            {
                case 0x01 when i < data.Length:
                    byte btnId = data[i++];
                    steps.Add(btnId == 0
                        ? new MacroStep { Tipo = TipoStep.BotaoMouseUp, Parametro = 0 }
                        : new MacroStep { Tipo = TipoStep.BotaoMouseDown, Parametro = btnId });
                    break;
                case 0x02 when i < data.Length:
                    steps.Add(new MacroStep { Tipo = TipoStep.TeclaDown, Parametro = data[i++] });
                    break;
                case 0x03 when i < data.Length:
                    steps.Add(new MacroStep { Tipo = TipoStep.TeclaUp, Parametro = data[i++] });
                    break;
                case 0x08 when i + 3 < data.Length:
                    i += 4; // mouse movement — not representable as MacroStep, skip
                    break;
                case 0x09 when i < data.Length:
                    steps.Add(new MacroStep { Tipo = TipoStep.ModificadorDown, Parametro = data[i++] });
                    break;
                case 0x0A when i < data.Length:
                    steps.Add(new MacroStep { Tipo = TipoStep.ModificadorUp, Parametro = data[i++] });
                    break;
                case 0x10 when i < data.Length:
                    steps.Add(new MacroStep { Tipo = TipoStep.Scroll, Parametro = data[i++] });
                    break;
                case 0x20 when i < data.Length:
                    steps.Add(DeDelay(data[i++]));
                    break;
                case 0x21 when i + 1 < data.Length:
                    steps.Add(DeDelay((data[i] << 8) | data[i + 1]));
                    i += 2;
                    break;
                case 0x22 when i + 2 < data.Length:
                    steps.Add(DeDelay((data[i] << 16) | (data[i + 1] << 8) | data[i + 2]));
                    i += 3;
                    break;
                case 0x23 when i + 3 < data.Length:
                    steps.Add(DeDelay((data[i] << 24) | (data[i + 1] << 16) | (data[i + 2] << 8) | data[i + 3]));
                    i += 4;
                    break;
                // unknown byte — stop parsing
                default:
                    i = data.Length;
                    break;
            }
        }
        return steps;
    }

    // ── Nomes amigáveis ─────────────────────────────────────────────────────
    private static string NomeTecla(byte hid) =>
        HidNames.TryGetValue(hid, out var n) ? n : $"0x{hid:X2}";

    private static string NomeBotao(byte id) => id switch
    {
        1 => "Left", 2 => "Right", 3 => "Middle", 4 => "Backward", 5 => "Forward",
        _ => id.ToString()
    };

    private static string NomeModificador(byte mod) => mod switch
    {
        0x01 => "LCtrl", 0x02 => "LShift", 0x04 => "LAlt", 0x08 => "LWin",
        0x10 => "RCtrl", 0x20 => "RShift", 0x40 => "RAlt", 0x80 => "RWin",
        _ => $"Mod{mod:X2}"
    };

    // ── HID scancode map ────────────────────────────────────────────────────
    private static bool IsModificador(Key k) => k is Key.LeftCtrl or Key.RightCtrl
        or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt
        or Key.LWin or Key.RWin;

    private static byte ModificadorByte(Key k) => k switch
    {
        Key.LeftCtrl   => 0x01,
        Key.LeftShift  => 0x02,
        Key.LeftAlt    => 0x04,
        Key.LWin       => 0x08,
        Key.RightCtrl  => 0x10,
        Key.RightShift => 0x20,
        Key.RightAlt   => 0x40,
        Key.RWin       => 0x80,
        _              => 0x00
    };

    private static byte? KeyToHid(Key k) =>
        HidMap.TryGetValue(k, out var v) ? v : null;

    private static readonly Dictionary<Key, byte> HidMap = new()
    {
        [Key.A] = 4,  [Key.B] = 5,  [Key.C] = 6,  [Key.D] = 7,  [Key.E] = 8,
        [Key.F] = 9,  [Key.G] = 10, [Key.H] = 11, [Key.I] = 12, [Key.J] = 13,
        [Key.K] = 14, [Key.L] = 15, [Key.M] = 16, [Key.N] = 17, [Key.O] = 18,
        [Key.P] = 19, [Key.Q] = 20, [Key.R] = 21, [Key.S] = 22, [Key.T] = 23,
        [Key.U] = 24, [Key.V] = 25, [Key.W] = 26, [Key.X] = 27, [Key.Y] = 28,
        [Key.Z] = 29,
        [Key.D1] = 30, [Key.D2] = 31, [Key.D3] = 32, [Key.D4] = 33, [Key.D5] = 34,
        [Key.D6] = 35, [Key.D7] = 36, [Key.D8] = 37, [Key.D9] = 38, [Key.D0] = 39,
        [Key.Return]    = 40, [Key.Escape]  = 41, [Key.Back]   = 42,
        [Key.Tab]       = 43, [Key.Space]   = 44,
        [Key.OemMinus]  = 45, [Key.OemPlus] = 46, [Key.OemOpenBrackets] = 47,
        [Key.OemCloseBrackets] = 48, [Key.OemPipe] = 49,
        [Key.OemSemicolon] = 51, [Key.OemQuotes] = 52,
        [Key.OemTilde]  = 53, [Key.OemComma] = 54, [Key.OemPeriod] = 55,
        [Key.OemQuestion] = 56,
        [Key.CapsLock]  = 57,
        [Key.F1]  = 58, [Key.F2]  = 59, [Key.F3]  = 60, [Key.F4]  = 61,
        [Key.F5]  = 62, [Key.F6]  = 63, [Key.F7]  = 64, [Key.F8]  = 65,
        [Key.F9]  = 66, [Key.F10] = 67, [Key.F11] = 68, [Key.F12] = 69,
        [Key.PrintScreen] = 70, [Key.Scroll] = 71, [Key.Pause]  = 72,
        [Key.Insert]    = 73, [Key.Home]   = 74, [Key.PageUp]   = 75,
        [Key.Delete]    = 76, [Key.End]    = 77, [Key.PageDown] = 78,
        [Key.Right] = 79, [Key.Left] = 80, [Key.Down] = 81, [Key.Up] = 82,
        [Key.LeftCtrl]  = 0xE0, [Key.LeftShift]  = 0xE1, [Key.LeftAlt]   = 0xE2,
        [Key.LWin]      = 0xE3, [Key.RightCtrl]  = 0xE4, [Key.RightShift] = 0xE5,
        [Key.RightAlt]  = 0xE6, [Key.RWin]       = 0xE7,
    };

    private static readonly Dictionary<byte, string> HidNames = new()
    {
        [4]="A",[5]="B",[6]="C",[7]="D",[8]="E",[9]="F",[10]="G",[11]="H",
        [12]="I",[13]="J",[14]="K",[15]="L",[16]="M",[17]="N",[18]="O",[19]="P",
        [20]="Q",[21]="R",[22]="S",[23]="T",[24]="U",[25]="V",[26]="W",[27]="X",
        [28]="Y",[29]="Z",
        [30]="1",[31]="2",[32]="3",[33]="4",[34]="5",[35]="6",[36]="7",[37]="8",
        [38]="9",[39]="0",
        [40]="Enter",[41]="Esc",[42]="Backspace",[43]="Tab",[44]="Space",
        [45]="-",[46]="=",[47]="[",[48]="]",[49]="\\",
        [51]=";",[52]="'",[53]="`",[54]=",",[55]=".",[56]="/",
        [57]="Caps",
        [58]="F1",[59]="F2",[60]="F3",[61]="F4",[62]="F5",[63]="F6",
        [64]="F7",[65]="F8",[66]="F9",[67]="F10",[68]="F11",[69]="F12",
        [73]="Insert",[74]="Home",[75]="PgUp",[76]="Delete",[77]="End",[78]="PgDn",
        [79]="Right",[80]="Left",[81]="Down",[82]="Up",
        [0xE0]="LCtrl",[0xE1]="LShift",[0xE2]="LAlt",[0xE3]="LWin",
        [0xE4]="RCtrl",[0xE5]="RShift",[0xE6]="RAlt",[0xE7]="RWin",
    };
}
