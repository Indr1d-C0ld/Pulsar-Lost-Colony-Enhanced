// Regolazioni di stazione, la rete: modifiche dei singoli comandi, stato completo dell'host, richieste fra i giocatori.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using HarmonyLib;
using UnityEngine;

namespace Melchior
{
    public static partial class Stations
    {
        // ---- rete
        // Lo stato completo di una nave («nave|comando=valore;…») lo trasmette solo l'host, che simula nucleo, danni e timer.
        // Gli altri mandano soltanto i comandi che hanno toccato («set|nave|numero|comando=valore;…»): così due regolazioni
        // contemporanee convivono e nessuno riporta indietro i valori dell'host. Nello stato l'host conferma l'ultima modifica
        // ricevuta da ciascuno («@attore=numero»): finché manca la conferma, chi l'ha fatta tiene il proprio valore.
        static readonly Dictionary<(int ship, string id), (int seq, float v, long until)> pending = new();
        static readonly Dictionary<(int ship, int actor), int> acks = new();
        static readonly HashSet<int> announced = new(); // navi trasmesse nell'ultimo giro: quando restano senza regolazioni va detto un'ultima volta
        static int editSeq, myActor = -1; static bool wasInRoom;
        const long PendingMs = 5000;

        static void Share(int ship, params string[] ids)
        {
            bool room = false, host = false; try { room = PhotonNetwork.inRoom; host = room && PhotonNetwork.isMasterClient; } catch { }
            if (!room) return;
            if (host) { Broadcast(ship); return; }
            try { PhotonNetwork.RaiseEvent(EventCode, (Il2CppSystem.Object)EncodeEdit(ship, ids), true, new RaiseEventOptions { Receivers = ReceiverGroup.Others }); }
            catch (Exception e) { Plugin.L.LogWarning("Regolazioni non inviate: " + e.Message); }
        }

        static string EncodeEdit(int ship, string[] ids)
        {
            int n = ++editSeq; long until = clock.ElapsedMilliseconds + PendingMs;
            var sb = new StringBuilder("set|").Append(ship).Append('|').Append(n).Append('|');
            foreach (var id in ids)
            {
                float v = Get(ship, id); pending[(ship, id)] = (n, v, until); // zero compreso: vuol dire «comando a riposo»
                sb.Append(id).Append('=').Append(v.ToString("0.###", CultureInfo.InvariantCulture)).Append(';');
            }
            return sb.ToString();
        }

        static IEnumerable<(string id, float v)> Pairs(string text)
        {
            foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = part.IndexOf('=');
                if (eq > 0 && float.TryParse(part.AsSpan(eq + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) yield return (part[..eq], v);
            }
        }

        // Una modifica fatta da un altro giocatore: tocca solo i comandi indicati.
        static void ApplyEdit(string msg, int sender, bool host)
        {
            var p = msg.Split('|', 4); if (p.Length < 4 || !int.TryParse(p[1], out int ship) || !int.TryParse(p[2], out int n)) return;
            foreach (var (id, v) in Pairs(p[3])) { SetLocal(ship, id, v); if (host) NoteHand(ship, id); }
            if (host) { acks[(ship, sender)] = n; nextSync = Math.Min(nextSync, clock.ElapsedMilliseconds + 250); } // conferma quasi subito
        }

        // Lo stato completo trasmesso dall'host, con sopra le nostre modifiche che non ha ancora ricevuto.
        static void ApplyState(string msg)
        {
            int bar = msg.IndexOf('|'); if (bar <= 0 || !int.TryParse(msg.AsSpan(0, bar), out int ship)) return;
            state.Remove(ship); multipliers.Remove(ship); int confirmed = 0;
            foreach (var (id, v) in Pairs(msg[(bar + 1)..]))
                if (id[0] != '@') SetLocal(ship, id, v); else if (int.TryParse(id.AsSpan(1), out int actor) && actor == myActor) confirmed = (int)v;
            long now = clock.ElapsedMilliseconds;
            foreach (var (key, e) in pending.Where(x => x.Key.ship == ship).ToArray())
                if (e.seq <= confirmed || now >= e.until) pending.Remove(key); else SetLocal(ship, key.id, e.v);
        }

        static void ForgetRoom() { state.Clear(); multipliers.Clear(); hands.Clear(); pending.Clear(); acks.Clear(); announced.Clear(); }

        static string Encode(int ship)
        {
            var sb = new StringBuilder().Append(ship).Append('|');
            if (state.TryGetValue(ship, out var d))
                foreach (var (id, v) in d) sb.Append(id).Append('=').Append(v.ToString("0.##", CultureInfo.InvariantCulture)).Append(';');
            foreach (var (key, n) in acks) if (key.ship == ship) sb.Append('@').Append(key.actor).Append('=').Append(n).Append(';');
            return sb.ToString();
        }

        static void Broadcast(int ship)
        {
            try
            {
                if (!PhotonNetwork.inRoom) return;
                PhotonNetwork.RaiseEvent(EventCode, (Il2CppSystem.Object)Encode(ship), true, new RaiseEventOptions { Receivers = ReceiverGroup.Others });
            }
            catch (Exception e) { Plugin.L.LogWarning("Regolazioni non inviate: " + e.Message); }
        }

        // Chi può chiedere che cosa: le stesse regole degli schermi (stazione propria, o capitano), controllate anche dall'host sul mittente vero.
        internal static int DeskOf(string request) => request switch { "mercato" => 1, "sonda" or "ricerca" or "indagini" => 2, "officina" or "cantiere" or "basi" or "manutenzione" or "fabbrica" => 4, "talenti" => -1, _ => 0 };
        internal static bool Allowed(string request, int cls) { int desk = DeskOf(request); return desk < 0 || !Cfg.RoleLocked || cls == 0 || cls == desk; }
        static bool MayAsk(string msg, int sender)
        {
            var parts = msg.Split('|'); if (parts.Length < 3) return false; if (DeskOf(parts[1]) < 0) return true;
            try { var all = PLServer.Instance.AllPlayers; for (int i = 0; i < all.Count; i++) { var p = all[i]; if (p != null && !p.IsBot && p.GetPhotonPlayer()?.ID == sender) return Allowed(parts[1], p.GetClassID()); } } catch { }
            return false;
        }
        public static void Receive(string msg, int sender)
        {
            if (msg.StartsWith("msg|"))
            {
                string text = msg[4..].Trim(); if (text.Length == 0) return;
                AddJournal("Server: " + text); ShowNotice("MESSAGGIO DAL SERVER", text);
                Plugin.L.LogInfo("[server] " + text); Panels.RefreshAll(); return;
            }
            if (msg.StartsWith("ciao|")) { Handshake.Receive(msg, sender); return; }
            if ((msg.StartsWith("board|") || msg.StartsWith("news|") || msg.StartsWith("gal|") || msg.StartsWith("enc|") || msg.StartsWith("scudi|")) && PhotonNetwork.masterClient?.ID != sender) return;
            if (msg.StartsWith("req|") && PhotonNetwork.isMasterClient && !MayAsk(msg, sender)) { Plugin.L.LogInfo($"[stazioni] richiesta di {sender} rifiutata, non è la sua stazione: {msg}"); return; }
            if (msg.StartsWith("req|officina|")) { Loot.OnRequest(msg); return; }
            if (msg.StartsWith("req|bacheca|")) { Contracts.OnRequest(msg); return; }
            if (msg.StartsWith("board|")) { Contracts.Receive(msg); return; }
            if (msg.StartsWith("news|")) { News.Receive(msg); return; }
            if (msg.StartsWith("scudi|")) { ShieldPoints.Receive(msg); return; }
            if (msg.StartsWith("gal|")) { GalaxyView.Receive(msg); return; }
            if (msg.StartsWith("enc|")) { Encounters.Receive(msg); return; }
            if (msg.StartsWith("req|incontro|")) { Encounters.OnRequest(msg); return; }
            if (msg.StartsWith("req|cantiere|")) { Shipyard.OnRequest(msg); return; }
            if (msg.StartsWith("req|chiamata|")) { Hail.OnRequest(msg); return; }
            if (msg.StartsWith("req|sonda|")) { Probes.OnRequest(msg); return; }
            if (msg.StartsWith("req|basi|")) { Bases.OnRequest(msg); return; }
            if (msg.StartsWith("req|mercato|")) { Market.OnRequest(msg); return; }
            if (msg.StartsWith("req|ricerca|")) { Research.OnRequest(msg); return; }
            if (msg.StartsWith("req|indagini|")) { Mysteries.OnRequest(msg); return; }
            if (msg.StartsWith("req|passeggeri|")) { Passengers.OnRequest(msg); return; }
            if (msg.StartsWith("req|equipaggio|")) { CrewMind.OnRequest(msg); return; }
            if (msg.StartsWith("req|manutenzione|")) { Wear.OnRequest(msg); return; }
            if (msg.StartsWith("req|fabbrica|")) { Fabrication.OnRequest(msg); return; }
            if (msg.StartsWith("req|abbordaggio|")) { Boarding.OnRequest(msg); return; }
            if (msg.StartsWith("req|talenti|")) { Talents.OnRequest(msg); return; }
            if (msg.StartsWith("req|allarme|")) { if (PhotonNetwork.isMasterClient && int.TryParse(msg[12..], out int al)) SetAlert(al); return; }
            if (msg.StartsWith("note|"))
            {
                var np = msg.Split('|', 3); if (np.Length == 3) ShowNotice(np[1], np[2]); return;
            }
            if (msg.StartsWith("log|"))
            {
                var lp = msg.Split('|', 3); var me = MyShip;
                if (lp.Length == 3 && me != null && int.TryParse(lp[1], out int ls) && ls == me.ShipID) { AddJournal(lp[2]); Panels.RefreshAll(); }
                return;
            }
            bool host = PhotonNetwork.isMasterClient;
            if (msg.StartsWith("set|")) { ApplyEdit(msg, sender, host); Panels.RefreshAll(); return; }
            if (host || PhotonNetwork.masterClient?.ID != sender) return; // lo stato completo vale solo se viene dall'host
            myActor = PhotonNetwork.player.ID; ApplyState(msg); Panels.RefreshAll();
        }
    }

    [HarmonyPatch(typeof(NetworkingPeer), nameof(NetworkingPeer.OnEvent))]
    static class StationsNet
    {
        static void Prefix(ExitGames.Client.Photon.EventData photonEvent)
        {
            if (photonEvent.Code != Stations.EventCode) return;
            try
            {
                var data = photonEvent[245]; // 245 = contenuto dell'evento
                var from = photonEvent[254]; // 254 = numero dell'attore che lo ha mandato (int)
                int sender = from == null ? -1 : System.Runtime.InteropServices.Marshal.ReadInt32(Il2CppInterop.Runtime.IL2CPP.il2cpp_object_unbox(from.Pointer));
                string text = Text(data); if (text != null) Stations.Receive(text, sender);
            }
            catch (Exception e) { Plugin.L.LogWarning("Regolazioni ricevute non valide: " + e.Message); }
        }

        // Il testo di un messaggio, o null se è un altro tipo di dato (letto come stringa sarebbe memoria a caso). Si guarda la classe nativa:
        // TryCast<Il2CppSystem.String> qui dà sempre errore, e nella 0.6.1 faceva scartare tutti i messaggi degli altri giocatori.
        internal static string Text(Il2CppSystem.Object data)
        {
            if (data == null) return null;
            var type = Il2CppInterop.Runtime.IL2CPP.il2cpp_object_get_class(data.Pointer);
            return type == Il2CppInterop.Runtime.Il2CppClassPointerStore<string>.NativeClassPtr ? Il2CppInterop.Runtime.IL2CPP.Il2CppStringToManaged(data.Pointer) : null;
        }

        // Prova all'avvio: fuori dal gioco questo passaggio non si può collaudare, e senza di esso la partita insieme non funziona.
        internal static void SelfTest()
        {
            bool ok = false; string why = "";
            try
            {
                const string sample = "stazioni|7|prova=1;àè";
                ok = Text((Il2CppSystem.Object)sample) == sample && Text(new Il2CppSystem.Object(Il2CppInterop.Runtime.IL2CPP.il2cpp_object_new(Il2CppInterop.Runtime.Il2CppClassPointerStore<Il2CppSystem.Object>.NativeClassPtr))) == null;
            }
            catch (Exception e) { why = ": " + e.Message; }
            if (ok) Plugin.L.LogInfo("Messaggi fra giocatori: lettura verificata."); else Plugin.L.LogError("Messaggi fra giocatori: la lettura NON funziona, la partita insieme non sarà sincronizzata" + why);
        }
    }
}
