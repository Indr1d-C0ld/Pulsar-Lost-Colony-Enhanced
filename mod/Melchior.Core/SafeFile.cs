// Salvataggi personali (carriera, obiettivi) su disco, senza rischiare di perderli:
// - si scrive un file accanto e poi si sostituisce, così un arresto a metà non lascia un file tronco;
// - a ogni avvio si tiene una copia «.bak» dell'ultimo file letto senza errori;
// - un file illeggibile non viene mai sovrascritto: si mette da parte e si riparte dalla copia.
using System;
using System.IO;
using System.Text.Json;

namespace Melchior
{
    public static class SafeFile
    {
        public static void Write(string path, string text)
        {
            string tmp = path + ".tmp"; File.WriteAllText(tmp, text); File.Move(tmp, path, true);
        }

        // Restituisce null se non c'è niente da leggere. canSave è falso solo se il file c'è ma non si è potuto né leggere né mettere da parte:
        // in quel caso chi chiama non deve salvare, altrimenti cancellerebbe dati forse buoni.
        public static T Load<T>(string path, JsonSerializerOptions opt, string what, out bool canSave) where T : class
        {
            canSave = true;
            if (!File.Exists(path)) return null;
            string bak = path + ".bak";
            try
            {
                var v = Read<T>(path, opt);
                try { File.Copy(path, bak, true); } catch (Exception e) { Plugin.L.LogWarning($"{what}: copia .bak non aggiornata: {e.Message}"); }
                return v;
            }
            catch (Exception e) { Plugin.L.LogError($"{what}: {Path.GetFileName(path)} illeggibile: {e.Message}"); }
            string aside = $"{path}.illeggibile-{DateTime.Now:yyyyMMdd-HHmmss}";
            try { File.Copy(path, aside, true); Plugin.L.LogWarning($"{what}: il file è stato messo da parte in {Path.GetFileName(aside)}"); }
            catch (Exception e) { canSave = false; Plugin.L.LogError($"{what}: non si può nemmeno mettere da parte ({e.Message}). In questa sessione non si salva, per non cancellarlo."); }
            if (!File.Exists(bak)) return null;
            try { var v = Read<T>(bak, opt); Plugin.L.LogWarning($"{what}: ripreso dalla copia dell'ultimo avvio ({Path.GetFileName(bak)})."); return v; }
            catch (Exception e) { Plugin.L.LogError($"{what}: illeggibile anche la copia: {e.Message}"); return null; }
        }

        static T Read<T>(string path, JsonSerializerOptions opt) where T : class =>
            JsonSerializer.Deserialize<T>(File.ReadAllText(path), opt) ?? throw new InvalidDataException("il file è vuoto");
    }
}
