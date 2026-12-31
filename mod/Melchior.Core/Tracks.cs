// Strumenti di misura della console di sviluppo: quanto costa ogni sistema del mod, e che cosa ha fatto un personaggio prima di cadere dalla nave.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;

namespace Melchior
{
    public static class Timing // tempi | tempi on | tempi off
    {
        public static bool On; static readonly Dictionary<string, long> spent = new(); static int firstFrame; static float firstTime;
        internal static void Add(string name, long ticks) => spent[name] = spent.TryGetValue(name, out var n) ? n + ticks : ticks;
        public static string Command(string[] a)
        {
            if (a.Length > 1) { On = a[1] == "on"; spent.Clear(); firstFrame = Time.frameCount; firstTime = Time.realtimeSinceStartup; return "misura dei tempi " + (On ? "accesa" : "spenta"); }
            int frames = Math.Max(1, Time.frameCount - firstFrame); float secs = Time.realtimeSinceStartup - firstTime; double ms(long t) => t * 1000.0 / Stopwatch.Frequency / frames;
            return $"{frames / Math.Max(0.01f, secs):0.0} fotogrammi al secondo, {secs * 1000 / frames:0.0} ms l'uno, di cui {ms(spent.Values.Sum()):0.00} del mod (senza gli agganci)" + string.Concat(spent.OrderByDescending(x => x.Value).Take(12).Select(x => $"\n      {ms(x.Value),8:0.00} ms  {x.Key}"));
        }
    }

    public static class Tracks // armi cadute | armi rallenta <ms>
    {
        public static bool On; public static int Slow;
        const int Keep = 24; static readonly Dictionary<IntPtr, Queue<string>> last = new(); static readonly Dictionary<IntPtr, Vector3> before = new();
        internal static void Tick()
        {
            if (Slow > 0) System.Threading.Thread.Sleep(Slow);
            if (!On) return; var all = PLGameStatic.Instance?.AllPawns; if (all == null) return;
            for (int i = 0; i < all.Count; i++)
            {
                try
                {
                    var p = all[i]; if (p == null || p.IsDead) continue; if (!last.TryGetValue(p.Pointer, out var q)) last[p.Pointer] = q = new();
                    var v = p.transform.position; var c = p.MyController; var cc = p.GetComponent<CharacterController>(); before.TryGetValue(p.Pointer, out var old); before[p.Pointer] = v;
                    string under = Under(v, 1);
                    q.Enqueue($"f{Time.frameCount} dt {Time.deltaTime:0.000} ({v.x:0.00} {v.y:0.00} {v.z:0.00}) passo ({v.x - old.x:0.00} {v.y - old.y:0.00} {v.z - old.z:0.00}) yVel {c?.yVel:0.00} in aria {p.GetTimeOffGround():0.00} cc {(cc == null ? "no" : cc.enabled ? "sì" : "spento")} terra {cc?.isGrounded} interno {Boarding.HubName(p.GetPlayer()?.SubHubID ?? 0)} sotto {under}");
                    while (q.Count > Keep) q.Dequeue();
                }
                catch { }
            }
        }
        // I pavimenti sotto un punto, dal più vicino, con il loro strato: chi cade ne ha uno sotto i piedi oppure no?
        static string Under(Vector3 v, int max)
        {
            var hits = Physics.RaycastAll(v + Vector3.up * 1f, Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore); if (hits == null) return "?";
            var l = new List<(float d, string n)>(); for (int i = 0; i < hits.Length; i++) { var c = hits[i].collider; if (c == null || c.TryCast<CharacterController>() != null || c.GetComponentInParent<PLPawn>() != null) continue; l.Add((hits[i].distance - 1f, $"{c.name}[{c.gameObject.layer}] a {hits[i].distance - 1f:0.00}")); }
            return l.Count == 0 ? "niente" : string.Join(", ", l.OrderBy(x => x.d).Take(max).Select(x => x.n));
        }
        // Mappa del pavimento attorno al punto d'arrivo del teletrasporto di ogni nave (armi pavimento)
        public static string Floors()
        {
            var sb = new System.Text.StringBuilder(); var all = PLTeleportationLocationInstance.AllTLIs;
            for (int i = 0; i < all.Count; i++)
            {
                var t = all[i]; if (t?.MyShipInfo == null) continue; var list = t.AllTTIs; sb.Append($"\n      nave {t.MyShipInfo.ShipID} {(string)t.MyShipInfo.ShipName}: ");
                for (int k = 0; list != null && k < list.Count; k++) { var tt = list[k]; if (tt == null) continue; var v = tt.transform.position; sb.Append($"\n        arrivo {k} {(string)tt.TeleporterTargetName} ({v.x:0.00} {v.y:0.00} {v.z:0.00}) strato gente {(PLGameStatic.Instance.AllPawns.Count > 0 ? PLGameStatic.Instance.AllPawns[0].gameObject.layer : -1)}: {Under(v, 5)}"); }
            }
            return sb.ToString();
        }
        internal static void Fell(PLPawn p)
        {
            if (!On || !last.Remove(p.Pointer, out var q)) return; bool mine = false; try { mine = p.photonView.isMine; } catch { }
            Plugin.L.LogInfo($"[cadute] {(string)p.GetPlayer()?.GetPlayerName() ?? "?"} (bot {p.GetPlayer()?.IsBot}, mosso da qui {mine}):" + string.Concat(q.Select(x => "\n      " + x)));
        }
    }
}
