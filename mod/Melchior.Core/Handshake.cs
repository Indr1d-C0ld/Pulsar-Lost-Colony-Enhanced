// Tutti a bordo devono avere la stessa versione del mod e la stessa configurazione di rarità e stazioni: con dati diversi lo stesso
// pezzo mostra affissi diversi e i comandi non tornano. Ogni client si presenta all'host («ciao|versione|configurazione»), che confronta
// e avvisa l'equipaggio; chi, finito di caricare e scelto il ruolo,
// non si presenta entro un minuto ha il gioco senza mod, o un mod vecchio.
// Gli incontri dei file JSON NON entrano nel confronto, di proposito: li sceglie, li calcola e li risolve solo chi guida la partita, e gli
// altri ricevono titolo, testo e scelte già pronti (EncView). Chi ha incontri diversi, o non ne ha, gioca con quelli dell'host senza che
// nulla si sfasi: segnalarlo come «configurazione diversa» sarebbe un falso allarme.
using System;
using System.Collections.Generic;
using System.Text.Json;
using UnityEngine;

namespace Melchior
{
    public static class Handshake
    {
        static readonly Dictionary<int, float> seen = new(); static readonly HashSet<int> judged = new(); static float next; static int greeted = -1;
        static string config; static readonly JsonSerializerOptions json = new() { IncludeFields = true };
        public static string Config => config ??= Stable.Hash(JsonSerializer.Serialize(Rarity.Cfg, json) + JsonSerializer.Serialize(Stations.Cfg, json)).ToString("X8");

        // Che cosa non torna rispetto a chi guida la partita; vuoto se è tutto uguale.
        public static string Compare(string version, string cfg) =>
            version != Plugin.Version ? $"usa la versione {version} del mod, qui c'è la {Plugin.Version}" : cfg != Config ? "ha una configurazione diversa di rarità o stazioni" : "";

        public static void Tick()
        {
            if (Time.time < next) return; next = Time.time + 5f;
            if (!PhotonNetwork.inRoom || PhotonNetwork.player == null) { seen.Clear(); judged.Clear(); greeted = -1; return; }
            if (!PhotonNetwork.isMasterClient)
            {
                int host = PhotonNetwork.masterClient?.ID ?? -1; if (host < 0 || host == greeted) return; greeted = host;
                PhotonNetwork.RaiseEvent(Stations.EventCode, (Il2CppSystem.Object)$"ciao|{Plugin.Version}|{Config}", true, new RaiseEventOptions { Receivers = ReceiverGroup.MasterClient }); return;
            }
            foreach (var p in PhotonNetwork.otherPlayers)
            {
                if (p == null || judged.Contains(p.ID) || !Playing(p.ID)) continue; // chi sta ancora caricando non può rispondere
                if (!seen.TryGetValue(p.ID, out float t)) seen[p.ID] = Time.time;
                else if (Time.time - t > 60f) Judge(p.ID, "non ha questo mod, o ne ha una versione vecchia");
            }
        }
        static bool Playing(int actor)
        {
            var all = PLServer.Instance?.AllPlayers; if (all == null) return false;
            for (int i = 0; i < all.Count; i++) { var p = all[i]; if (p != null && !p.IsBot && p.GetPhotonPlayer()?.ID == actor) return p.GetClassID() >= 0; }
            return false;
        }
        public static void Receive(string msg, int sender)
        {
            if (!PhotonNetwork.isMasterClient) return;
            var p = msg.Split('|'); if (p.Length < 3) return;
            judged.Remove(sender); Judge(sender, Compare(p[1], p[2]));
        }
        static void Judge(int actor, string why)
        {
            if (!judged.Add(actor)) return;
            string who = "Un giocatore"; foreach (var p in PhotonNetwork.otherPlayers) if (p != null && p.ID == actor && !string.IsNullOrWhiteSpace(p.NickName)) who = p.NickName;
            Plugin.L.LogInfo($"[versioni] {who} (attore {actor}): {(why.Length == 0 ? "stessa versione e configurazione" : why)}");
            if (why.Length > 0) Stations.Announce("VERSIONI DIVERSE", $"{who} {why}. Stazioni e componenti possono risultare diversi: conviene che tutti installino lo stesso pacchetto.");
        }
    }
}
