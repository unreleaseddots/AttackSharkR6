using HidSharp;

namespace AttackSharkR6.Core;

public class HidLayer : IDisposable
{
    private const ushort VID       = 0x373E;
    private const ushort PID_USB   = 0x0021;
    private const ushort PID_DONGLE = 0x0022;
    public  const int    TamanhoBuffer = 65;
    private const int    DelayMs    = 80;

    private HidDevice? _dispositivo;
    private byte       _reportId   = 0x00;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public bool    Conectado  => _dispositivo != null;
    public string? UltimoErro { get; private set; }

    // Tries every matching HID interface; picks the first one where
    // SetFeature+GetFeature actually works and returns an ACK (0xA1 at resp[1]).
    // Falls back to "found but unverified" if none return ACK.
    public bool Conectar()
    {
        _dispositivo = null;
        _reportId    = 0;
        UltimoErro   = null;

        var candidatos = new List<HidDevice>();
        try
        {
            foreach (var dev in DeviceList.Local.GetHidDevices())
            {
                try
                {
                    if (dev.VendorID != VID) continue;
                    if (dev.ProductID != PID_USB && dev.ProductID != PID_DONGLE) continue;
                    int fl = 0;
                    try { fl = dev.GetMaxFeatureReportLength(); } catch { }
                    if (fl >= TamanhoBuffer - 1)   // accept 64 or 65
                        candidatos.Add(dev);
                }
                catch { }
            }
        }
        catch (Exception ex) { UltimoErro = $"Erro enumerando dispositivos: {ex.Message}"; return false; }

        if (candidatos.Count == 0)
        {
            UltimoErro = "Nenhum dispositivo com VID/PID correto encontrado.";
            return false;
        }

        // For each candidate, try to open and probe report IDs 0-15
        foreach (var dev in candidatos)
        {
            HidStream? stream = null;
            try
            {
                stream = dev.Open();
            }
            catch (Exception ex)
            {
                UltimoErro = $"Não foi possível abrir o dispositivo: {ex.Message}";
                continue;
            }

            try
            {
                for (byte id = 0; id <= 0x0F; id++)
                {
                    try
                    {
                        // Use GetProfileAtivo (small, safe read command) as probe
                        var testBuf = new byte[TamanhoBuffer];
                        testBuf[0] = id;
                        testBuf[3] = 0x02;
                        testBuf[4] = 1;
                        testBuf[6] = 133;
                        stream.SetFeature(testBuf);
                        Thread.Sleep(DelayMs);
                        var resp = new byte[TamanhoBuffer];
                        resp[0] = id;
                        stream.GetFeature(resp);
                        if (resp[1] == 0xA1)
                        {
                            // Working report ID found
                            _dispositivo = dev;
                            _reportId    = id;
                            UltimoErro   = null;
                            return true;
                        }
                    }
                    catch { /* try next report ID */ }
                }
            }
            finally
            {
                try { stream.Close(); } catch { }
            }

            // Probe did not yield ACK — store as fallback and report partial success
            UltimoErro = "Dispositivo encontrado mas sem resposta ACK. Verifique se o software oficial está fechado.";
        }

        // Fallback: use first candidate even without verified communication
        if (candidatos.Count > 0)
        {
            _dispositivo = candidatos[0];
            return true;
        }

        return false;
    }

    // ─── Core I/O ───────────────────────────────────────────────────────────

    private HidStream? AbrirStream()
    {
        if (_dispositivo == null) return null;
        try
        {
            return _dispositivo.Open();
        }
        catch (Exception ex)
        {
            UltimoErro = ex.Message;
            return null;
        }
    }

    public void Enviar(byte[] buf)
    {
        _lock.Wait();
        var stream = AbrirStream();
        if (stream == null) { _lock.Release(); return; }
        try
        {
            buf[0] = _reportId;
            buf[3] = 0x02;
            stream.SetFeature(buf);
        }
        catch (Exception ex) { UltimoErro = ex.Message; _dispositivo = null; }
        finally { try { stream.Close(); } catch { } _lock.Release(); }
    }

    public void Receber(ref byte[] buf)
    {
        _lock.Wait();
        var stream = AbrirStream();
        if (stream == null) { _lock.Release(); return; }
        try
        {
            buf[0] = _reportId;
            stream.GetFeature(buf);
        }
        catch (Exception ex) { UltimoErro = ex.Message; _dispositivo = null; }
        finally { try { stream.Close(); } catch { } _lock.Release(); }
    }

    public byte[] EnviarEReceber(byte[] buf)
    {
        _lock.Wait();
        var resposta = new byte[TamanhoBuffer];
        var stream   = AbrirStream();
        if (stream == null) { _lock.Release(); return resposta; }
        try
        {
            buf[0]      = _reportId;
            buf[3]      = 0x02;
            stream.SetFeature(buf);
            Thread.Sleep(DelayMs);
            resposta[0] = _reportId;
            stream.GetFeature(resposta);
            UltimoErro  = null;
        }
        catch (Exception ex) { UltimoErro = ex.Message; _dispositivo = null; }
        finally { try { stream.Close(); } catch { } _lock.Release(); }
        return resposta;
    }

    public static byte[] NovoBuffer() => new byte[TamanhoBuffer];

    public void Dispose() => _dispositivo = null;
}
