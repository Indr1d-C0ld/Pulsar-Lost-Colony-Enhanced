// Il compilatore del gioco fonde le funzioni con lo stesso corpo («return 0f», «return true»…): una sola copia in memoria, usata da
// classi che non c'entrano niente fra loro. Agganciarne una significa intercettarle tutte, e leggere l'oggetto ricevuto come se fosse
// del tipo sbagliato può chiudere il gioco di colpo. Agganciare due volte lo stesso codice da due classi lo chiude di sicuro: è successo
// con il fucile a canne mozze e la granata a vortice, che calcolano il danno con la stessa funzione. Chi aggancia «lo stesso metodo in
// tutte le classi» passa quindi da Once(), e a ogni avvio Check() controlla che non ci siano doppioni.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HarmonyLib;
using Il2CppInterop.Common;
using Il2CppInterop.Runtime;

namespace Melchior
{
    public static class SharedCode
    {
        static Dictionary<IntPtr, List<IntPtr>> byCode;

        static IntPtr Code(IntPtr info) => info == IntPtr.Zero ? IntPtr.Zero : Marshal.ReadIntPtr(info); // il primo campo di MethodInfo è l'indirizzo del codice

        static IntPtr Info(MethodBase m)
        {
            try
            {
                var f = Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(m); if (f == null) return IntPtr.Zero;
                RuntimeHelpers.RunClassConstructor(m.DeclaringType.TypeHandle);
                return (IntPtr)f.GetValue(null);
            }
            catch { return IntPtr.Zero; }
        }

        // Un solo metodo per ogni indirizzo: chi condivide il codice passa comunque dall'aggancio dell'altro.
        public static IEnumerable<MethodBase> Once(IEnumerable<MethodBase> all)
        {
            var seen = new HashSet<IntPtr>();
            foreach (var m in all) { var c = Code(Info(m)); if (c == IntPtr.Zero || seen.Add(c)) yield return m; }
        }

        // All'avvio, dopo gli agganci: nessun indirizzo deve comparire due volte. Restituisce quanti doppioni ci sono.
        public static int Check()
        {
            var twice = Harmony.GetAllPatchedMethods().Select(m => (m, c: Code(Info(m)))).Where(x => x.c != IntPtr.Zero).GroupBy(x => x.c).Where(g => g.Count() > 1).ToList();
            foreach (var g in twice) Plugin.L.LogError("[agganci] stesso codice agganciato più volte, il gioco può chiudersi: " + string.Join(", ", g.Select(x => x.m.DeclaringType.Name + "." + x.m.Name)));
            if (twice.Count == 0) Plugin.L.LogInfo("[agganci] nessun doppione");
            return twice.Count;
        }

        static unsafe void Scan()
        {
            byCode = new();
            uint n = 0; var asm = IL2CPP.il2cpp_domain_get_assemblies(IL2CPP.il2cpp_domain_get(), ref n);
            for (uint i = 0; i < n; i++)
            {
                var img = IL2CPP.il2cpp_assembly_get_image(asm[i]); uint count = IL2CPP.il2cpp_image_get_class_count(img);
                for (uint c = 0; c < count; c++)
                {
                    var k = IL2CPP.il2cpp_image_get_class(img, c); if (k == IntPtr.Zero) continue;
                    IntPtr it = IntPtr.Zero, m;
                    while ((m = IL2CPP.il2cpp_class_get_methods(k, ref it)) != IntPtr.Zero)
                    {
                        var code = Code(m); if (code == IntPtr.Zero) continue;
                        if (!byCode.TryGetValue(code, out var l)) byCode[code] = l = new(1);
                        l.Add(m);
                    }
                }
            }
        }

        static string Name(IntPtr m)
        {
            try { return Marshal.PtrToStringAnsi(IL2CPP.il2cpp_class_get_name(IL2CPP.il2cpp_method_get_class(m))) + "." + Marshal.PtrToStringAnsi(IL2CPP.il2cpp_method_get_name(m)); } catch { return "?"; }
        }

        // Quanti altri metodi del gioco usano lo stesso codice di questo.
        public static int Others(MethodBase m)
        {
            if (byCode == null) Scan();
            var i = Info(m); return i != IntPtr.Zero && byCode.TryGetValue(Code(i), out var l) ? l.Count - 1 : 0;
        }

        // Per le prove: crea un oggetto personale di quel tipo e ne chiede il danno, passando dal codice agganciato.
        public static string Damage(string type)
        {
            var it = PLPawnItem.CreateFromInfo(Enum.Parse<EPawnItemType>(type, true), 0, 0); if (it == null) return type + ": oggetto non creato";
            var real = typeof(PLPawnItem).Assembly.GetType(it.GetIl2CppType().Name); if (real == null) return type + ": classe sconosciuta";
            var obj = Activator.CreateInstance(real, it.Pointer); var m = real.GetMethod("CalcDamageDone", Type.EmptyTypes);
            Plugin.L.LogInfo($"[agganci] danno di {real.Name}: si prova"); // se il gioco si chiude, il registro dice su che cosa
            return m == null ? real.Name + ": nessun calcolo del danno" : $"{real.Name}: danno {m.Invoke(obj, null)}";
        }

        public static string Describe()
        {
            var t = System.Diagnostics.Stopwatch.StartNew(); byCode = null; Scan(); long ms = t.ElapsedMilliseconds; int all = 0, unknown = 0; var bad = new List<string>();
            foreach (var m in Harmony.GetAllPatchedMethods())
            {
                all++; var i = Info(m); if (i == IntPtr.Zero) { unknown++; continue; }
                if (!byCode.TryGetValue(Code(i), out var l) || l.Count < 2) continue;
                var who = string.Join(",", Harmony.GetPatchInfo(m) is { } p ? p.Prefixes.Concat(p.Postfixes).Select(x => x.PatchMethod.DeclaringType.Name).Distinct() : Array.Empty<string>());
                bad.Add($"\n      {m.DeclaringType.Name}.{m.Name} [{who}] = altri {l.Count - 1}: {string.Join(" ", l.Where(x => x != i).Take(6).Select(Name))}");
            }
            return $"{byCode.Values.Sum(x => x.Count)} metodi esaminati in {ms} ms; agganci {all}, non leggibili {unknown}, su codice condiviso {bad.Count}" + string.Concat(bad);
        }
    }
}
