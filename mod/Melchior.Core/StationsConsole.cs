// La console operativa delle stazioni (F8 o comando «con») e il blocco dei comandi di gioco mentre una nostra finestra è aperta.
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
    // Console operativa: F8 (o comando di console "con"). Si usa col mouse.
    public static class StationConsole
    {
        public static bool Show; public static int Tab = 4;
        static GUIStyle btn, btnOn; static Texture2D texBtn, texOn, texBar, texBarNeg, texTrack;

        static Texture2D Flat(Color c) { var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave }; t.SetPixel(0, 0, c); t.Apply(); return t; }

        static void Init()
        {
            texBtn = Flat(new Color(0.16f, 0.19f, 0.27f, 1f)); texOn = Flat(new Color(0.95f, 0.65f, 0.35f, 1f));
            texBar = Flat(new Color(0.62f, 0.71f, 1f, 1f)); texBarNeg = Flat(new Color(0.77f, 0.54f, 0.98f, 1f)); texTrack = Flat(new Color(1f, 1f, 1f, 0.08f));
            btn = new GUIStyle(MelchiorHud.Small) { alignment = TextAnchor.MiddleCenter, fontSize = 13 };
            btn.normal.background = btn.hover.background = btn.active.background = texBtn; btn.normal.textColor = btn.hover.textColor = btn.active.textColor = Color.white;
            btnOn = new GUIStyle(btn); btnOn.normal.background = btnOn.hover.background = btnOn.active.background = texOn;
            btnOn.normal.textColor = btnOn.hover.textColor = btnOn.active.textColor = new Color(0.05f, 0.06f, 0.08f);
        }

        static PLUIScreen panel;

        // Aperta dal pulsante di un pannello di stazione: resta legata a quel pannello.
        public static void OpenAt(int station, PLUIScreen screen) { Tab = station; panel = screen; Show = true; }
        public static void Close() { Show = false; panel = null; }

        public static void Tick()
        {
            if (!Show) return;
            try
            {
                if (panel == null) { if (!Plugin.DevConsoleOn.Value) Close(); return; } // senza pannello solo in collaudo
                var pawn = PLNetworkManager.Instance?.MyLocalPawn;
                if (pawn == null || Vector3.Distance(pawn.transform.position, panel.transform.position) > Stations.Cfg.PanelMaxDistance) Close();
            }
            catch { Close(); }
        }

        static string Pct(float f) => (f >= 1 ? "+" : "") + ((f - 1) * 100).ToString("0") + "%";

        public static void Draw()
        {
            if (!Show) return;
            if (btn == null) Init();
            try { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; } catch { }
            var ship = Stations.MyShip;
            float w = 1060, h = 660, x = (Screen.width - w) / 2, y = (Screen.height - h) / 2;
            GUI.Box(new Rect(x, y, w, h), "", MelchiorHud.Box);
            GUI.Label(new Rect(x + 24, y + 12, 700, 30), $"<color=#F2A65A>CONSOLE OPERATIVA</color>   {(ship == null ? "nessuna nave" : (string)ship.ShipName)}", MelchiorHud.Title);
            if (GUI.Button(new Rect(x + w - 110, y + 14, 86, 26), "Chiudi", btn)) { Close(); return; }
            if (ship == null) { GUI.Label(new Rect(x + 24, y + 70, 600, 30), "Sali a bordo di una nave per usare la console.", MelchiorHud.Body); return; }
            int id = ship.ShipID;

            // La stazione è quella del pannello da cui si è aperta la console: nessun cambio di scheda.
            string[] tabs = Stations.Cfg.StationNames;
            GUI.Button(new Rect(x + 24, y + 54, 220, 30), "Stazione: " + tabs[Math.Clamp(Tab, 0, tabs.Length - 1)], btnOn);

            bool can = Stations.CanEdit(Tab);
            float cy = y + 100;
            if (Tab == 0)
            {
                GUI.Label(new Rect(x + 24, cy, 640, 22), "<color=#8b90a0>Assetti di bordo: regolano tutte le stazioni in un colpo e impostano lo stato d'allarme.</color>", MelchiorHud.Small);
                cy += 30;
                foreach (var p in Stations.Cfg.Presets)
                {
                    if (GUI.Button(new Rect(x + 24, cy, 190, 34), p.Name, btn) && can) Stations.ApplyPreset(id, p);
                    GUI.Label(new Rect(x + 226, cy + 8, 440, 22), "<color=#8b90a0>" + p.Help + "</color>", MelchiorHud.Small);
                    cy += 42;
                }
            }
            else
            {
                foreach (var c in Stations.Cfg.Controls.Where(c => c.Station == Tab))
                {
                    float v = Stations.Get(id, c.Id);
                    GUI.Label(new Rect(x + 24, cy, 420, 24), c.Label, MelchiorHud.Body);
                    GUI.Label(new Rect(x + 24, cy + 22, 640, 20), "<color=#8b90a0>" + c.Help + "</color>", MelchiorHud.Small);
                    // barra
                    float bx = x + 70, bw = 430, by = cy + 48; GUI.DrawTexture(new Rect(bx, by, bw, 14), texTrack);
                    float zero = bx + bw * (0 - c.Min) / (c.Max - c.Min), pos = bx + bw * (v - c.Min) / (c.Max - c.Min);
                    if (v > 0) GUI.DrawTexture(new Rect(zero, by, pos - zero, 14), texBar); else if (v < 0) GUI.DrawTexture(new Rect(pos, by, zero - pos, 14), texBarNeg);
                    if (GUI.Button(new Rect(x + 24, by - 6, 38, 26), "-", btn) && can) Stations.Set(id, c.Id, v - c.Step);
                    if (GUI.Button(new Rect(bx + bw + 8, by - 6, 38, 26), "+", btn) && can) Stations.Set(id, c.Id, v + c.Step);
                    if (GUI.Button(new Rect(bx + bw + 52, by - 6, 52, 26), "zero", btn) && can) Stations.Set(id, c.Id, 0);
                    GUI.Label(new Rect(bx + bw + 112, by - 4, 60, 22), v.ToString("+0;-0;0"), MelchiorHud.Body);
                    // effetto corrente del solo comando
                    var parts = c.Effects.Select(e => { float f = 1f + e.Percent / 100f * (v / 100f); string n = Stations.Cfg.StatNames.TryGetValue(e.Stat, out var nn) ? nn : e.Stat;
                        return Math.Abs(v) < 0.001f ? $"<color=#8b90a0>{n} {(e.Percent > 0 ? "(+)" : "(-)")}</color>" : $"<color={(f >= 1 ? "#7CD992" : "#FF8A7A")}>{n} {Pct(f)}</color>"; });
                    GUI.Label(new Rect(x + 24, by + 22, 660, 20), string.Join("   ", parts), MelchiorHud.Small);
                    cy += 104;
                }
            }
            if (!can) GUI.Label(new Rect(x + 24, y + h - 34, 640, 22), "<color=#FF8A7A>Questa stazione non è la tua: solo il suo ufficiale o il capitano possono regolarla.</color>", MelchiorHud.Small);

            // telemetria
            float tx = x + 720; var st = ship.MyStats;
            GUI.Label(new Rect(tx, y + 96, 320, 24), "<color=#9db4ff>TELEMETRIA</color>", MelchiorHud.Body);
            if (st != null)
            {
                var mult = Stations.Multipliers(id); float ty = y + 126;
                foreach (var (stat, name) in Stations.Cfg.StatNames)
                {
                    var acc = Rarity.Accessor(stat); if (acc.get == null) continue;
                    string d = mult.TryGetValue(stat, out var f) && Math.Abs(f - 1) > 0.001f ? $"  <color={(f >= 1 ? "#7CD992" : "#FF8A7A")}>{Pct(f)}</color>" : "";
                    GUI.Label(new Rect(tx, ty, 200, 20), "<color=#8b90a0>" + name + "</color>", MelchiorHud.Small);
                    GUI.Label(new Rect(tx + 196, ty, 130, 20), acc.get(st).ToString("0.##") + d, MelchiorHud.Small);
                    ty += 22;
                }
                GUI.Label(new Rect(tx, ty + 8, 320, 20), $"<color=#8b90a0>Stato d'allarme</color>  {ship.m_AlertLevel}    <color=#8b90a0>Classe</color>  {Stations.MyClass}", MelchiorHud.Small);
            }
        }
    }

    // Con una nostra finestra aperta il gioco deve comportarsi come con un menu aperto: niente visuale col mouse.
    [HarmonyPatch]
    static class OverlayBlocksInput
    {
        public static bool Open => StationConsole.Show || MelchiorHud.ShowPanel || ServicePanel.Show;
        static IEnumerable<System.Reflection.MethodBase> TargetMethods() =>
            typeof(PLNetworkManager).GetMethods().Where(m => m.Name is "IsActiveMenuOpen" or "IsActiveMenuOpenNow");
        static void Postfix(ref bool __result) { if (Open) __result = true; }
    }

    [HarmonyPatch(typeof(PLMouseLook), "Update")]
    static class OverlayBlocksLook
    {
        static bool Prefix() => !OverlayBlocksInput.Open;
    }
}
