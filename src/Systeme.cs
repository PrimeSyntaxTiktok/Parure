using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Barre.Natif;

namespace Barre;

static class Dossier
{
    public static readonly string Chemin = Environment.GetEnvironmentVariable("BARRE_DATA") is { Length: > 0 } d ? d
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Barre");
    public static string Fichier(string n) { Directory.CreateDirectory(Chemin); return Path.Combine(Chemin, n); }
    public static void Journal(string t)
    {
        try
        {
            var f = Fichier("journal.txt");
            if (File.Exists(f) && new FileInfo(f).Length > 300_000) File.Delete(f);
            File.AppendAllText(f, $"{DateTime.Now:dd/MM HH:mm:ss.fff}  {t}\r\n");
        }
        catch { }
    }
}

public class Epingle { public string Id { get; set; } public string Nom { get; set; } /* apps d'un dossier */ [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public List<Epingle> Dans { get; set; } }

public class Config
{
    public string Style { get; set; } = "flottante";
    public bool Haut { get; set; }
    public int Taille { get; set; } = 64;
    public int Opacite { get; set; } = 62;
    public bool Explorateur { get; set; } = true;
    public int Veille { get; set; } = 10;
    public string Couleur { get; set; } = "#FF8F45";
    public List<Epingle> Epingles { get; set; }
    public List<string> Demarrer { get; set; }
    public List<string> Jeux { get; set; }
    public bool MajAuto { get; set; } = true;
    public bool Escamote { get; set; } = true;
    public bool IlotJeu { get; set; } = true;
    public string Autres { get; set; } = "complete"; // barre des autres ecrans : complete, simple (apps et heure), aucune
    public int Arrondi { get; set; } = 16;
    public bool HaloLarge { get; set; }
    public bool SurvolDevant { get; set; }
    public List<string> Coins { get; set; } = ["bureaux", "", "", "bureau"];
    public string Vivant { get; set; } = "vagues";
    public string VivantVideo { get; set; }
    public string Papier { get; set; } // fond fixe : theme ou image de l'utilisateur
    public Dictionary<string, string> FondEcrans { get; set; } = new(); // choix propre a un ecran ("t:", "i:", "a:")
    public int NuitDe { get; set; } = 21;
    public int NuitA { get; set; } = 7;
    public int NuitForce { get; set; } = 40;
    public bool SourisOnde { get; set; } = true;
    public bool SourisCtrl { get; set; } = true;
    public bool Compteur { get; set; }

    public static Config Charger()
    {
        try { return JsonSerializer.Deserialize<Config>(File.ReadAllText(Dossier.Fichier("reglages.json"))) ?? new(); }
        catch { return new(); }
    }
    public void Enregistrer()
    {
        try
        {
            var f = Dossier.Fichier("reglages.json");
            File.WriteAllText(f + ".tmp", JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(f + ".tmp", f, true);
        }
        catch (Exception e) { Dossier.Journal("enregistrement : " + e.Message); }
    }
}

public class Ecran
{
    internal IntPtr H; internal RECT Zone; internal bool Principal; internal double Echelle;
    internal static List<Ecran> Tous()
    {
        var l = new List<Ecran>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr m, IntPtr dc, ref RECT r, IntPtr p) =>
        {
            var i = new MONITORINFO { cb = Marshal.SizeOf<MONITORINFO>() };
            GetMonitorInfo(m, ref i); GetDpiForMonitor(m, 0, out var x, out _);
            l.Add(new Ecran { H = m, Zone = i.Ecran, Principal = (i.Flags & 1) != 0, Echelle = x / 96.0 });
            return true;
        }, IntPtr.Zero);
        return l;
    }
}

/// <summary>Masque la barre Windows et la rend, quoi qu'il arrive.</summary>
static class BarreWindows
{
    const uint ABM_GETSTATE = 4, ABM_SETSTATE = 10;
    static string Temoin => Dossier.Fichier("barre-windows-masquee.txt");
    static IntPtr _hook; static EventProc _proc; // garder la reference
    public static bool Masquee { get; private set; }

    static bool EstPlateau(IntPtr h) { var t = new System.Text.StringBuilder(32); GetWindowText(h, t, 32); return t.ToString() == Plateau.Titre; }
    /// <summary>La barre de l'explorateur, jamais la fenêtre de réception des icônes de l'app.</summary>
    public static IntPtr Vraie() { var h = IntPtr.Zero; while ((h = FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero) if (!EstPlateau(h)) break; return h; }
    static uint _pid;
    /// <summary>Vrai une seule fois après un redémarrage de l'explorateur.</summary>
    public static bool ExplorateurChange() { GetWindowThreadProcessId(Vraie(), out var p); if (p == 0 || p == _pid) return false; _pid = p; return true; }

    public static List<IntPtr> Fenetres()
    {
        var l = new List<IntPtr>();
        foreach (var c in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
            for (var h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, c, null)) != IntPtr.Zero;) if (!EstPlateau(h)) l.Add(h);
        return l;
    }
    static APPBARDATA D() => new() { cb = Marshal.SizeOf<APPBARDATA>(), hWnd = Vraie() };

    public static void Masquer()
    {
        var d = D();
        if (!File.Exists(Temoin)) File.WriteAllText(Temoin, Plateau.Demander(ABM_GETSTATE, ref d).ToString());
        d.lParam = 1; Plateau.Demander(ABM_SETSTATE, ref d);
        Masquee = true;
        Surveiller(); Verifier();
    }
    static void Surveiller()
    {
        if (_hook != IntPtr.Zero) UnhookWinEvent(_hook);
        GetWindowThreadProcessId(Vraie(), out var pid);
        _proc = (k, ev, h, obj, ch, t, tm) => { if (obj == 0 && Masquee && Classe(h) is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" && Masquee) ShowWindow(h, 0); };
        _hook = SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, _proc, pid, 0, 0);
    }
    public static void Verifier() { if (Masquee) foreach (var h in Fenetres()) if (IsWindowVisible(h)) ShowWindow(h, 0); }
    public static void ExplorateurRelance() { if (Masquee) Masquer(); }

    public static void Rendre()
    {
        Masquee = false;
        if (_hook != IntPtr.Zero) { UnhookWinEvent(_hook); _hook = IntPtr.Zero; }
        if (!File.Exists(Temoin)) return;
        var d = D();
        d.lParam = int.TryParse(File.ReadAllText(Temoin), out var e) ? e : 0;
        Plateau.Demander(ABM_SETSTATE, ref d);
        foreach (var h in Fenetres()) ShowWindow(h, 8);
        File.Delete(Temoin);
        Dossier.Journal("barre Windows rendue");
    }

    /// <summary>Processus gardien : attend la fin de l'app et rend la barre si elle ne l'a pas fait.</summary>
    public static void Garder(int pid)
    {
        var debut = DateTime.Now; try { Process.GetProcessById(pid).WaitForExit(); } catch { }
        var fin = Dossier.Fichier("fin-session"); Thread.Sleep(300);
        // fermeture de Windows : la barre d'origine reste masquee pour ne pas reapparaitre a la prochaine ouverture
        if (File.Exists(fin)) { Thread.Sleep(25000); File.Delete(fin); Native_("fermeture de session annulee"); return; }
        var m = Dossier.Fichier("en-marche"); try { if (!File.Exists(m) || File.ReadAllText(m) != pid.ToString()) return; } catch { return; } // arret demande, ou deja remplace par un autre
        if (DateTime.Now - debut > TimeSpan.FromSeconds(60)) { Native_("arret anormal : relance"); return; }
        Dossier.Journal("arret anormal au demarrage : le gardien rend l'interface de Windows"); Bulles.Rendre(); Plan.Rendre(); Ancrage.Rendre(); Dialogues.Rendre(); Nuit.Rendre(); if (File.Exists(Temoin)) { Rendre(); Bureau.RemettreApresRetour(); }
        static void Native_(string t) { Dossier.Journal(t); Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--fond") { UseShellExecute = false }); }
    }

    static AutomationElement Uia() => AutomationElement.FromHandle(Vraie());

    /// <summary>Liste des apps épinglées dans la barre Windows, dans l'ordre.</summary>
    public static List<Epingle> Epingles()
    {
        var l = new List<Epingle>();
        try
        {
            foreach (AutomationElement e in Uia().FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ClassNameProperty, "Taskbar.TaskListButtonAutomationPeer")))
            {
                var id = e.Current.AutomationId; var nom = e.Current.Name;
                if (id.StartsWith("Appid: ") && (nom.EndsWith("épinglé") || nom.EndsWith("pinned"))) l.Add(new Epingle { Id = id[7..] });
            }
        }
        catch (Exception e) { Dossier.Journal("lecture des epingles : " + e.Message); }
        if (l.Count == 0) l.Add(new Epingle { Id = "Microsoft.Windows.Explorer" });
        return l;
    }
}

/// <summary>Fond d'écran flouté, utilisé derrière la barre et les panneaux.</summary>
static class Fond
{
    [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")] class Bureau { }
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper
    {
        void SetWallpaper();
        [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string m, [MarshalAs(UnmanagedType.LPWStr)] out string f);
        [PreserveSig] int GetMonitorDevicePathAt(uint i, [MarshalAs(UnmanagedType.LPWStr)] out string m);
        [PreserveSig] int GetMonitorDevicePathCount(out uint n);
        [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string m, out RECT r);
    }

    internal static List<(string cle, RECT r)> Faux; // essais
    /// <summary>Écrans connus de Windows pour le fond : chemin du moniteur et rectangle.</summary>
    public static List<(string cle, RECT r)> Moniteurs()
    {
        if (Faux != null) return Faux; if (Flottant.Fige is { } fi) return [("fige", fi.Zone)]; var l = new List<(string, RECT)>();
        try { var d = (IDesktopWallpaper)new Bureau(); d.GetMonitorDevicePathCount(out var n); for (uint i = 0; i < n; i++) if (d.GetMonitorDevicePathAt(i, out var m) == 0 && d.GetMonitorRECT(m, out var r) == 0 && r.W > 0) l.Add((m, r)); Marshal.ReleaseComObject(d); }
        catch (Exception e) { Dossier.Journal("ecrans du fond : " + e.Message); }
        return l;
    }
    /// <summary>Clé de l'écran qui occupe cette zone.</summary>
    public static string Cle(RECT z) => Moniteurs().FirstOrDefault(m => m.r.L == z.L && m.r.T == z.T).cle;

    public static string Fichier(RECT ecran)
    {
        string f = null;
        try
        {
            var d = (IDesktopWallpaper)new Bureau();
            d.GetMonitorDevicePathCount(out var n);
            for (uint i = 0; i < n; i++)
                if (d.GetMonitorDevicePathAt(i, out var m) == 0 && d.GetMonitorRECT(m, out var r) == 0 && r.L == ecran.L && r.T == ecran.T) d.GetWallpaper(m, out f);
            Marshal.ReleaseComObject(d);
        }
        catch (Exception e) { Dossier.Journal("fond : " + e.Message); }
        if (File.Exists(f)) return f;
        var t = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
        return File.Exists(t) ? t : null;
    }

    static readonly Dictionary<string, (string cle, BitmapSource b)> _flous = [];
    /// <summary>Comme Flou, en gardant le résultat tant que le fond ne change pas.</summary>
    public static BitmapSource FlouDe(RECT ecran)
    {
        var f = Fichier(ecran); var cle = f == null ? "" : f + File.GetLastWriteTimeUtc(f).Ticks; var z = ecran.ToString();
        if (!_flous.TryGetValue(z, out var x) || x.cle != cle) _flous[z] = x = (cle, Flou(ecran)); return x.b;
    }
    public static BitmapSource Flou(RECT ecran)
    {
        const int W = 240; int H = Math.Max(1, W * ecran.H / Math.Max(1, ecran.W));
        var px = new byte[W * H * 4];
        try
        {
            if (Fichier(ecran) is { } f)
            {
                var b = new BitmapImage();
                b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreImageCache; b.DecodePixelWidth = W * 2; b.UriSource = new Uri(f); b.EndInit();
                double e = Math.Max((double)W / b.PixelWidth, (double)H / b.PixelHeight);
                var t = new FormatConvertedBitmap(new TransformedBitmap(b, new ScaleTransform(e, e)), PixelFormats.Bgr32, null, 0);
                int w = Math.Min(W, t.PixelWidth), h = Math.Min(H, t.PixelHeight);
                t.CopyPixels(new System.Windows.Int32Rect((t.PixelWidth - w) / 2, (t.PixelHeight - h) / 2, w, h), px, W * 4, 0);
            }
        }
        catch (Exception e) { Dossier.Journal("flou : " + e.Message); }
        for (int i = 0; i < 3; i++) { Passe(px, W, H, 4, W * 4, 5); Passe(px, H, W, W * 4, 4, 5); }
        for (int i = 0; i < px.Length; i += 4)
        {
            double g = px[i] * .11 + px[i + 1] * .59 + px[i + 2] * .3;
            for (int c = 0; c < 3; c++) px[i + c] = (byte)Math.Clamp(g + (px[i + c] - g) * 1.5, 0, 255);
        }
        var s = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgr32, null, px, W * 4); s.Freeze();
        return s;
    }
    // flou moyen sur une direction
    static void Passe(byte[] p, int n, int lignes, int pas, int saut, int r)
    {
        var o = new int[n];
        for (int l = 0; l < lignes; l++) for (int c = 0; c < 3; c++)
            {
                int b = l * saut + c, s = 0;
                int V(int i) => p[b + Math.Clamp(i, 0, n - 1) * pas];
                for (int i = -r; i <= r; i++) s += V(i);
                for (int i = 0; i < n; i++) { o[i] = s / (2 * r + 1); s += V(i + r + 1) - V(i - r); }
                for (int i = 0; i < n; i++) p[b + i * pas] = (byte)o[i];
            }
    }
}
