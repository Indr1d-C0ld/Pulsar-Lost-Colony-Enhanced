// Nomi propri dei settori: quello del gioco quando esiste, altrimenti uno generato, sempre lo stesso per galassia e
// settore. Nei testi compare insieme al numero («settore 706 «Kessil»»), così resta ritrovabile sulla mappa stellare.
using System;
using System.Collections.Generic;

namespace Melchior
{
    public static class Places
    {
        static readonly string[] A = { "Ka", "Ve", "Lo", "Tar", "Mi", "Ses", "Ora", "Un", "Bel", "Cor", "Dra", "El", "Fen", "Gal", "Hel", "Ith", "Jor", "Kel", "Lyr", "Mor", "Nal", "Oss", "Pra", "Quel", "Ras", "Sil", "Thar", "Ul", "Vor", "Zan", "Aur", "Bri", "Cas", "Ery" };
        static readonly string[] B = { "ra", "li", "ne", "va", "tho", "si", "ri", "na", "de", "lu", "ka", "mo", "", "", "" };
        static readonly string[] C = { "s", "n", "r", "ia", "ar", "on", "is", "el", "ix", "um", "a", "e", "os", "ea", "ion" };
        static readonly string[] Suffix = { " Prime", " Minore", " Maggiore", " II", " III", " IV", " Alfa", " Beta" };
        static readonly string[] Form = { "la Nube di ", "la Distesa di ", "l'Abisso di ", "la Soglia di ", "il Cuore di ", "il Passo di " };
        static readonly Dictionary<long, string> cache = new();

        // ColorUtility.ToHtmlStringRGB non esiste in questo gioco (tolta dalla compilazione IL2CPP): la conversione si fa qui.
        public static string Hex(UnityEngine.Color c)
        {
            static int B(float v) => (int)Math.Round(Math.Clamp(v, 0f, 1f) * 255f);
            return $"#{B(c.r):X2}{B(c.g):X2}{B(c.b):X2}";
        }

        // Alcuni colori di fazione pulsano (gli Infetti): se ne tiene uno, altrimenti il riepilogo cambierebbe di continuo e si ritrasmetterebbe.
        static readonly Dictionary<int, string> factionColors = new();
        public static string FactionColor(int f) => factionColors.TryGetValue(f, out var c) ? c : factionColors[f] = Hex(PLGlobal.Instance.Galaxy.GetFactionColorForID(f));

        // Porti veri: stazioni, colonie, empori e approdi abitati. Nebulose, asteroidi, relitti, grotte e pianeti selvaggi non lo sono.
        static readonly HashSet<ESectorVisualIndication> Ports = new()
        {
            ESectorVisualIndication.GENERAL_STORE, ESectorVisualIndication.COLONIAL_HUB, ESectorVisualIndication.GENTLEMEN_START, ESectorVisualIndication.WD_START, ESectorVisualIndication.WARP_NETWORK_STATION,
            ESectorVisualIndication.CORNELIA_HUB, ESectorVisualIndication.CU_FARM, ESectorVisualIndication.ASTEROID_REFINERY, ESectorVisualIndication.THE_HARBOR, ESectorVisualIndication.AOG_HUB,
            ESectorVisualIndication.AOG_HIDEOUT_PLANET, ESectorVisualIndication.WD_BASE_1, ESectorVisualIndication.CONTRABAND_STATION, ESectorVisualIndication.SANDSHARK_STATION, ESectorVisualIndication.CRYO_STATION_01,
            ESectorVisualIndication.UNION_COLONY_01, ESectorVisualIndication.DESERT_HUB, ESectorVisualIndication.FLUFFY_FACTORY_01, ESectorVisualIndication.FLUFFY_FACTORY_02, ESectorVisualIndication.FLUFFY_FACTORY_03,
            ESectorVisualIndication.MANOR_STATION, ESectorVisualIndication.RACING_SECTOR, ESectorVisualIndication.RACING_SECTOR_2, ESectorVisualIndication.RACING_SECTOR_3, ESectorVisualIndication.GREY_HUNTSMAN_HQ,
            ESectorVisualIndication.STOP_ASTEROID_AFTER_MISSION_SUPPLY_STATION, ESectorVisualIndication.SPACE_SCRAPYARD, ESectorVisualIndication.ALCHEMIST, ESectorVisualIndication.ACADEMY, ESectorVisualIndication.COMBAT_TRAINING,
            ESectorVisualIndication.HIGHROLLERS_STATION, ESectorVisualIndication.GWG, ESectorVisualIndication.PT_HUB, ESectorVisualIndication.PT_WARP_GATE, ESectorVisualIndication.EXOTIC1, ESectorVisualIndication.EXOTIC2,
            ESectorVisualIndication.EXOTIC3, ESectorVisualIndication.EXOTIC4, ESectorVisualIndication.EXOTIC5, ESectorVisualIndication.EXOTIC6, ESectorVisualIndication.EXOTIC7,
        };
        public static bool IsPort(PLSectorInfo s) { try { return s != null && Ports.Contains(s.VisualIndication); } catch { return false; } }

        static int Seed() { try { return (int)PLServer.Instance.GalaxySeed; } catch { return 0; } }

        public static string Name(int id)
        {
            int seed = Seed(); long k = ((long)seed << 20) ^ id; if (cache.TryGetValue(k, out var n)) return n;
            string native = null; try { native = PLServer.GetSectorWithID(id)?.Name; } catch { }
            if (!string.IsNullOrEmpty(native)) { native = System.Text.RegularExpressions.Regex.Replace(native, @"\s*\(\d+\)$", ""); if (int.TryParse(native, out _)) native = null; }
            if (string.IsNullOrEmpty(native))
            {
                var r = new Random(unchecked(seed * 7 + id * 31337 + 11));
                string w = A[r.Next(A.Length)] + B[r.Next(B.Length)] + C[r.Next(C.Length)];
                double x = r.NextDouble();
                native = x < 0.12 ? Form[r.Next(Form.Length)] + w : x < 0.35 ? w + Suffix[r.Next(Suffix.Length)] : w;
            }
            if (cache.Count > 4000) cache.Clear();
            cache[k] = native; return native;
        }
        // «706 «Kessil»»: da usare dopo la parola «settore».
        public static string Of(int id) => id < 0 ? "sconosciuto" : $"{id} «{Name(id)}»";
        public static string Of(int? id) => id == null ? "sconosciuto" : Of(id.Value);
        public static string Of(string id) => int.TryParse(id, out var v) ? Of(v) : id;
    }
}
