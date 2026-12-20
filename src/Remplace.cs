using System.Collections.Concurrent;
using System.IO;
using static Barre.Natif;

namespace Barre;

/// <summary>Ouvre l'explorateur de la barre à la place des fenêtres de dossiers de Windows. Rien n'est modifié dans Windows.</summary>
static class Remplace
{
    public static bool Actif; static IntPtr _hook; static EventProc _proc; static EventWaitHandle _laisser; static readonly HashSet<IntPtr> _vues = []; static readonly BlockingCollection<IntPtr> _file = [];
    const string PC = "20D04FE0-3AEA-1069-A2D8-08002B30309D", Accueil = "F874310E-B6B7-47DC-BC84-B9E6B38F5903", Rapide = "679F85CB-0220-4080-B29B-5540CC05AAB6", Corbeille = "645FF040-5081-101B-9F08-00AA002F954E";

    public static void Demarrer()
    {
        if (_hook != IntPtr.Zero) return; _laisser = new EventWaitHandle(false, EventResetMode.AutoReset, Fichiers.Laisser);
        EnumWindows((h, _) => { if (Classe(h) == "CabinetWClass") _vues.Add(h); return true; }, IntPtr.Zero); // celles deja ouvertes restent
        var t = new Thread(() => { foreach (var h in _file.GetConsumingEnumerable()) try { Traiter(h); } catch (Exception e) { Dossier.Journal("dossier : " + e.Message); Rendre(h); } finally { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); } /* sans ca, le processus de la fenetre Windows reste en memoire */ }) { IsBackground = true, Name = "dossiers" }; t.SetApartmentState(ApartmentState.STA); t.Start();
        _proc = (k, ev, h, obj, ch, th, tm) =>
        {
            if (!Actif || obj != 0 || ch != 0 || h == IntPtr.Zero || Classe(h) != "CabinetWClass" || !_vues.Add(h)) return;
            if (_laisser.WaitOne(0)) return; _vues.RemoveWhere(x => !IsWindow(x));
            SetLong(h, -20, new IntPtr(GetLong(h, -20).ToInt64() | 0x80000)); SetLayeredWindowAttributes(h, 0, 0, 2); _file.Add(h); // invisible le temps de savoir ce qu'elle montre
        };
        _hook = SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, _proc, 0, 0, 0);
    }
    public static void Arreter() { if (_hook == IntPtr.Zero) return; UnhookWinEvent(_hook); _hook = IntPtr.Zero; Fichiers.Envoyer("quitter:", null); }
    static void Rendre(IntPtr h) { if (!IsWindow(h)) return; SetLayeredWindowAttributes(h, 0, 255, 2); SetLong(h, -20, new IntPtr(GetLong(h, -20).ToInt64() & ~0x80000L)); }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Traiter(IntPtr h)
    {
        string p = null, choix = null; dynamic vue = null;
        for (int i = 0; i < 60 && p == null && IsWindow(h); i++)
        {
            dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            foreach (dynamic w in sh.Windows()) try { if ((long)w.HWND == h.ToInt64()) { vue = w.Document; p = vue.Folder.Self.Path; break; } } catch { }
            if (string.IsNullOrEmpty(p)) { p = null; Thread.Sleep(30); }
        }
        if (p == null) { Rendre(h); return; }
        var u = p.ToUpperInvariant(); string but = u.Contains(PC) && u.Length < 45 || u.Contains(Accueil) || u.Contains(Rapide) ? "accueil:" : u.Contains(Corbeille) ? "corbeille:" : Directory.Exists(p) ? p : null;
        if (but == null && Atelier.Est("archives") && File.Exists(p) && Archives.Ext.Contains(Path.GetExtension(p).ToLowerInvariant())) { Outils.Prendre(p); PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); for (int i = 0; i < 40 && IsWindow(h); i++) Thread.Sleep(50); Rendre(h); return; }
        if (but == null) { Rendre(h); return; } // panneau de configuration, telephone, reseau, archive : Windows garde la main
        if (Path.IsPathRooted(but)) for (int i = 0; i < 6 && choix == null; i++) { try { foreach (dynamic s in vue.SelectedItems()) { choix = s.Path; break; } } catch { } if (choix == null) Thread.Sleep(40); }
        Fichiers.Ouvrir(but, choix); PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero);
        for (int i = 0; i < 40 && IsWindow(h); i++) Thread.Sleep(50); Rendre(h);
    }
}
