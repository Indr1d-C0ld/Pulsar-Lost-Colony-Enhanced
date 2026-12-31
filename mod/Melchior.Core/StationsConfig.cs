// Regolazioni di stazione, la configurazione: ciò che si legge e si scrive in config/melchior.stations.json.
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
    public class StationEffect { public string Stat = ""; public float Percent; } // variazione % della statistica a comando = 100

    public class StationControl
    {
        public string Id = "", Label = "", Help = "";
        public int Station;                 // 0 Capitano, 1 Pilota, 2 Scienziato, 3 Armi, 4 Ingegnere
        public float Min = 0, Max = 100, Step = 10;
        public string Page = "Regolazioni";  // scheda della pagina del pannello in cui compare
        public string Summary = "";          // descrizione breve degli effetti, usata nelle righe compatte
        public string Group = "";            // gruppo a bilancio: la somma dei valori del gruppo non può superare il bilancio
        public float Scale = 100;            // valore del comando a cui gli effetti raggiungono la loro percentuale piena
        public StationEffect[] Effects = Array.Empty<StationEffect>();
    }

    // Nucleo del reattore: stress che cresce con il carico e procedure manuali per gestirlo.
    public class CoreConfig
    {
        public bool Enabled = true;
        public float Cooling = 0.45f;            // stress smaltito al secondo a riposo
        public float PerOverdrive = 1.3f;        // stress al secondo con la sovralimentazione a 100
        public float PerEpsNotch = 0.12f;        // stress al secondo per ogni tacca EPS positiva
        public float WarnAt = 60, CriticalAt = 85;
        public float TempPenaltyPerPoint = 0.6f; // % di temperatura massima persa per ogni punto oltre WarnAt
        public float CriticalOutputPenalty = 15; // % di potenza persa in stato critico
        public int ScramLockSeconds = 30;        // blocco dopo l'arresto automatico
        public float VentRelief = 40, VentFailPenalty = 15; public int VentSeconds = 8, VentCooldown = 20;
        public float AlignBonus = 10; public int AlignSeconds = 120, AlignCooldown = 15; public float AlignFailPenalty = 10, AlignWindow = 0.16f;
    }

    // Scienza: armonica degli scudi che il nemico impara col tempo, impulso attivo dei sensori, decrittazione.
    public class ScienceConfig
    {
        public bool Enabled = true;
        public float HarmonicSwing = 30;          // % di scudi tra armonica fresca (+metà) e compromessa (-metà)
        public float DecayCalm = 0.1f, DecayYellow = 0.3f, DecayRed = 0.7f; // efficacia persa al secondo per stato d'allarme
        public int RotateCooldown = 20, RotateDipSeconds = 5; public float RotateDipPercent = 50;
        public int PingSeconds = 20, PingCooldown = 60; public float PingDetection = 100, PingSignature = 80;
        public int DecryptAttempts = 6, DecryptCooldown = 30, SolutionSeconds = 180; public float SolutionDamage = 12, SolutionCharge = 8;
    }

    // Armi: dottrina di tiro che matura col tempo, puntamento su scudi o scafo, sovraccarico dei condensatori.
    public class WeaponsConfig
    {
        public bool Enabled = true;
        public float QualityPerSecond = 1.4f;                       // crescita della soluzione di tiro
        public float PrecisionDamage = 15, RapidCharge = 20, SustainCooling = 35, SustainDamagePenalty = 5;
        public float AimShieldsBonus = 25, AimShieldsHullPenalty = 15; // puntamento sugli scudi: danno agli scudi su, allo scafo giù
        public float AimHullBonus = 20, AimHullShieldPenalty = 15;     // puntamento sullo scafo
        public float ChargeSeconds = 4, OverloadAt = 100, ChargeMax = 115;
        public float BurstMaxDamage = 30; public int BurstSeconds = 12, BurstCooldown = 25;
        public float JamChargePenalty = 30; public int JamSeconds = 15;
        public float CoreStressPerBurst = 8;                        // un sovraccarico pieno scalda il nucleo dell'ingegnere
    }

    // Pilota: ugelli che si sbilanciano e vanno tenuti centrati, manovre a tempo, calcolo di rotta a tre assi.
    public class PilotConfig
    {
        public bool Enabled = true;
        public float TrimDrift = 4, TrimStep = 15, TrimBonus = 6, TrimPenalty = 18; // deriva al secondo, correzione per clic, % di spinta al centro e al limite
        public int EvadeSeconds = 10, EvadeCooldown = 40; public float EvadeManeuver = 60, EvadeInertia = 40, EvadeDamagePenalty = 15, EvadeIncoming = 20;
        public int BurnSeconds = 8, BurnCooldown = 45; public float BurnThrust = 50, BurnSignature = 60, BurnCoreStress = 10;
        public float DriftThrustPenalty = 60, DriftManeuverPenalty = 40, DriftSignatureCut = 40;
        public int RouteSeconds = 300, RouteCooldown = 20; public float RouteCharge = 30, RouteRange = 15;
    }

    // Capitano: iniziativa di comando alimentata dai successi dell'equipaggio, ordini di plancia e interventi.
    public class CaptainConfig
    {
        public bool Enabled = true;
        public float Start = 50, Regen = 0.4f, OrderDrain = 1.0f, GainPerSuccess = 6; public int TiredSeconds = 20;
        public float BattleDamage = 10, BattleShields = 8;         // ordine "battaglia"
        public float RepairArmor = 15, RepairRecharge = 20;        // ordine "danni"
        public float EfficiencyOutput = 6, EfficiencyCooling = 0.4f; // ordine "regime": potenza e smaltimento dello stress
        public float SilenceSignature = 25, SilenceDetection = 10; // ordine "silenzio"
        public float InterventionCost = 30, EmergencyRelief = 25;
    }

    // Danni ai sottosistemi: i colpi allo scafo guastano i sistemi, le squadre li riparano.
    public class DamageConfig
    {
        public bool Enabled = true;
        public float MaxPenalty = 40;             // % di prestazioni perse da un sistema fuori uso
        public float PointsPerHullPercent = 2.5f; // punti di danno al sistema per ogni 1% di scafo perso
        public float FocusFactor = 1.8f, FocusHullPenalty = 10; // tiro mirato a un sistema: più danno al sistema, meno allo scafo
        public float RepairPerTeam = 1.5f, PassiveRepair = 0.1f; // punti al secondo
        public int BypassSeconds = 30, BypassCooldown = 60; public float BypassStress = 12;
    }

    // Sensori: scansione del bersaglio che matura col tempo e sblocca informazioni e tiro mirato.
    public class SensorsConfig
    {
        public bool Enabled = true;
        public float ScanPerSecond = 2.5f, GainBoost = 50, EpsBoost = 15; // % in più a guadagno 100 e per tacca EPS ai sensori
        public float ReadoutAt = 33, SubsystemAt = 66, WeakPointDamage = 10;
    }

    // Distanza d'ingaggio: il pilota sceglie una fascia e la tiene; il vantaggio cresce finché la nave resta nella fascia.
    public class EngageConfig
    {
        public bool Enabled = true;
        public float ShortMax = 1500, LongMin = 4000, ScaleMax = 8000;
        public float PosGain = 4, PosLoss = 6;
        public float ShortDamage = 12, ShortRechargePenalty = 10;
        public float MidCharge = 10, MidManeuver = 10;
        public float LongRecharge = 15, LongSignatureCut = 15, LongDamagePenalty = 5;
    }

    // Protocolli permanenti del capitano: vantaggi continui che rallentano il recupero dell'iniziativa.
    public class ProtocolsConfig
    {
        public bool Enabled = true;
        public int MaxActive = 2; public float RegenCost = 0.1f;
        public float RepairBoost = 50, RepairChargePenalty = 8;
        public float FocusBoost = 40, FocusRechargePenalty = 8;
        public float ScanBoost = 60, ScanSignature = 15;
        public float ThermalCooling = 0.25f, ThermalThrustPenalty = 8;
    }

    public class StationPreset { public string Name = "", Help = ""; public int Alert = -1; public Dictionary<string, float> Values = new(); }

    public class StationsConfig
    {
        public bool Enabled = true;
        public bool RoleLocked = true;      // ogni ufficiale regola solo la propria stazione; il capitano tutte
        public string[] StationNames = { "Capitano", "Pilota", "Scienza", "Armi", "Ingegneria" };
        // Pannelli fisici della nave che danno accesso alle regolazioni: tipo di schermo -> stazione.
        public Dictionary<string, int> Panels = new()
        {
            // Solo schermi quadrati: quelli a mezza altezza (stato nave del capitano, refrigerante) taglierebbero la pagina.
            ["PLCommsScreen"] = 0, ["PLUIPilotingScreen"] = 1, ["PLScientistSensorScreen"] = 2, ["PLScientistComputerScreen"] = 2,
            ["PLWeaponsNukeScreen"] = 3, ["PLMissileLauncherScreen"] = 3, ["PLEngineerReactorScreen"] = 4,
        };
        public string PanelButtonText = "REGOLAZIONI";
        public float PanelMaxDistance = 6f;   // oltre questa distanza dal pannello la console si chiude
        public Dictionary<string, string> StatNames = new()
        {
            ["ReactorOutputMax"] = "Potenza reattore", ["ReactorTempMax"] = "Temp. max reattore", ["ShieldsMax"] = "Scudi massimi",
            ["ShieldsChargeRateMax"] = "Ricarica scudi", ["HullArmor"] = "Corazza", ["HullMax"] = "Integrità scafo",
            ["WarpChargeRate"] = "Carica curvatura", ["WarpRange"] = "Raggio curvatura", ["ThrustOutputMax"] = "Spinta principale",
            ["InertiaThrustOutputMax"] = "Spinta inerziale", ["ManeuverThrustOutputMax"] = "Spinta di manovra",
            ["TurretDamageFactor"] = "Danno torrette", ["TurretChargeFactor"] = "Carica torrette", ["TurretCoolingSpeedFactor"] = "Raffreddamento torrette",
            ["EMSignature"] = "Firma EM", ["EMDetection"] = "Rilevamento EM", ["CyberDefenseRating"] = "Difesa informatica", ["OxygenRefillRate"] = "Rigenerazione ossigeno",
        };
        public string[] KnownControls = Array.Empty<string>(); // comandi già proposti a questo file: uno tolto a mano non torna
        public StationControl[] Controls =
        {
            new() { Id = "eng_overdrive", Station = 4, Label = "Sovralimentazione del nucleo", Help = "Spinge il reattore oltre il regime nominale.",
                Effects = new[] { E("ReactorOutputMax", 25), E("ReactorTempMax", -30), E("EMSignature", 40) } },
            new() { Id = "eng_integrity", Station = 4, Label = "Campo di integrità strutturale", Help = "Devia energia dagli emettitori allo scafo.",
                Effects = new[] { E("HullArmor", 20), E("ShieldsChargeRateMax", -25) } },
            new() { Id = "eng_lifesupport", Station = 4, Label = "Supporto vitale potenziato", Help = "Aumenta il riciclo dell'atmosfera a spese del reattore.",
                Effects = new[] { E("OxygenRefillRate", 60), E("ReactorOutputMax", -5) } },
            new() { Id = "eng_warpgeom", Station = 4, Min = -100, Label = "Geometria del campo di curvatura", Help = "A destra salti più lunghi, a sinistra carica più rapida.",
                Effects = new[] { E("WarpRange", 20), E("WarpChargeRate", -30) } },
            new() { Id = "sci_modulation", Station = 2, Min = -100, Label = "Modulazione degli scudi", Help = "A destra scudi più capienti, a sinistra ricarica più rapida.",
                Effects = new[] { E("ShieldsMax", 20), E("ShieldsChargeRateMax", -30) } },
            new() { Id = "sci_gain", Station = 2, Label = "Guadagno dei sensori", Help = "Vede più lontano, ma la nave si fa notare.",
                Effects = new[] { E("EMDetection", 60), E("EMSignature", 30) } },
            new() { Id = "sci_silent", Station = 2, Label = "Smorzamento delle emissioni", Help = "Corsa silenziosa: meno firma, meno prestazioni.",
                Effects = new[] { E("EMSignature", -40), E("ReactorOutputMax", -12), E("ThrustOutputMax", -10) } },
            new() { Id = "sci_firewall", Station = 2, Label = "Indurimento del firewall", Help = "Dedica potenza di calcolo alla difesa informatica.",
                Effects = new[] { E("CyberDefenseRating", 50), E("TurretChargeFactor", -10) } },
            new() { Id = "wep_tuning", Station = 3, Min = -100, Label = "Taratura delle torrette", Help = "A destra colpi più pesanti, a sinistra cadenza più alta.",
                Effects = new[] { E("TurretDamageFactor", 20), E("TurretChargeFactor", -25) } },
            new() { Id = "wep_cooling", Station = 3, Label = "Dissipazione forzata", Help = "Raffredda le armi scaricando calore sul reattore.",
                Effects = new[] { E("TurretCoolingSpeedFactor", 50), E("ReactorTempMax", -10) } },
            new() { Id = "plt_trim", Station = 1, Min = -100, Label = "Assetto dei propulsori", Help = "A destra velocità di punta, a sinistra agilità.",
                Effects = new[] { E("ThrustOutputMax", 20), E("ManeuverThrustOutputMax", -30) } },
            // Rete EPS: sei canali da -3 a +3; ogni tacca sposta potenza da un sistema all'altro.
            new() { Id = "eps_shields", Station = 4, Page = "Rete EPS", Group = "eps", Summary = "Capienza e ricarica", Min = -3, Max = 3, Step = 1, Scale = 3, Label = "Scudi",
                Effects = new[] { E("ShieldsMax", 15), E("ShieldsChargeRateMax", 24) } },
            new() { Id = "eps_weapons", Station = 4, Page = "Rete EPS", Group = "eps", Summary = "Danno e carica", Min = -3, Max = 3, Step = 1, Scale = 3, Label = "Armi",
                Effects = new[] { E("TurretDamageFactor", 12), E("TurretChargeFactor", 18) } },
            new() { Id = "eps_engines", Station = 4, Page = "Rete EPS", Group = "eps", Summary = "Propulsori", Min = -3, Max = 3, Step = 1, Scale = 3, Label = "Motori",
                Effects = new[] { E("ThrustOutputMax", 18), E("ManeuverThrustOutputMax", 18), E("InertiaThrustOutputMax", 18) } },
            new() { Id = "eps_sensors", Station = 4, Page = "Rete EPS", Group = "eps", Summary = "Rilevamento e difesa dati", Min = -3, Max = 3, Step = 1, Scale = 3, Label = "Sensori e computer",
                Effects = new[] { E("EMDetection", 30), E("CyberDefenseRating", 24) } },
            new() { Id = "eps_warp", Station = 4, Page = "Rete EPS", Group = "eps", Summary = "Carica del salto", Min = -3, Max = 3, Step = 1, Scale = 3, Label = "Curvatura",
                Effects = new[] { E("WarpChargeRate", 36) } },
            new() { Id = "eps_life", Station = 4, Page = "Rete EPS", Group = "eps", Summary = "Riciclo dell'ossigeno", Min = -3, Max = 3, Step = 1, Scale = 3, Label = "Supporto vitale",
                Effects = new[] { E("OxygenRefillRate", 45) } },
            new() { Id = "plt_dampers", Station = 1, Label = "Smorzatori inerziali", Help = "Frenate e inversioni più pronte, spinta leggermente ridotta.",
                Effects = new[] { E("InertiaThrustOutputMax", 40), E("ThrustOutputMax", -10) } },
        };
        // Bilancio dei gruppi: somma massima dei valori dei comandi del gruppo (0 = ogni potenziamento va compensato).
        public Dictionary<string, float> GroupBudgets = new() { ["eps"] = 0 };
        public CoreConfig Core = new();
        public ScienceConfig Science = new();
        public WeaponsConfig Weapons = new();
        public PilotConfig Pilot = new();
        public CaptainConfig Captain = new();
        public BotsConfig Bots = new();
        public DamageConfig Damage = new();
        public SensorsConfig Sensors = new();
        public EngageConfig Engage = new();
        public ProtocolsConfig Protocols = new();
        public StationPreset[] Presets =
        {
            new() { Name = "Crociera", Help = "Tutti i comandi a regime nominale.", Alert = 0 },
            new() { Name = "Allarme rosso", Help = "Scudi, scafo e armi al massimo.", Alert = 2,
                Values = new() { ["sci_modulation"] = 60, ["eng_integrity"] = 50, ["eng_overdrive"] = 40, ["wep_tuning"] = 50, ["wep_cooling"] = 50, ["plt_dampers"] = 50 } },
            new() { Name = "Corsa silenziosa", Help = "Emissioni al minimo, sensori passivi.", Alert = 1,
                Values = new() { ["sci_silent"] = 100, ["sci_gain"] = 0, ["eng_overdrive"] = 0 } },
            new() { Name = "Fuga", Help = "Tutto ai motori e alla curvatura.", Alert = 1,
                Values = new() { ["plt_trim"] = 100, ["eng_overdrive"] = 70, ["eng_warpgeom"] = -100, ["sci_modulation"] = -50 } },
            new() { Name = "Esplorazione", Help = "Sensori al massimo e salti lunghi.", Alert = 0,
                Values = new() { ["sci_gain"] = 100, ["eng_warpgeom"] = 80, ["eng_lifesupport"] = 50 } },
        };
        static StationEffect E(string stat, float pct) => new() { Stat = stat, Percent = pct };
    }
}
