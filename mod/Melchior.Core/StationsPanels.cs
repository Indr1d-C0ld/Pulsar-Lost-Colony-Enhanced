// Gli schermi delle stazioni: la pagina, i mattoni con cui si disegnano le schede, apertura e aggiornamento.
// Le schede sono in StationsPanelsDesks (procedure), …Ship (sistemi e ingaggio), …Science, …Logistics, …Command; i clic in …Clicks.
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
    // Pagina "REGOLAZIONI" disegnata dentro gli schermi fisici delle stazioni, con l'interfaccia nativa del gioco
    // (pannelli, etichette e pulsanti di PLUIScreen). Si apre dal pulsante REG nella barra del titolo dello schermo.
    // Pagina delle stazioni disegnata dentro gli schermi fisici, con un'impaginazione a griglia in stile LCARS:
    // riquadri piatti, colonne a larghezza fissa (il testo si restringe per starci), barre grafiche vere.
    sealed class PanelPage
    {
        public PLUIScreen Screen; public int Station; public UISprite Page; public bool Open;
        public UILabel Note; public GameObject OpenButton; public readonly List<GameObject> Hidden = new();
        public readonly List<(string name, GameObject go)> Tabs = new(); public int Tab;
        public readonly List<(UITexture box, UILabel label)> TabButtons = new();
        // aggiornano i contenuti: (nave, adesso). Ognuno ricorda la scheda in cui è nato: si ridisegna solo quella aperta.
        public sealed class UpdaterList
        {
            readonly List<(int tab, Action<int, long> run)> items = new(); public int Tab = -1; // -1: parti sempre visibili
            public void Add(Action<int, long> run) => items.Add((Tab, run));
            public void Run(int tab, int ship, long now) { foreach (var (t, run) in items) if (t < 0 || t == tab) run(ship, now); }
        }
        public readonly UpdaterList Updaters = new();
        public string Message = ""; public long MessageUntil;
        // stato delle procedure manuali
        public string VentOrder = ""; public int VentPos; public long VentDeadline;
        public string DecSecret = "", DecInput = ""; public readonly List<string> DecTries = new();
        public long ChargeStart = -1;
        public long RouteAxisStart; public int RouteAxis = -1; public bool RouteShown; public readonly float[] RouteErr = new float[3];
        public int CodexIdx, BaseKind, MystPage; public string CodexCat = "Fazioni";
        public int WorkSel = -1, WorkPage; public string WorkArmed = ""; public long WorkArmedUntil; public readonly List<int> WorkRows = new();
    }

    static partial class Panels
    {
        public const string Prefix = "Mel|";
        static readonly Dictionary<IntPtr, PanelPage> pages = new(); public static int Skipped, Released;
        public static int Count => pages.Count;
        static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        static readonly System.Random rng = new();
        static long nextRefresh;
        const string Grey = "[8b90a0]", Good = "[7CD992]", Bad = "[FF8A7A]", Amber = "[F2A65A]", Blue = "[9db4ff]", End = "[-]";
        const UIWidget.Pivot TL = UIWidget.Pivot.TopLeft;
        static readonly Color cBg = new Color(0.03f, 0.04f, 0.06f, 1f), cPanel = new Color(0.11f, 0.13f, 0.20f, 1f), cTrack = new Color(0.17f, 0.20f, 0.29f, 1f),
            cInk = new Color(0.04f, 0.05f, 0.07f, 1f), cGrey = new Color(0.55f, 0.57f, 0.63f, 1f), cWhite = new Color(0.93f, 0.92f, 0.88f, 1f),
            cGood = new Color(0.49f, 0.85f, 0.57f, 1f), cWarn = new Color(0.95f, 0.65f, 0.35f, 1f), cBad = new Color(1f, 0.45f, 0.40f, 1f), cBlue = new Color(0.62f, 0.71f, 1f, 1f);
        // colore d'accento per stazione: Capitano, Pilota, Scienza, Armi, Ingegneria
        static readonly Color[] Accent = { new Color(0.95f, 0.65f, 0.35f, 1f), new Color(0.62f, 0.71f, 1f, 1f), new Color(0.37f, 0.88f, 0.84f, 1f), new Color(1f, 0.50f, 0.45f, 1f), new Color(1f, 0.84f, 0.37f, 1f) };
        // secondo colore LCARS per stazione: lilla, verde acqua, viola, arancio, rosso arancio
        static readonly Color[] Second = { new Color(0.78f, 0.62f, 0.95f, 1f), new Color(0.45f, 0.86f, 0.92f, 1f), new Color(0.68f, 0.60f, 1f, 1f), new Color(1f, 0.70f, 0.40f, 1f), new Color(1f, 0.58f, 0.32f, 1f) };
        static Color Dim(Color c, float k, float a = 1f) => new Color(c.r * k, c.g * k, c.b * k, a);
        static readonly string[] Greek = { "ALFA", "BETA", "GAMMA", "DELTA" };
        static readonly string[] Doctrines = { "PRECISA", "RAPIDA", "CONTINUA" };
        static readonly string[] Aims = { "MISTO", "SCUDI", "SCAFO" };
        static readonly string[] Orders = { "BATTAGLIA", "DANNI", "REGIME", "SILENZIO" };

        // I figli diretti dello schermo hanno l'origine al centro di un quadrato 512x512.
        static Vector3 TopLeft(float x, float y) => new Vector3(x - 256f, y + 256f, 0f);
        static Vector3 V(float x, float y) => new Vector3(x, y, 0f);

        // ---- costruttore di elementi: ogni scheda si disegna con questi mattoni, su una griglia comune
        sealed class Kit
        {
            public PLUIScreen sc; public PanelPage pg; public Transform t; public Color accent, second;
            public const float L = 16f, W = 472f; // margine sinistro e larghezza utile
            public float ox, oy;                  // origine (serve per gli elementi figli diretti dello schermo)

            public UITexture Box(float x, float y, float w, float h, Color c) => sc.CreateBox(V(x + ox, y + oy), new Vector2(w, h), c, t, TL);

            // Testo in una colonna di larghezza fissa: se è più lungo si restringe, non esce mai dalla colonna.
            public UILabel Text(float x, float y, float w, string s, int size, Color c, NGUIText.Alignment al = NGUIText.Alignment.Left)
            {
                var l = sc.CreateLabel(s, V(x + ox, y + oy), size, c, t, TL);
                // le etichette del gioco hanno una scala propria: la colonna va espressa nelle loro unità
                float sx = Math.Max(0.01f, l.transform.localScale.x), sy = Math.Max(0.01f, l.transform.localScale.y);
                Look.Apply(l);
                l.overflowMethod = UILabel.Overflow.ShrinkContent; l.multiLine = false; l.alignment = al;
                l.width = (int)(w / sx); l.height = (int)((size + 8) / sy);
                return l;
            }

            // Pulsante piatto: riquadro pieno con la scritta centrata.
            public (UITexture box, UILabel label) Button(string name, float x, float y, float w, float h, string text, Color fill, Color ink, int size = 12)
            {
                var b = Box(x, y, w, h, fill); b.gameObject.name = Prefix + name; sc.AllButtons.Add(b);
                if (h >= 20f && w >= 44f) Look.Sliced(b, Look.Pill, Math.Min(11f, h / 2f)); else Look.Sliced(b, Look.Round, Math.Min(7f, Math.Min(w, h) / 2f));
                // cornice luminosa, figlia del pulsante (si nasconde con lui)
                var fr = sc.CreateBox(V(0f, 0f), new Vector2(w, h), new Color(accent.r, accent.g, accent.b, 0.45f), b.transform, TL); Look.Sliced(fr, Look.Frame, Math.Min(7f, Math.Min(w, h) / 2f));
                var l = Text(x + 4f, y - (h - size - 6f) / 2f, w - 8f, text, size, ink, NGUIText.Alignment.Center);
                return (b, l);
            }

            public void Rule(float y) { var r = Box(L, y, W, 1f, Dim(accent, 0.55f, 0.7f)); Look.Simple(r, Look.Fade); }

            // Titolo di sezione con tacca colorata e riga d'aiuto.
            public void Section(float y, string title, string help)
            {
                var n = Box(L, y - 2f, 5f, 16f, accent); Look.Sliced(n, Look.Small, 2f);
                var n2 = Box(L + 7f, y - 2f, 2f, 16f, second); Look.Sliced(n2, Look.Small, 1f);
                Text(L + 14f, y, W - 14f, title.ToUpperInvariant(), 13, cWhite);
                if (help.Length > 0) Text(L + 14f, y - 19f, W - 14f, help, 10, cGrey);
            }

            // Barra di livello 0..1.
            public Action<float, Color> Meter(float x, float y, float w, float h)
            {
                var tr = Box(x, y, w, h, cTrack); Look.Sliced(tr, Look.Small, Math.Min(3f, h / 2f)); var fill = Box(x, y, 2f, h, accent); Look.Tiled(fill, Look.Seg);
                // una frazione negativa nasconde anche la traccia (righe vuote delle liste)
                return (frac, col) => { bool show = frac >= 0f; if (tr.gameObject.activeSelf != show) tr.gameObject.SetActive(show); frac = Math.Clamp(frac, 0f, 1f); bool on = frac > 0.004f; if (fill.gameObject.activeSelf != on) fill.gameObject.SetActive(on); if (on) { fill.width = Math.Max(2, (int)(w * frac)); fill.color = col; } };
            }

            // Barra a due versi attorno allo zero (per comandi da min a max).
            public Action<float, float, float, Color> Bipolar(float x, float y, float w, float h)
            {
                var tr = Box(x, y, w, h, cTrack); Look.Sliced(tr, Look.Small, Math.Min(3f, h / 2f)); var fill = Box(x, y, 2f, h, accent); Look.Tiled(fill, Look.Seg); var zero = Box(x, y - 2f, 2f, h + 4f, cGrey);
                return (v, min, max, col) =>
                {
                    float z = (0f - min) / (max - min), p = Math.Clamp((v - min) / (max - min), 0f, 1f);
                    zero.transform.localPosition = V(x + w * z - 1f, y + 2f);
                    bool on = Math.Abs(p - z) > 0.004f; if (fill.gameObject.activeSelf != on) fill.gameObject.SetActive(on);
                    if (on) { fill.transform.localPosition = V(x + w * Math.Min(z, p), y); fill.width = Math.Max(2, (int)(w * Math.Abs(p - z))); fill.color = col; }
                };
            }

            // Barra con zona utile e indice mobile (posizione 0..1; negativa = indice nascosto).
            public Action<float, Color> Marker(float x, float y, float w, float h, float lo, float hi)
            {
                var tr = Box(x, y, w, h, cTrack); Look.Sliced(tr, Look.Small, Math.Min(3f, h / 2f)); var zone = Box(x + w * lo, y, w * (hi - lo), h, Color.Lerp(cTrack, accent, 0.45f)); Look.Tiled(zone, Look.Seg);
                var mark = Box(x, y + 4f, 4f, h + 8f, cWhite); Look.Sliced(mark, Look.Small, 2f);
                return (pos, col) => { bool on = pos >= 0f; if (mark.gameObject.activeSelf != on) mark.gameObject.SetActive(on); if (on) { mark.transform.localPosition = V(x + w * Math.Clamp(pos, 0f, 1f) - 2f, y + 4f); mark.color = col; } };
            }
        }

        public static PanelPage Of(PLUIScreen s) => pages.TryGetValue(s.Pointer, out var p) ? p : null;

        public static void Say(PanelPage pg, string msg) { pg.Message = msg; pg.MessageUntil = clock.ElapsedMilliseconds + 4000; }

        // Gli schermi delle altre navi si tengono da parte: se una diventa la nostra (catturata o cambiata), le pagine si costruiscono allora.
        static readonly List<(PLUIScreen sc, int station)> skipped = new(); static long nextLate; static int lateShip = -1;
        static void Late(PLShipInfo mine, long now)
        {
            if (skipped.Count == 0 || mine == null) return; bool changed = mine.ShipID != lateShip; if (!changed && now < nextLate) return;
            lateShip = mine.ShipID; nextLate = now + 10000; skipped.RemoveAll(x => x.sc == null); // schermi di navi sparite
            foreach (var x in skipped.ToArray())
            {
                PLShipInfoBase owner = null; try { owner = x.sc.MyScreenHubBase?.OptionalShipInfo; } catch { }
                if (owner == null || owner.ShipID != mine.ShipID) continue;
                skipped.Remove(x); if (Of(x.sc) != null) continue;
                try { Build(x.sc, x.station); } catch (Exception e) { Plugin.L.LogWarning("Pagina non creata sulla nave nuova: " + e.Message); }
            }
        }

        public static void Build(PLUIScreen sc, int station)
        {
            var root = sc.MyRootPanel; if (root == null) return;
            // solo gli schermi della nostra nave: ogni nave del traffico ha i suoi schermi, e costruire un pannello completo
            // per ciascuno (poi mai rilasciato) faceva crescere la memoria di decine di MB a ogni salto
            try { var owner = sc.MyScreenHubBase?.OptionalShipInfo; var mine = Stations.MyShip; if (owner != null && mine != null && owner.ShipID != mine.ShipID) { Skipped++; skipped.Add((sc, station)); return; } } catch { }
            var pg = new PanelPage { Screen = sc, Station = station };
            var accent = Accent[Math.Clamp(station, 0, Accent.Length - 1)];
            // pulsante di accesso nella barra del titolo dello schermo, piatto come il resto
            var second = Second[Math.Clamp(station, 0, Second.Length - 1)];
            var rk = new Kit { sc = sc, pg = pg, t = root.transform, accent = accent, second = second, ox = -256f, oy = 256f };
            pg.OpenButton = sc.CreateBlankPanel("MelchiorAccesso", TopLeft(440f, -1f), new Vector2(68f, 17f), root.transform, TL).gameObject;
            var ok = new Kit { sc = sc, pg = pg, t = pg.OpenButton.transform, accent = accent, second = second };
            ok.Button("open", 0f, 0f, 68f, 17f, "REG", accent, cInk, 11);
            pg.Page = sc.CreatePanel(" ", TopLeft(4f, -20f), new Vector2(504f, 488f), cBg, root.transform, TL);
            var k = new Kit { sc = sc, pg = pg, t = pg.Page.transform, accent = accent, second = second };
            string name = Stations.Cfg.StationNames[Math.Clamp(station, 0, Stations.Cfg.StationNames.Length - 1)];

            // intestazione: blocco colorato col nome della stazione, filetto, pulsante di chiusura
            // fondo: griglia tecnica, righe di scansione, vignettatura
            // colori pieni (alfa 0 o 1): lo schermo resta opaco anche nella texture di rendering
            var gd = k.Box(0f, 0f, 504f, 488f, Color.Lerp(cBg, accent, 0.07f)); Look.Tiled(gd, Look.Grid);
            var sl = k.Box(0f, 0f, 504f, 488f, Dim(cBg, 0.55f)); Look.Tiled(sl, Look.Scan);
            var sw = k.Box(0f, 0f, 504f, 3f, Color.Lerp(cBg, accent, 0.22f));
            // intestazione LCARS: gomito, barra laterale a segmenti, blocco col nome, barra sottile, spia, chiusura
            var el = k.Box(0f, 0f, Look.ElbowW, Look.ElbowH, accent); Look.Simple(el, Look.Elbow);
            var s1 = k.Box(0f, -Look.ElbowH + 6f, Look.Side, 150f, accent); Look.Sliced(s1, Look.Small, 3f);
            var s2 = k.Box(0f, -Look.ElbowH - 148f, Look.Side, 96f, second); Look.Sliced(s2, Look.Small, 3f);
            var s3 = k.Box(0f, -Look.ElbowH - 248f, Look.Side, 488f - Look.ElbowH - 248f, Dim(accent, 0.7f)); Look.Sliced(s3, Look.Small, 3f);
            k.Box(Look.ElbowW, 0f, 116f, Look.Bar, accent); k.Text(Look.ElbowW + 4f, -4f, 110f, name.ToUpperInvariant(), 14, cInk);
            var hb = k.Box(160f, -9f, 196f, 6f, second); Look.Sliced(hb, Look.Small, 3f);
            k.Text(256f, -17f, 100f, "Melchior " + Plugin.Version, 9, cGrey, NGUIText.Alignment.Right);
            var led = k.Box(362f, -4f, 16f, 16f, second); Look.Simple(led, Look.Glow);
            var ledCore = k.Box(367f, -9f, 6f, 6f, cWhite); Look.Sliced(ledCore, Look.Small, 3f);
            k.Button("close", 394f, 0f, 104f, 24f, "CHIUDI", cPanel, cWhite, 12);
            pg.Updaters.Add((id, now) =>
            {
                float tsec = clock.ElapsedMilliseconds / 1000f;
                float p = (tsec % 6f) / 6f; sw.transform.localPosition = V(0f, -p * 470f + 10f);
                float pulse = 0.55f + 0.45f * (float)Math.Sin(tsec * 2.4f);
                led.color = new Color(second.r, second.g, second.b, 0.35f + 0.5f * pulse); ledCore.color = Color.Lerp(second, cWhite, pulse);
                hb.color = new Color(second.r, second.g, second.b, 0.75f + 0.25f * (float)Math.Sin(tsec * 0.9f));
            });

            // schede
            var names = new List<string>();
            if (station == 0) { names.Add("Assetti"); if (Stations.Cfg.Captain.Enabled) { names.Add("Ordini"); names.Add("Quadro"); if (Stations.Cfg.Protocols.Enabled) names.Add("Protocolli"); names.Add("Bacheca"); names.Add("Giornale"); names.Add("Galassia"); names.Add("Passeggeri"); names.Add("Equipaggio"); } }
            names.AddRange(Stations.Cfg.Controls.Where(c => c.Station == station).Select(c => c.Page).Distinct());
            if (station == 4 && Stations.Cfg.Core.Enabled) names.Add("Nucleo");
            if (station == 4 && Stations.Cfg.Damage.Enabled) names.Add("Danni");
            if (station == 4 && Rarity.Cfg.Enabled) names.Add("Officina");
            if (station == 4) { names.Add("Cantiere"); names.Add("Basi"); names.Add("Manutenzione"); names.Add("Fabbrica"); }
            if (station == 2 && Stations.Cfg.Science.Enabled) { names.Add("Scudi"); names.Add("Analisi"); }
            if (station == 2 && Stations.Cfg.Sensors.Enabled) names.Add("Sensori");
            if (station == 2) { names.Add("Sonde"); names.Add("Banca dati"); names.Add("Ricerca"); names.Add("Indagini"); }
            if (station == 3 && Stations.Cfg.Weapons.Enabled) { names.Add("Tiro"); names.Add("Raffica"); }
            if (station == 3 && Stations.Cfg.Damage.Enabled && Stations.Cfg.Sensors.Enabled) names.Add("Bersaglio");
            if (station == 1 && Stations.Cfg.Pilot.Enabled) { names.Add("Manovre"); names.Add("Rotta"); }
            if (station == 1 && Stations.Cfg.Engage.Enabled) names.Add("Ingaggio");
            if (station == 1) names.Add("Mercato");
            // fino a otto schede su una riga; oltre, due righe (e il contenuto scende di una riga)
            int nt = Math.Min(names.Count, 12); bool two = nt > 8; int perRow = two ? (nt + 1) / 2 : nt;
            float gapT = perRow > 7 ? 4f : 6f; float tw = (Kit.W - (perRow - 1) * gapT) / Math.Max(1, perRow);
            string Short(string n) => perRow > 7 ? n switch { "Regolazioni" => "Regolaz.", "Banca dati" => "B. dati", "Protocolli" => "Protoc.", "Manutenzione" => "Manutenz.", _ => n } : n;
            float subY = two ? -90f : -64f;
            for (int i = 0; i < nt; i++)
            {
                int row = i / perRow, col = i % perRow;
                pg.TabButtons.Add(k.Button("tab|" + i, Kit.L + col * (tw + gapT), -32f - row * 26f, tw, 22f, Short(names[i]).ToUpperInvariant(), cPanel, cWhite, perRow > 7 ? 8 : perRow > 6 ? 9 : perRow > 3 ? 11 : 12));
                var sub = sc.CreateBlankPanel("MelchiorScheda" + i, V(0f, subY), new Vector2(504f, 388f), pg.Page.transform, TL);
                var sk = new Kit { sc = sc, pg = pg, t = sub.transform, accent = accent, second = second };
                pg.Updaters.Tab = i;
                switch (names[i])
                {
                    case "Assetti": BuildPresets(sk); break;
                    case "Ordini": BuildOrders(sk); break;
                    case "Quadro": BuildBoard(sk); break;
                    case "Nucleo": BuildCore(sk); break;
                    case "Scudi": BuildShields(sk); break;
                    case "Analisi": BuildAnalysis(sk); break;
                    case "Tiro": BuildFire(sk); break;
                    case "Raffica": BuildCapacitors(sk); break;
                    case "Manovre": BuildManeuvers(sk); break;
                    case "Rotta": BuildRoute(sk); break;
                    case "Danni": BuildDamage(sk); break;
                    case "Officina": BuildWorkshop(sk); break;
                    case "Cantiere": BuildShipyard(sk); break;
                    case "Basi": BuildBases(sk); break;
                    case "Banca dati": BuildCodex(sk); break;
                    case "Ricerca": BuildResearch(sk); break;
                    case "Indagini": BuildMysteries(sk); break;
                    case "Passeggeri": BuildPassengers(sk); break;
                    case "Equipaggio": BuildCrewCommand(sk); break;
                    case "Manutenzione": BuildWear(sk); break;
                    case "Fabbrica": BuildFabrication(sk); break;
                    case "Sonde": BuildProbes(sk); break;
                    case "Bacheca": BuildContracts(sk); break;
                    case "Sensori": BuildSensors(sk); break;
                    case "Bersaglio": BuildTarget(sk); break;
                    case "Ingaggio": BuildEngage(sk); break;
                    case "Mercato": BuildMarket(sk); break;
                    case "Protocolli": BuildProtocols(sk); break;
                    case "Giornale": BuildJournal(sk); break;
                    case "Galassia": BuildGalaxy(sk); break;
                    default: BuildControls(sk, Stations.Cfg.Controls.Where(c => c.Station == station && c.Page == names[i]).ToList()); break;
                }
                sub.gameObject.SetActive(i == 0);
                pg.Tabs.Add((names[i], sub.gameObject));
            }
            pg.Updaters.Tab = -1;
            // piè di pagina: filetto e riga di stato
            var ft = k.Box(Kit.L, -458f, Kit.W, 1f, Dim(accent, 0.55f, 0.8f)); Look.Simple(ft, Look.Fade);
            pg.Note = k.Text(Kit.L, -464f, Kit.W, "", 11, cWhite);
            pg.Page.gameObject.SetActive(false);
            pages[sc.Pointer] = pg;
        }

        static string Word(char c) => Greek[c - 'A'];

        // Posizione dell'indice di allineamento (0..1): oscilla, più veloce con lo stress.
        // La fase si accumula: quando lo stress cambia, l'indice accelera o rallenta da dov'è, senza saltare.
        static double alignPhase; static long alignAt;
        static float AlignPos(float stress) { long now = clock.ElapsedMilliseconds; alignPhase = AlignStep(alignPhase, (now - alignAt) / 1000.0, stress); alignAt = now; return (float)(alignPhase < 1 ? alignPhase : 2 - alignPhase); }
        internal static double AlignStep(double phase, double seconds, float stress) => (phase + seconds / (2.6 - 1.6 * (stress / 100.0))) % 2.0;

        // Posizione dell'indice dell'asse in corso: ogni asse è più veloce del precedente.
        static float AxisPos(PanelPage pg, long now) { double period = 1.9 - 0.45 * pg.RouteAxis; double ph = ((now - pg.RouteAxisStart) / 1000.0 / period) % 2.0; return (float)(ph < 1 ? ph : 2 - ph); }

        // Livello di carica corrente (percento), -1 se non si sta caricando.
        static float ChargeLevel(PanelPage pg, long now) { var w = Stations.Cfg.Weapons; return pg.ChargeStart < 0 ? -1f : (now - pg.ChargeStart) / 1000f / w.ChargeSeconds * 100f; }

        static void Overload(PanelPage pg, int id, long now)
        {
            var w = Stations.Cfg.Weapons; pg.ChargeStart = -1; Stations.StartCool(id, "burst", w.BurstCooldown);
            Stations.Set(id, "wpx_jam", w.JamSeconds); Stations.Set(id, "core_stress", Math.Min(100f, Stations.Get(id, "core_stress") + w.CoreStressPerBurst));
            Service.Add("armi.inceppamenti", 1); Stations.LogEvent(id, "Armi: condensatori saltati"); Say(pg, "Sovraccarico: i condensatori sono saltati.");
        }

        // Il gioco disegna alcuni separatori larghi più dello schermo a cui appartengono: sconfinano su quello accanto
        // e stanno in un pannello sempre in primo piano. Li accorciamo al bordo del nostro schermo.
        static void TrimIntruders(PanelPage pg)
        {
            try
            {
                var rt = pg.Screen.MyRootPanel.transform; var top = rt; while (top.parent != null) top = top.parent;
                var all = top.GetComponentsInChildren<UITexture>();
                for (int i = 0; i < all.Length; i++)
                {
                    var w = all[i]; var par = w.transform.parent;
                    if (par == null || par.name != "UIObject" || w.transform.IsChildOf(rt)) continue;
                    var wc = w.worldCorners; float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
                    for (int q = 0; q < 4; q++) { var lp = rt.InverseTransformPoint(wc[q]); x0 = Math.Min(x0, lp.x); x1 = Math.Max(x1, lp.x); y0 = Math.Min(y0, lp.y); y1 = Math.Max(y1, lp.y); }
                    if (y1 - y0 > 6f || y1 < -256f || y0 > 256f || x1 - x0 < 8f) continue;
                    float ratio = w.width / (x1 - x0);
                    if (x0 < -257f && x1 > -255f) { w.pivot = UIWidget.Pivot.Left; w.width = Math.Max(2, (int)((-256f - x0) * ratio)); }
                    else if (x0 < 255f && x1 > 257f) { w.pivot = UIWidget.Pivot.Right; w.width = Math.Max(2, (int)((x1 - 256f) * ratio)); }
                }
            }
            catch (Exception e) { Plugin.L.LogWarning("Separatori non accorciati: " + e.Message); }
        }

        // A pagina aperta il contenuto originale dello schermo viene spento, e riacceso alla chiusura.
        static void SetOpen(PanelPage pg, bool open)
        {
            pg.Open = open; if (open) TrimIntruders(pg);
            var root = pg.Screen.MyRootPanel.transform;
            if (open)
            {
                pg.Hidden.Clear();
                for (int i = 0; i < root.childCount; i++)
                {
                    var go = root.GetChild(i).gameObject;
                    if (go == pg.Page.gameObject || go == pg.OpenButton || !go.activeSelf) continue;
                    go.SetActive(false); pg.Hidden.Add(go);
                }
                // elementi ancora accesi che non appartengono alla pagina: cornici e linee dello schermo originale
                var all = pg.Screen.GetComponentsInChildren<UIWidget>();
                for (int i = 0; i < all.Length; i++)
                {
                    var w = all[i]; if (w == null) continue; var tr = w.transform; var go = w.gameObject;
                    if (go == root.gameObject || root.IsChildOf(tr) || tr.IsChildOf(pg.Page.transform) || tr.IsChildOf(pg.OpenButton.transform) || !go.activeSelf) continue;
                    go.SetActive(false); pg.Hidden.Add(go);
                }
            }
            else { foreach (var go in pg.Hidden) if (go != null) go.SetActive(true); pg.Hidden.Clear(); }
            pg.Page.gameObject.SetActive(open);
            if (open) Refresh(pg);
        }

        // Scadenze delle procedure che dipendono dal tempo, anche se nessuno preme nulla.
        static void Housekeeping(PanelPage pg, int id, long now)
        {
            var c = Stations.Cfg.Core; var w = Stations.Cfg.Weapons;
            if (pg.VentOrder.Length > 0 && now > pg.VentDeadline) { pg.VentOrder = ""; Stations.Set(id, "core_stress", Math.Min(100f, Stations.Get(id, "core_stress") + c.VentFailPenalty)); Say(pg, "Spurgo fallito: tempo scaduto."); }
            if (ChargeLevel(pg, now) >= w.ChargeMax + Loot.Bonus(id, "overload_margin")) Overload(pg, id, now);
        }

        public static void Refresh(PanelPage pg)
        {
            try
            {
                var ship = Stations.MyShip; int id = ship != null ? ship.ShipID : -1; long now = clock.ElapsedMilliseconds;
                Housekeeping(pg, id, now);
                if (pg.Open)
                {
                    var root = pg.Screen.MyRootPanel.transform;
                    for (int i = 0; i < root.childCount; i++)
                    {
                        var go = root.GetChild(i).gameObject;
                        if (go.activeSelf && go != pg.Page.gameObject && go != pg.OpenButton) { go.SetActive(false); pg.Hidden.Add(go); }
                    }
                }
                for (int i = 0; i < pg.TabButtons.Count; i++) { bool on = i == pg.Tab; pg.TabButtons[i].box.color = on ? Accent[Math.Clamp(pg.Station, 0, 4)] : cPanel; pg.TabButtons[i].label.color = on ? cInk : cWhite; }
                pg.Updaters.Run(pg.Tab, id, now);
                string note;
                if (now < pg.MessageUntil) note = Amber + pg.Message + End;
                else if (!Stations.CanEdit(pg.Station)) note = Bad + "Accesso negato: serve l'ufficiale di stazione o il capitano." + End;
                else
                {
                    string tab = pg.Tabs.Count > 0 ? pg.Tabs[pg.Tab].name : "";
                    var grp = Stations.Cfg.Controls.FirstOrDefault(c => c.Station == pg.Station && c.Page == tab && c.Group.Length > 0)?.Group;
                    note = grp != null ? Grey + $"Bilancio di rete: {Stations.GroupSum(id, grp):+0;-0;0} su {Stations.GroupBudget(grp):+0;-0;0}. Per dare potenza a un canale va tolta a un altro." + End : "";
                }
                pg.Note.text = note;
            }
            catch (Exception e) { Plugin.L.LogWarning("Pagina di stazione non aggiornata: " + e.Message); }
        }

        // Le pagine aperte si ridisegnano al prossimo fotogramma, una volta sola anche se arrivano molti messaggi insieme.
        public static void RefreshAll() => nextRefresh = Math.Min(nextRefresh, lastRefresh + 60);
        static long lastRefresh;

        // Le pagine aperte si aggiornano da sole; il pulsante REG compare solo sugli schermi della propria nave.
        public static void Tick()
        {
            long now = clock.ElapsedMilliseconds; if (now < nextRefresh) return;
            bool anim = false; var mine = Stations.MyShip; lastRefresh = now; Late(mine, now);
            foreach (var kv in pages.ToArray())
            {
                var pg = kv.Value;
                try
                {
                    // schermo distrutto (nave sparita, settore lasciato): la pagina e tutto ciò che tiene si rilasciano
                    if (pg.Screen == null) { pages.Remove(kv.Key); Released++; continue; }
                    if (pg.OpenButton != null && mine != null && !pg.Open)
                    {
                        var owner = pg.Screen.MyScreenHubBase?.OptionalShipInfo; bool ours = owner == null || owner.ShipID == mine.ShipID;
                        if (pg.OpenButton.activeSelf != ours) pg.OpenButton.SetActive(ours);
                    }
                    if (!pg.Open) continue;
                    string tab = pg.Tabs.Count > 0 ? pg.Tabs[pg.Tab].name : "";
                    if (tab == "Nucleo" || tab == "Manovre" || pg.ChargeStart >= 0 || pg.RouteAxis >= 0) anim = true;
                    Refresh(pg);
                }
                catch { pg.Open = false; }
            }
            nextRefresh = now + (anim ? 100 : 400);
        }
    }
}
