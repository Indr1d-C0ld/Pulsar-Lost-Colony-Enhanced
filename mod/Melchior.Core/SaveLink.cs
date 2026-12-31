// La cronaca della galassia segue il salvataggio del gioco. Crediti, nave e salti stanno nel file di PULSAR; merci, basi e trame stanno
// sul relay: ricaricando un salvataggio i primi tornavano indietro e le seconde no, e si potevano raddoppiare. Ora a ogni salvataggio del
// gioco si mette da parte la cronaca di quel momento (BepInEx/config/melchior.cronache), e quando lo si ricarica si riparte da quella.
// Un salvataggio fatto prima di questa versione non ha la sua copia: in quel caso vale, come prima, la cronaca del relay.
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using HarmonyLib;

namespace Melchior
{
    public static class SaveLink
    {
        public class Snapshot { public string file = ""; public int seed; public long at; public SagaState state; }
        static readonly JsonSerializerOptions json = new() { IncludeFields = true, PropertyNameCaseInsensitive = true };
        const int Kept = 60;
        internal static string Dir = ""; static string loaded = "";

        static string Name(string file) => Path.GetFileName((file ?? "").Replace('\\', '/')).ToLowerInvariant();
        static string PathOf(string name) => Path.Combine(Dir, Stable.Hash(name).ToString("X8") + ".json");

        public static void Loaded(string file) { loaded = Name(file); Plugin.L.LogInfo($"[cronaca] caricato il salvataggio «{loaded}»"); }
        public static void NewGame() => loaded = "";

        public static void Saved(string file, int seed, SagaState st)
        {
            try
            {
                string name = Name(file); if (name.Length == 0 || Dir.Length == 0) return; Directory.CreateDirectory(Dir);
                st.lastPlayed = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                SafeFile.Write(PathOf(name), JsonSerializer.Serialize(new Snapshot { file = name, seed = seed, at = st.lastPlayed, state = st }, json)); loaded = name;
                foreach (var old in new DirectoryInfo(Dir).GetFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc).Skip(Kept)) old.Delete();
            }
            catch (Exception e) { Plugin.L.LogWarning("Cronaca del salvataggio non scritta: " + e.Message); }
        }

        // La cronaca del salvataggio appena caricato, se quella del relay è andata oltre; altrimenti null. Vale una volta per caricamento.
        public static SagaState Take(int seed, long relayPlayed)
        {
            string name = loaded; loaded = ""; if (name.Length == 0) return null;
            try
            {
                string p = PathOf(name); if (!File.Exists(p)) return null;
                var s = JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(p), json);
                return s?.state != null && s.file == name && s.seed == seed && s.at < relayPlayed ? s.state : null;
            }
            catch (Exception e) { Plugin.L.LogWarning("Cronaca del salvataggio non letta, vale quella del relay: " + e.Message); return null; }
        }
    }

    [HarmonyPatch(typeof(PLSaveGameIO), nameof(PLSaveGameIO.SaveToFile))]
    static class OnGameSaved
    {
        static void Postfix(string inFileName) { try { if (Saga.Loaded && PhotonNetwork.isMasterClient) SaveLink.Saved(inFileName, (int)PLServer.Instance.GalaxySeed, Saga.State); } catch (Exception e) { Plugin.L.LogWarning("Salvataggio: " + e.Message); } }
    }
    [HarmonyPatch(typeof(PLSaveGameIO), nameof(PLSaveGameIO.LoadFromFile))]
    static class OnGameLoaded
    {
        static void Postfix(string inFileName, bool loadGalaxy, bool __result) { if (__result && loadGalaxy) SaveLink.Loaded(inFileName); }
    }
    [HarmonyPatch(typeof(PLSaveGameIO), nameof(PLSaveGameIO.OnNewGameStarted))]
    static class OnNewGame { static void Prefix() { Plugin.L.LogInfo("[cronaca] nuova partita"); SaveLink.NewGame(); } }
}
