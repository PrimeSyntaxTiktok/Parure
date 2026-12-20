using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Barre.Natif;

namespace Barre;

class Fen
{
    public IntPtr H; public uint Pid; public string Exe, Aumid, Titre; public int Lectures;
    public string Cle => Aumid ?? Exe?.ToLowerInvariant() ?? "pid" + Pid;
}

/// <summary>Une app de la barre : épinglée, ouverte, ou les deux.</summary>
class App1
{
    public string Id, Nom, Cible; public ImageSource Icone; public Epingle Epingle;
    public List<Fen> Fenetres = []; public List<App1> Membres; // contenu d'un dossier de la barre

    public void Lancer()
    {
        if (Membres != null) return;
        if (Id == "Microsoft.Windows.Explorer" && Remplace.Actif) { Fichiers.Ouvrir("accueil:"); return; }
        if (Outils.Prendre(Id)) return;
        var c = EstChemin(Id) ? Id : @"shell:AppsFolder\" + Id;
        try { Process.Start(new ProcessStartInfo(c) { UseShellExecute = true, WorkingDirectory = EstChemin(Id) ? Path.GetDirectoryName(Id) : "" }); }
        catch (Exception e)
        {
            Dossier.Journal($"lancement {Id} : {e.Message}");
            var exe = Fenetres.FirstOrDefault()?.Exe ?? Cible;
            try { if (File.Exists(exe)) Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true }); } catch { }
        }
    }
    public static bool EstChemin(string s) => s is { Length: > 2 } && s[1] == ':';
}

static class Apps
{
    static readonly Dictionary<IntPtr, Fen> _fen = [];
    static readonly Dictionary<string, App1> _infos = [];
    static readonly HashSet<string> _ignorer = ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "TopLevelWindowForOverflowXamlIsland"];
    static readonly uint _moi = (uint)Environment.ProcessId;
    static readonly string _windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows).ToLowerInvariant();

    /// <summary>Fenêtres ouvertes, comme dans la barre Windows.</summary>
    public static List<Fen> Ouvertes()
    {
        var l = new List<Fen>();
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h)) return true;
            long ex = GetLong(h, -20).ToInt64(); bool app = (ex & 0x40000) != 0;
            if (!app && ((ex & 0x80) != 0 || (ex & 0x08000000) != 0 || GetWindow(h, 4) != IntPtr.Zero)) return true;
            GetWindowThreadProcessId(h, out var pid);
            if (pid == _moi || Voilee(h)) return true;
            var t = Titre(h); if (t.Length == 0 || _ignorer.Contains(Classe(h))) return true;
            if (!_fen.TryGetValue(h, out var f) || f.Pid != pid)
            {
                var (exe, aumid) = Processus(pid);
                _fen[h] = f = new Fen { H = h, Pid = pid, Exe = exe, Aumid = aumid };
            }
            // certaines apps posent leur identifiant juste apres l'ouverture
            if (f.Lectures < 6) { f.Lectures++; f.Aumid = AumidFenetre(h) ?? f.Aumid; }
            f.Titre = t; l.Add(f);
            return true;
        }, IntPtr.Zero);
        foreach (var h in _fen.Keys.Where(h => !IsWindow(h)).ToList()) _fen.Remove(h);
        return l;
    }

    static bool Explorateur(string id) => id.Equals("Microsoft.Windows.Explorer", StringComparison.OrdinalIgnoreCase) || id.EndsWith(@"\explorer.exe", StringComparison.OrdinalIgnoreCase);
    /// <summary>La couleur ou l'élément « icônes » a changé.</summary>
    public static void OublierDossier() { foreach (var k in _infos.Keys.Where(Explorateur).ToList()) _infos.Remove(k); DossiersBarre.Oublier(); }
    static App1 Infos(string id, string exe = null)
    {
        if (_infos.TryGetValue(id, out var a)) return a;
        a = new App1 { Id = id, Cible = exe };
        const int T = 96;
        bool ok = Element(App1.EstChemin(id) ? id : @"shell:AppsFolder\" + id, T, out var nom, out var cible, out var px);
        if (!ok && exe != null) { a.Id = exe; Element(exe, T, out nom, out cible, out px); }
        if (App1.EstChemin(a.Id))
        {
            try { nom = FileVersionInfo.GetVersionInfo(a.Id).FileDescription is { Length: > 0 } d ? d : Path.GetFileNameWithoutExtension(a.Id); } catch { }
            cible = a.Id;
        }
        a.Nom = nom ?? id; a.Cible = cible ?? exe;
        if (px != null) { var b = BitmapSource.Create(T, T, 96, 96, PixelFormats.Pbgra32, null, px, T * 4); b.Freeze(); a.Icone = b; }
        if (Explorateur(id) && Atelier.Est("icones")) a.Icone = Dessin.ImageDossier(T);
        return _infos[id] = a;
    }

    public static App1 Pour(Fen f) => Infos(f.Cle, f.Exe);
    public static App1 PourExe(string exe) => Infos(exe.ToLowerInvariant(), exe);

    static int Score(App1 p, Fen f)
    {
        if (string.Equals(p.Id, f.Aumid, StringComparison.OrdinalIgnoreCase)) return 4;
        if (f.Exe == null || !App1.EstChemin(p.Cible)) return 0;
        // une fenetre de l'explorateur ou d'une app du Store n'est reconnue que par son identifiant
        if (f.Aumid != null && (f.Aumid.Contains('!') || f.Exe.EndsWith(@"\explorer.exe", StringComparison.OrdinalIgnoreCase))) return 0;
        if (string.Equals(p.Cible, f.Exe, StringComparison.OrdinalIgnoreCase)) return 3;
        var d = Path.GetDirectoryName(p.Cible).ToLowerInvariant(); var e = f.Exe.ToLowerInvariant();
        if (d.StartsWith(_windows) || d.Split('\\').Length < 3 || e.Contains(@"\steamapps\")) return 0;
        return e.StartsWith(d + "\\") ? 2 : 0;
    }

    /// <summary>Apps à afficher : épinglées d'abord, puis les autres apps ouvertes.</summary>
    public static List<App1> Liste(Config c, List<Fen> fens, bool epingles)
    {
        static App1 Un(Epingle e)
        {
            if (e.Dans != null) { var m = e.Dans.Select(Un).ToList(); return new App1 { Id = e.Id, Nom = e.Nom, Icone = DossiersBarre.Icone(m), Epingle = e, Membres = m }; }
            var i = Infos(e.Id); return new App1 { Id = i.Id, Nom = e.Nom ?? i.Nom, Cible = i.Cible, Icone = i.Icone, Epingle = e };
        }
        var haut = c.Epingles.Select(Un).ToList(); var pins = haut.SelectMany(a => a.Membres ?? [a]).ToList();
        var autres = new List<App1>();
        foreach (var f in fens)
        {
            var p = pins.Select(a => (a, s: Score(a, f))).Where(x => x.s > 0).OrderByDescending(x => x.s).FirstOrDefault().a;
            if (p == null)
            {
                p = autres.FirstOrDefault(a => a.Fenetres[0].Cle == f.Cle);
                if (p == null) { var i = Infos(f.Cle, f.Exe); autres.Add(p = new App1 { Id = i.Id, Nom = i.Nom, Cible = i.Cible, Icone = i.Icone }); }
            }
            p.Fenetres.Add(f);
        }
        foreach (var a in pins.Concat(autres)) a.Fenetres.Sort((x, y) => x.H.ToInt64().CompareTo(y.H.ToInt64()));
        foreach (var d in haut) if (d.Membres != null) d.Fenetres = d.Membres.SelectMany(m => m.Fenetres).ToList();
        autres.Sort((x, y) => Ordre(x).CompareTo(Ordre(y)));
        return (epingles ? haut : pins.Where(a => a.Fenetres.Count > 0)).Concat(autres).ToList();
    }
    static readonly Dictionary<string, int> _ordre = [];
    static int Ordre(App1 a) => _ordre.TryGetValue(a.Id, out var n) ? n : _ordre[a.Id] = _ordre.Count;

    /// <summary>Vrai si la première fenêtre posée sur la zone de la barre couvre tout l'écran (jeu, vidéo).</summary>
    public static bool PleinEcran(RECT ecran, RECT zone)
    {
        bool plein = false;
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || IsIconic(h)) return true;
            long ex = GetLong(h, -20).ToInt64();
            if ((ex & (0x80 | 0x20 | 0x08000000)) != 0) return true; // superpositions (NVIDIA, Medal, Discord)
            GetWindowThreadProcessId(h, out var pid);
            if (pid == _moi || !GetWindowRect(h, out var r) || !r.Touche(zone) || Voilee(h)) return true;
            var c = Classe(h);
            if (c is "Progman" or "WorkerW") return false; // le bureau : rien devant
            if (_ignorer.Contains(c)) return true;
            bool cadre = IsZoomed(h) && ((GetLong(h, -16).ToInt64() & 0xC00000) == 0xC00000 || (GetLong(h, -16).ToInt64() & 0x40000) != 0);
            plein = r.Contient(ecran) && !cadre;
            return false;
        }, IntPtr.Zero);
        return plein;
    }

    static bool Simple(IntPtr h, out RECT r)
    {
        r = default; if (!IsWindowVisible(h) || IsIconic(h) || (GetLong(h, -20).ToInt64() & (0x80 | 0x20 | 0x08000000)) != 0 || !GetWindowRect(h, out r)) return false; GetWindowThreadProcessId(h, out var pid); return pid != _moi && !Voilee(h) && !_ignorer.Contains(Classe(h));
    }
    /// <summary>Première fenêtre posée sur cette zone, ou zéro.</summary>
    public static IntPtr Devant(RECT z) { IntPtr t = IntPtr.Zero; EnumWindows((h, _) => { if (Classe(h) is "Progman") return false; if (!Simple(h, out var r) || !r.Touche(z)) return true; t = h; return false; }, IntPtr.Zero); return t; }
    /// <summary>Vrai si une fenêtre cache presque tout l'écran.</summary>
    public static bool Couvert(Ecran e) { bool c = false; EnumWindows((h, _) => { if (!Simple(h, out var r)) return true; long l = Math.Max(0, Math.Min(r.R, e.Zone.R) - Math.Max(r.L, e.Zone.L)), t = Math.Max(0, Math.Min(r.B, e.Zone.B) - Math.Max(r.T, e.Zone.T)); if (l * t < (long)e.Zone.W * e.Zone.H * 85 / 100) return true; c = true; return false; }, IntPtr.Zero); return c; }

    public static void Activer(IntPtr h)
    {
        if (IsIconic(h)) ShowWindowAsync(h, 9);
        var p = GetLastActivePopup(h);
        if (p == IntPtr.Zero || !IsWindowVisible(p)) p = h;
        if (!SetForegroundWindow(p)) SwitchToThisWindow(p, true);
    }
    public static void Reduire(IntPtr h) => PostMessage(h, 0x112, 0xF020, IntPtr.Zero);
    public static void Fermer(IntPtr h) => PostMessage(h, 0x112, 0xF060, IntPtr.Zero);
}
