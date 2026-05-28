namespace AttackSharkR6.Core;

public class Protocolo
{
    private readonly HidLayer _hid;
    public bool Conectado => _hid.Conectado;

    public Protocolo(HidLayer hid) => _hid = hid;

    private static bool AckOk(byte[] resp) => resp[1] == 0xA1;
    private static (byte hi, byte lo) BigEndian(ushort val) => ((byte)(val >> 8), (byte)(val & 0xFF));
    private static byte[] BigEndian4(uint val) => BitConverter.GetBytes(val).Reverse().ToArray();

    // ── Firmware / Profile ──────────────────────────────────────────────────
    public string GetVersaoFirmware()
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 16; buf[6] = 129;
        var r = _hid.EnviarEReceber(buf);
        return $"{r[7]:D2}.{r[8]:D2}.{r[9]:D2}.{r[10]:D2}";
    }

    public byte GetProfileAtivo()
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 1; buf[6] = 133;
        return _hid.EnviarEReceber(buf)[7];
    }

    public bool SetProfileAtivo(byte profileID)
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 1; buf[6] = 5; buf[7] = profileID;
        return AckOk(_hid.EnviarEReceber(buf));
    }

    public bool ResetProfile(byte profileID)
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 1; buf[6] = 13; buf[7] = profileID;
        _hid.EnviarEReceber(buf);
        return true;
    }

    public bool Default()
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[7] = 192; buf[8] = 1;
        _hid.EnviarEReceber(buf);
        return true;
    }

    // ── Polling Rate ────────────────────────────────────────────────────────
    public byte GetPollingRate()
    {
        var profileID = GetProfileAtivo();
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[5] = 1; buf[6] = 128; buf[7] = profileID;
        var r = _hid.EnviarEReceber(buf);
        return r[8] == 16 ? (byte)1 : r[8];
    }

    public void SetPollingRate(byte pollingRate)
    {
        var profileID = GetProfileAtivo();
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[5] = 1; buf[6] = 0; buf[7] = profileID; buf[8] = pollingRate;
        _hid.EnviarEReceber(buf);
    }

    // ── Sleep Time ──────────────────────────────────────────────────────────
    public ushort GetSleepTime()
    {
        var pid = GetProfileAtivo();
        var buf = HidLayer.NovoBuffer();
        buf[4] = 3; buf[6] = 135; buf[7] = pid;
        var r = _hid.EnviarEReceber(buf);
        return (ushort)((r[8] << 8) | r[9]);
    }

    public void SetSleepTime(ushort segundos)
    {
        var pid = GetProfileAtivo();
        var buf = HidLayer.NovoBuffer();
        buf[4] = 3; buf[6] = 7; buf[7] = pid;
        buf[8] = (byte)(segundos >> 8); buf[9] = (byte)(segundos & 0xFF);
        _hid.EnviarEReceber(buf);
    }

    // ── Battery ─────────────────────────────────────────────────────────────
    public (byte chargeStatus, byte percent) GetBateria()
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[6] = 131;
        var r = _hid.EnviarEReceber(buf);
        return (r[7], r[8]);
    }

    // ── DPI ─────────────────────────────────────────────────────────────────
    public byte GetDPIAtivo(byte profileID)
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[5] = 1; buf[6] = 130; buf[7] = profileID;
        return _hid.EnviarEReceber(buf)[8];
    }

    public void SetDPIAtivo(byte profileID, byte stage)
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[5] = 1; buf[6] = 2; buf[7] = profileID; buf[8] = stage;
        _hid.EnviarEReceber(buf);
    }

    // resp[8] = stageCount; resp[9+4i]<<8|resp[10+4i] = DPI per stage; resp[11+4i]/resp[12+4i] = Y axis (same)
    public (int[] values, byte stageAtivo) GetDPIStages(byte profileID)
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 10; buf[5] = 1; buf[6] = 129; buf[7] = profileID; buf[8] = 6;
        var r = _hid.EnviarEReceber(buf);
        byte stageAtivo = GetDPIAtivo(profileID);
        int count = Math.Min((int)r[8], 6);
        var values = new int[count];
        for (int i = 0; i < count; i++)
            values[i] = (r[9 + 4 * i] << 8) | r[10 + 4 * i];
        return (values, stageAtivo);
    }

    // dataP: [profileID, stageCount, xHi, xLo, yHi, yLo, ...] — X and Y are same value
    public void SetDPIStages(byte profileID, int[] values)
    {
        var buf = HidLayer.NovoBuffer();
        buf[5] = 1; buf[6] = 1;
        buf[7] = profileID;
        buf[8] = (byte)values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            var be = BitConverter.GetBytes((ushort)values[i]).Reverse().ToArray();
            buf[9 + i * 4] = be[0];
            buf[10 + i * 4] = be[1];
            buf[11 + i * 4] = be[0];
            buf[12 + i * 4] = be[1];
        }
        buf[4] = (byte)(values.Length * 4 + 2);
        _hid.EnviarEReceber(buf);
    }

    // ── Debounce ────────────────────────────────────────────────────────────
    public byte GetDebounce(byte profileID)
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[6] = 136; buf[7] = profileID;
        return _hid.EnviarEReceber(buf)[8];
    }

    public void SetDebounce(byte profileID, byte debounce)
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[6] = 8; buf[7] = profileID; buf[8] = debounce;
        _hid.EnviarEReceber(buf);
    }

    // ── Lift-Off ────────────────────────────────────────────────────────────
    public byte GetLiftOff()
    {
        var pid = GetProfileAtivo();
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[5] = 1; buf[6] = 136; buf[7] = pid;
        return _hid.EnviarEReceber(buf)[8];
    }

    public void SetLiftOff(byte distancia)
    {
        var pid = GetProfileAtivo();
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[5] = 1; buf[6] = 8; buf[7] = pid; buf[8] = distancia;
        _hid.EnviarEReceber(buf);
    }

    // ── Sensor toggles ──────────────────────────────────────────────────────
    public byte GetAngleSnap()
    {
        var pid = GetProfileAtivo();
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[5] = 1; buf[6] = 132; buf[7] = pid;
        return _hid.EnviarEReceber(buf)[8];
    }

    public void AngleSnapOnOff(byte enable)
    {
        var pid = GetProfileAtivo();
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[5] = 1; buf[6] = 4; buf[7] = pid; buf[8] = enable;
        _hid.EnviarEReceber(buf);
    }

    public byte GetMotionSync()
    {
        var pid = GetProfileAtivo();
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[5] = 1; buf[6] = 137; buf[7] = pid;
        return _hid.EnviarEReceber(buf)[8];
    }

    public void MotionSyncOnOff(byte enable)
    {
        var pid = GetProfileAtivo();
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[5] = 1; buf[6] = 9; buf[7] = pid; buf[8] = enable;
        _hid.EnviarEReceber(buf);
    }

    public byte GetRippleControl()
    {
        var pid = GetProfileAtivo();
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[5] = 1; buf[6] = 138; buf[7] = pid;
        return _hid.EnviarEReceber(buf)[8];
    }

    public void RippleControlOnOff(byte enable)
    {
        var pid = GetProfileAtivo();
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[5] = 1; buf[6] = 10; buf[7] = pid; buf[8] = enable;
        _hid.EnviarEReceber(buf);
    }

    // ── Key Bindings ────────────────────────────────────────────────────────
    // GetButton response: resp[9]=funcId, resp[10]=dataLen, resp[11+]=data
    // (SetButton sends a padding 0 at [9] before funcId, but the device does not echo it back)
    public byte[] GetButton(byte profileID, byte buttonID)
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 5; buf[5] = 3; buf[6] = 128;
        buf[7] = profileID; buf[8] = buttonID;
        return _hid.EnviarEReceber(buf);
    }

    public void SetButton(byte profileID, byte buttonID, byte functionID, byte[] data)
    {
        var buf = HidLayer.NovoBuffer();
        buf[5] = 3; buf[6] = 0;
        buf[7] = profileID; buf[8] = buttonID;
        buf[9] = 0; buf[10] = functionID;
        buf[11] = (byte)data.Length;
        for (int i = 0; i < data.Length; i++) buf[12 + i] = data[i];
        buf[4] = (byte)(5 + data.Length);
        _hid.EnviarEReceber(buf);
    }

    // ── Macros ──────────────────────────────────────────────────────────────
    // Poll-only read — does NOT resend command. Used to wait for ACK without disturbing ongoing flash op.
    private bool PollAck(int polls, int delayMs)
    {
        for (int i = 0; i < polls; i++)
        {
            Thread.Sleep(delayMs);
            var r = HidLayer.NovoBuffer();
            _hid.Receber(ref r);
            if (AckOk(r)) return true;
        }
        return false;
    }

    public bool AllocarMacro(ushort macroID, uint tamanhoTotal)
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 6; buf[5] = 4; buf[6] = 1;
        (buf[7], buf[8]) = BigEndian(macroID);
        var tam = BigEndian4(tamanhoTotal);
        for (int i = 0; i < 4; i++) buf[9 + i] = tam[i];

        // Send once, then poll — flash allocation can take >60ms
        _hid.Enviar(buf);
        if (PollAck(20, 50)) return true;

        // Two resend attempts with fresh polling each time
        for (int r = 0; r < 2; r++)
        {
            _hid.Enviar(buf);
            if (PollAck(20, 50)) return true;
        }
        return false;
    }

    public bool EnviarDadosMacro(ushort macroID, uint offset, byte[] dados)
    {
        var buf = HidLayer.NovoBuffer();
        buf[5] = 4; buf[6] = 3;
        (buf[7], buf[8]) = BigEndian(macroID);
        var off = BigEndian4(offset);
        for (int i = 0; i < 4; i++) buf[9 + i] = off[i];
        buf[13] = (byte)dados.Length;
        for (int i = 0; i < dados.Length; i++) buf[14 + i] = dados[i];
        buf[4] = (byte)(7 + dados.Length);

        _hid.Enviar(buf);
        if (PollAck(15, 30)) return true;

        for (int r = 0; r < 3; r++)
        {
            _hid.Enviar(buf);
            if (PollAck(15, 30)) return true;
        }
        return false;
    }

    public bool DeletarMacro(ushort macroID)
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 2; buf[5] = 4; buf[6] = 2;
        (buf[7], buf[8]) = BigEndian(macroID);
        return AckOk(_hid.EnviarEReceber(buf));
    }

    public void BindMacroLoop(byte profileID, byte buttonID, ushort macroID)
    {
        var (hi, lo) = BigEndian(macroID);
        SetButton(profileID, buttonID, 0x11, new byte[] { hi, lo });
    }

    // Splits data into 51-byte chunks and uploads each with correct offset.
    public bool UploadMacro(ushort macroID, byte[] data)
    {
        DeletarMacro(macroID);
        if (!AllocarMacro(macroID, (uint)data.Length)) return false;
        const int chunkSize = 51;
        for (int offset = 0; offset < data.Length; offset += chunkSize)
        {
            int len = Math.Min(chunkSize, data.Length - offset);
            var chunk = new byte[len];
            Array.Copy(data, offset, chunk, 0, len);
            if (!EnviarDadosMacro(macroID, (uint)offset, chunk)) return false;
        }
        return true;
    }

    public (ushort[] ids, uint[] sizes) GetMacrosExistentes()
    {
        var ids = new List<ushort>();
        var sizes = new List<uint>();
        var buf = HidLayer.NovoBuffer();
        buf[4] = 6; buf[5] = 4; buf[6] = 129;
        for (ushort id = 1; id < 30; id++)
        {
            buf[7] = (byte)(id >> 8);
            buf[8] = (byte)(id & 0xFF);
            var r = _hid.EnviarEReceber(buf);
            if (r[1] == 0xA1)
            {
                uint sz = (uint)((r[9] << 24) | (r[10] << 16) | (r[11] << 8) | r[12]);
                if (sz > 0) { ids.Add(id); sizes.Add(sz); }
            }
        }
        return (ids.ToArray(), sizes.ToArray());
    }

    public uint? GetMacroSize(ushort macroID)
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 6; buf[5] = 4; buf[6] = 129;
        (buf[7], buf[8]) = BigEndian(macroID);
        var r = _hid.EnviarEReceber(buf);
        if (!AckOk(r)) return null;
        uint sz = (uint)((r[9] << 24) | (r[10] << 16) | (r[11] << 8) | r[12]);
        return sz > 0 ? sz : null;
    }

    // Reads macro data from device in 51-byte chunks.
    // buf[6]=131 is the read variant of EnviarDadosMacro (128 + 3).
    // Response data starts at r[14] (same layout as write, device fills data bytes).
    public byte[]? GetMacroData(ushort macroID)
    {
        var size = GetMacroSize(macroID);
        if (size == null) return null;

        const int chunkSize = 51;
        var result = new byte[size.Value];
        for (uint offset = 0; offset < size.Value; offset += chunkSize)
        {
            int req = (int)Math.Min(chunkSize, size.Value - offset);
            var chunk = LerChunkMacro(macroID, offset, (byte)req);
            if (chunk == null) return null;
            Array.Copy(chunk, 0, result, offset, req);
        }
        return result;
    }

    private byte[]? LerChunkMacro(ushort macroID, uint offset, byte length)
    {
        var buf = HidLayer.NovoBuffer();
        buf[5] = 4; buf[6] = 131;
        (buf[7], buf[8]) = BigEndian(macroID);
        var off = BigEndian4(offset);
        for (int i = 0; i < 4; i++) buf[9 + i] = off[i];
        buf[13] = length;
        buf[4] = 7;
        var r = _hid.EnviarEReceber(buf);
        if (!AckOk(r)) return null;
        var chunk = new byte[length];
        Array.Copy(r, 14, chunk, 0, Math.Min(length, r.Length - 14));
        return chunk;
    }

    // ── Lighting ────────────────────────────────────────────────────────────────
    // effect: 0=OFF, 1=Glorious, 2=Seamless Breathing, 3=Breathing RGB,
    //         4=Single Color, 5=Breathing Single Color, 6=Tail, 7=Rave, 8=Wave
    public (byte zones, byte effect, byte direction, byte speed, byte[] colorData) GetLightingEffect(byte profileID, int colorDataLen = 3)
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = (byte)(5 + colorDataLen);
        buf[5] = 2; buf[6] = 128; buf[7] = profileID;
        var r = _hid.EnviarEReceber(buf);
        var colors = new byte[colorDataLen];
        for (int i = 0; i < colorDataLen; i++) colors[i] = r[12 + i];
        return (r[8], r[9], r[10], r[11], colors);
    }

    public void SetLightingEffect(byte profileID, byte zones, byte effect, byte direction, byte speed, byte[] colorData)
    {
        var buf = HidLayer.NovoBuffer();
        buf[5] = 2; buf[6] = 0;
        buf[7] = profileID; buf[8] = zones; buf[9] = effect;
        buf[10] = direction; buf[11] = speed;
        for (int i = 0; i < colorData.Length; i++) buf[12 + i] = colorData[i];
        buf[4] = (byte)(5 + colorData.Length);
        _hid.EnviarEReceber(buf);
    }

    public byte GetLightingBrightness(byte profileID)
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 3; buf[5] = 2; buf[6] = 130; buf[7] = profileID;
        return _hid.EnviarEReceber(buf)[9];
    }

    public void SetLightingBrightness(byte profileID, byte value)
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 3; buf[5] = 2; buf[6] = 2; buf[7] = profileID; buf[9] = value;
        _hid.EnviarEReceber(buf);
    }

    public byte[] GetDPIStageColors(byte profileID)
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 19; buf[5] = 2; buf[6] = 129; buf[7] = profileID;
        var r = _hid.EnviarEReceber(buf);
        var colors = new byte[18];
        Array.Copy(r, 8, colors, 0, Math.Min(18, r.Length - 8));
        return colors;
    }

    public void SetDPIStageColors(byte profileID, byte[] dpiColors)
    {
        var buf = HidLayer.NovoBuffer();
        buf[4] = 19; buf[5] = 2; buf[6] = 1; buf[7] = profileID;
        Array.Copy(dpiColors, 0, buf, 8, Math.Min(dpiColors.Length, buf.Length - 8));
        _hid.EnviarEReceber(buf);
    }
}
