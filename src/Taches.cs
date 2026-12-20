using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using static Barre.Natif;

namespace Barre;

/// <summary>Fenêtre classique dans le thème : barre de titre maison, corps libre.</summary>
class Fenetre : Window
{
    protected readonly Grid Corps = new(); protected readonly StackPanel Tete = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 0, 0, 0) };
    public Fenetre(string titre, double l, double h, bool agrandir = true)
    {
        Title = titre; Width = l; Height = h; Background = Theme.B(255, 24, 21, 21); FontFamily = Theme.Police; Foreground = Theme.Encre; UseLayoutRounding = true; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 52, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0, 0, 0, 1), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });
        var g = new Grid { RowDefinitions = { new RowDefinition { Height = new GridLength(58) }, new RowDefinition() } }; Content = g; var b = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 10, 10, 0) };
        void Bt(string i, Action a) { var ic = Theme.Icone(i, 15); ic.HorizontalAlignment = HorizontalAlignment.Center; var t = new Touche(new Grid { Children = { ic } }, 9) { Width = 42, Height = 32, Margin = new Thickness(2, 0, 0, 0) }; t.Clic += a; WindowChrome.SetIsHitTestVisibleInChrome(t, true); b.Children.Add(t); }
        Bt("moins", () => WindowState = WindowState.Minimized); if (agrandir) Bt("carre", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized); Bt("croix", Close); g.Children.Add(Tete); g.Children.Add(b); Grid.SetRow(Corps, 1); g.Children.Add(Corps); StateChanged += (_, _) => g.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0);
        SourceInitialized += (_, _) => { var w = new WindowInteropHelper(this).Handle; int un = 1, rond = 2, trait = 0x00453A38; DwmSetWindowAttribute(w, 20, ref un, 4); DwmSetWindowAttribute(w, 33, ref rond, 4); DwmSetWindowAttribute(w, 34, ref trait, 4); Identifier(w, "PrimeSyntax." + titre.Replace(" ", "")); };
    }
    protected static Touche Clic(FrameworkElement e, Action a) { var t = (Touche)e; t.Clic += a; WindowChrome.SetIsHitTestVisibleInChrome(t, true); return t; }
    /// <summary>Choix exclusifs sous forme de pastilles.</summary>
    protected static StackPanel Onglets(string[] noms, Action<int> a)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; for (int i = 0; i < noms.Length; i++) { int n = i; var t = Theme.Texte(noms[i], 14.5, i == 0 ? Theme.Encre : Theme.Doux); t.Margin = new Thickness(15, 0, 15, 1); var b = new Touche(t, 11) { Height = 36, Margin = new Thickness(0, 0, 4, 0), Actif = i == 0 }; WindowChrome.SetIsHitTestVisibleInChrome(b, true); b.Clic += () => { foreach (Touche x in p.Children) { x.Actif = x == b; ((TextBlock)x.Child).Foreground = x == b ? Theme.Encre : Theme.Doux; } a(n); }; p.Children.Add(b); }
        return p;
    }
    protected static ScrollViewer Defilant(UIElement e) { var s = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = e, Focusable = false }; s.Resources.Add(typeof(ScrollBar), Theme.Defile); return s; }
}

/// <summary>Liste des processus, lue d'un coup dans le noyau (comme le gestionnaire de Windows, sans ouvrir chaque processus).</summary>
static class Processus0
{
    public record Un(uint Pid, string Nom, long Temps, long Memoire, int Fils, int Session);
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int c, IntPtr p, int n, out int r);
    public static List<Un> Lire()
    {
        int n = 1 << 20; var l = new List<Un>(); IntPtr m = IntPtr.Zero;
        try
        {
            while (true) { m = Marshal.AllocHGlobal(n); int s = NtQuerySystemInformation(5, m, n, out var r); if (s == 0) break; Marshal.FreeHGlobal(m); m = IntPtr.Zero; if ((uint)s != 0xC0000004 || n > 1 << 26) return l; n = Math.Max(n * 2, r + 65536); }
            for (var p = m; ;)
            {
                int ln = Marshal.ReadInt16(p, 56); var nt = Marshal.ReadIntPtr(p, 64); uint pid = (uint)Marshal.ReadInt64(p, 80); if (pid != 0) l.Add(new Un(pid, nt == IntPtr.Zero ? "Système" : Marshal.PtrToStringUni(nt, ln / 2), Marshal.ReadInt64(p, 40) + Marshal.ReadInt64(p, 48), Marshal.ReadInt64(p, 8), Marshal.ReadInt32(p, 4), Marshal.ReadInt32(p, 100)));
                int s = Marshal.ReadInt32(p); if (s == 0) break; p += s;
            }
        }
        finally { if (m != IntPtr.Zero) Marshal.FreeHGlobal(m); }
        return l;
    }
}

class Taches : Fenetre
{
    class Groupe { public string Cle, Nom, Exe; public ImageSource Icone; public List<Processus0.Un> L = []; public double Cpu; public long Mem; public bool App; public Dictionary<uint, double> Par = []; }
    class Ligne { public Touche T; public TextBlock Nom, Nb, Cpu, Mem; public Image Im; public Border BCpu, BMem; public string Cle; public uint Pid; }
    readonly Dictionary<uint, long> _avant = []; DateTime _quand; readonly Dictionary<uint, string> _exes = []; readonly Dictionary<string, (string nom, ImageSource ic)> _noms = []; readonly Dictionary<string, Ligne> _lignes = []; readonly HashSet<string> _ouverts = [];
    readonly StackPanel _liste = new() { Margin = new Thickness(14, 0, 14, 14) }; readonly Grid _proc = new(), _perf = new(), _dem = new(); readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromMilliseconds(1400) }; readonly TextBox _q; readonly Touche _fin; readonly TextBlock _finT, _etat = Theme.Texte("", 13, Theme.Doux);
    string _tri = "cpu", _sel; uint _selPid; int _vue; bool _occupe; List<Groupe> _gr = []; readonly int _coeurs = Environment.ProcessorCount;

    public static int Principal()
    {
        using var seul = new Mutex(true, @"Local\PrimeSyntax.Barre.Taches" + (Atelier.Isole ? ".Essai" : ""), out bool premier);
        if (!premier) { for (var h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, null, "Gestionnaire des tâches")) != IntPtr.Zero;) if (Classe(h).StartsWith("HwndWrapper")) { if (IsIconic(h)) ShowWindow(h, 9); PremierPlan(h); } return 0; }
        var app = new Application(); SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(app.Dispatcher)); app.DispatcherUnhandledException += (_, e) => { Dossier.Journal("taches : " + e.Exception); e.Handled = true; }; Theme.Choisir(Config.Charger().Couleur); var f = new Taches(); f.Loaded += (_, _) => PremierPlan(new WindowInteropHelper(f).Handle); return app.Run(f);
    }
    public Taches() : base("Gestionnaire des tâches", 940, 720)
    {
        MinWidth = 720; MinHeight = 420; Tete.Children.Add(Onglets(["Processus", "Performances", "Démarrage"], i => { _vue = i; _proc.Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed; _perf.Visibility = i == 1 ? Visibility.Visible : Visibility.Collapsed; _dem.Visibility = i == 2 ? Visibility.Visible : Visibility.Collapsed; if (i == 2) Demarrage(); _ = Tic(); })); Tete.Margin = new Thickness(14, 0, 0, 0);
        Corps.Children.Add(_proc); Corps.Children.Add(_perf); Corps.Children.Add(_dem); _perf.Visibility = _dem.Visibility = Visibility.Collapsed;
        _proc.RowDefinitions.Add(new RowDefinition { Height = new GridLength(54) }); _proc.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) }); _proc.RowDefinitions.Add(new RowDefinition());
        _q = new TextBox { ContextMenu = null, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Theme.Encre, CaretBrush = Theme.Accent, SelectionBrush = Theme.Accent, FontSize = 14.5, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(40, 0, 10, 1) };
        var ind = Theme.Texte("Rechercher", 14.5, Theme.Doux); ind.Margin = new Thickness(43, 0, 0, 1); ind.IsHitTestVisible = false; var lo = Theme.Icone("loupe", 17); lo.Stroke = Theme.Doux; lo.HorizontalAlignment = HorizontalAlignment.Left; lo.Margin = new Thickness(14, 0, 0, 0); _q.TextChanged += (_, _) => { ind.Visibility = _q.Text == "" ? Visibility.Visible : Visibility.Hidden; Afficher(); };
        _finT = Theme.Texte("Terminer", 14.5, Theme.Nuit, true); _finT.Margin = new Thickness(20, 0, 20, 1); _fin = new Touche(_finT, 12) { Height = 42, Repos = Theme.Accent, Margin = new Thickness(10, 0, 0, 0) }; _fin.Peindre(); _fin.Clic += Terminer; DockPanel.SetDock(_fin, Dock.Right);
        _proc.Children.Add(new DockPanel { Margin = new Thickness(20, 2, 20, 10), Children = { _fin, new Border { CornerRadius = new CornerRadius(12), Background = Theme.Plein, Child = new Grid { Children = { lo, ind, _q } } } } });
        var ent = Colonnes(); ent.Margin = new Thickness(30, 0, 30, 0); void En(string t, int c, string cle) { var x = Theme.Texte(t, 13, Theme.Doux); x.HorizontalAlignment = c == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right; var b = new Border { Background = Theme.Rien, Child = x, Cursor = Cursors.Hand }; b.MouseLeftButtonUp += (_, _) => { _tri = cle; Afficher(); }; Grid.SetColumn(b, c); ent.Children.Add(b); }
        En("Nom", 0, "nom"); En("Processeur", 1, "cpu"); En("Mémoire", 2, "mem"); Grid.SetRow(ent, 1); _proc.Children.Add(ent); var s = Defilant(_liste); Grid.SetRow(s, 2); _proc.Children.Add(s); Perf();
        _t.Tick += (_, _) => _ = Tic(); _t.Start(); Loaded += (_, _) => _ = Tic(); PreviewKeyDown += (_, e) => { if (e.Key == Key.Delete && !_q.IsKeyboardFocused) Terminer(); else if (e.Key == Key.Escape) { if (_q.Text != "") _q.Text = ""; else Close(); } }; Finir();
    }
    static Grid Colonnes() => new() { ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = new GridLength(130) }, new ColumnDefinition { Width = new GridLength(150) } } };

    public async Task Tic()
    {
        if (_occupe) return; _occupe = true;
        try
        {
            Mesures.Relever(); if (_vue == 1) { Mesures.Reseau(); DessinerPerf(); } if (_vue != 0) return;
            var gr = await Task.Run(Relever); foreach (var g in gr) { if (!_noms.TryGetValue(g.Cle, out var n)) { if (g.Exe != null) { var a = Apps.PourExe(g.Exe); n = (a.Nom is { Length: > 0 } x ? x : g.Cle, a.Icone); } else n = (g.Cle, null); _noms[g.Cle] = n; } g.Nom = n.nom; g.Icone = n.ic; } _gr = gr; Afficher();
        }
        catch (Exception e) { Dossier.Journal("taches : " + e.Message); }
        finally { _occupe = false; }
    }
    List<Groupe> Relever()
    {
        var l = Processus0.Lire(); var t = DateTime.UtcNow; double d = (t - _quand).TotalMilliseconds * 10000 * _coeurs; bool ok = _quand != default; _quand = t; var gr = new Dictionary<string, Groupe>(); var fen = new HashSet<uint>(); EnumWindows((h, _) => { if (IsWindowVisible(h) && Natif.GetWindow(h, 4) == IntPtr.Zero && Titre(h).Length > 0 && !Voilee(h) && (GetLong(h, -20).ToInt64() & 0x80) == 0) { GetWindowThreadProcessId(h, out var p); fen.Add(p); } return true; }, IntPtr.Zero);
        foreach (var p in l)
        {
            if (!_exes.TryGetValue(p.Pid, out var exe) || exe != null && !exe.EndsWith(p.Nom, StringComparison.OrdinalIgnoreCase)) _exes[p.Pid] = exe = Processus(p.Pid).exe; var cle = (exe ?? p.Nom).ToLowerInvariant();
            if (!gr.TryGetValue(cle, out var g)) gr[cle] = g = new Groupe { Cle = exe == null ? p.Nom : cle, Exe = exe }; double c = ok && _avant.TryGetValue(p.Pid, out var av) && p.Temps >= av ? (p.Temps - av) / d * 100 : 0; _avant[p.Pid] = p.Temps; g.L.Add(p); g.Par[p.Pid] = c; g.Cpu += c; g.Mem += p.Memoire; g.App |= fen.Contains(p.Pid);
        }
        var v = l.Select(p => p.Pid).ToHashSet(); foreach (var k in _avant.Keys.Where(k => !v.Contains(k)).ToList()) { _avant.Remove(k); _exes.Remove(k); } return gr.Values.ToList();
    }
    void Afficher()
    {
        var q = Catalogue.Norme(_q.Text.Trim()); IEnumerable<Groupe> l = _gr; if (q != "") l = l.Where(g => Catalogue.Norme(g.Nom).Contains(q) || Catalogue.Norme(System.IO.Path.GetFileName(g.Exe ?? "")).Contains(q) || g.L.Any(p => p.Pid.ToString() == q));
        l = _tri == "nom" ? l.OrderByDescending(g => g.App).ThenBy(g => g.Nom, StringComparer.CurrentCultureIgnoreCase) : _tri == "mem" ? l.OrderByDescending(g => g.Mem) : l.OrderByDescending(g => Math.Round(g.Cpu, 1)).ThenByDescending(g => g.Mem);
        var veut = new List<Ligne>(); foreach (var g in l) { var li = Prendre(g.Cle, 0, g); veut.Add(li); Remplir(li, g.Nom, g.L.Count, g.Cpu, g.Mem, g.Icone); if (_ouverts.Contains(g.Cle) && g.L.Count > 1) foreach (var p in g.L.OrderByDescending(p => p.Memoire)) { var s = Prendre(g.Cle + "|" + p.Pid, p.Pid, g); veut.Add(s); Remplir(s, $"{p.Nom}   {p.Pid}", 1, g.Par.GetValueOrDefault(p.Pid), p.Memoire, null); } }
        for (int i = 0; i < veut.Count; i++) { if (i < _liste.Children.Count && _liste.Children[i] == veut[i].T) continue; if (veut[i].T.Parent != null) _liste.Children.Remove(veut[i].T); _liste.Children.Insert(i, veut[i].T); } while (_liste.Children.Count > veut.Count) _liste.Children.RemoveAt(_liste.Children.Count - 1); var viv = veut.Select(x => x.Cle).ToHashSet(); if (q == "") foreach (var k in _lignes.Keys.Where(k => !viv.Contains(k)).ToList()) _lignes.Remove(k); Finir();
    }
    Ligne Prendre(string cle, uint pid, Groupe g)
    {
        if (_lignes.TryGetValue(cle, out var l)) return l; var gr = Colonnes(); l = new Ligne { Cle = cle, Pid = pid, Nom = Theme.Texte("", pid == 0 ? 14.5 : 13.5, pid == 0 ? null : Theme.Doux), Nb = Theme.Texte("", 13, Theme.Doux), Cpu = Theme.Texte("", 14), Mem = Theme.Texte("", 14), Im = new Image { Width = 22, Height = 22, Margin = new Thickness(0, 0, 12, 0) } };
        var p = new DockPanel { Margin = new Thickness(pid == 0 ? 0 : 34, 0, 12, 0) }; if (pid == 0) p.Children.Add(l.Im); l.Nb.Margin = new Thickness(9, 0, 0, 0); p.Children.Add(l.Nom); p.Children.Add(l.Nb); gr.Children.Add(p);
        Border Fond(TextBlock t, int c) { t.HorizontalAlignment = HorizontalAlignment.Right; t.Margin = new Thickness(0, 0, 11, 1); var b = new Border { CornerRadius = new CornerRadius(8), Margin = new Thickness(6, 4, 0, 4), Child = t }; Grid.SetColumn(b, c); gr.Children.Add(b); return b; }
        l.BCpu = Fond(l.Cpu, 1); l.BMem = Fond(l.Mem, 2); gr.Margin = new Thickness(16, 0, 5, 0); l.T = new Touche(gr, 11) { Height = pid == 0 ? 42 : 34, Margin = new Thickness(0, 0, 0, 1) };
        l.T.Clic += () => { bool m = _sel == g.Cle && _selPid == pid; (_sel, _selPid) = (g.Cle, pid); if (pid == 0 && m) { if (!_ouverts.Remove(g.Cle)) _ouverts.Add(g.Cle); } Afficher(); }; l.T.ClicDroit += () => { (_sel, _selPid) = (g.Cle, pid); Finir(); Menu(); }; return _lignes[cle] = l;
    }
    void Remplir(Ligne l, string nom, int nb, double cpu, long mem, ImageSource ic)
    {
        l.Nom.Text = nom; l.Nb.Text = nb > 1 ? nb.ToString() : ""; l.Cpu.Text = cpu < .05 ? "0 %" : $"{cpu:0.0} %"; l.Mem.Text = Poids(mem); if (ic != null) l.Im.Source = ic; l.BCpu.Background = Teinte(cpu / 30); l.BMem.Background = Teinte(mem / 4e9); l.T.Actif = l.Pid == _selPid && (l.Pid != 0 || l.Cle == _sel) && _sel != null;
    }
    static string Poids(long o) => o >= 1L << 30 ? $"{o / 1073741824.0:0.0} Go" : $"{o / 1048576.0:0} Mo"; static Brush Teinte(double v) { v = Math.Clamp(v, 0, 1); var a = Theme.Accent.Color; return Theme.B((byte)(10 + Math.Sqrt(v) * 105), a.R, a.G, a.B); }
    void Finir() { bool v = _sel != null && _gr.Any(g => g.Cle == _sel); if (!v) _sel = null; _fin.IsEnabled = v; _fin.Repos = v ? Theme.Accent : Theme.Plein; _finT.Foreground = v ? Theme.Nuit : Theme.Doux; _fin.Peindre(); foreach (var l in _lignes.Values) l.T.Actif = v && l.Pid == _selPid && l.Cle.Split('|')[0] == _sel; }
    static readonly HashSet<string> Vitaux = ["csrss.exe", "wininit.exe", "winlogon.exe", "services.exe", "lsass.exe", "smss.exe", "dwm.exe", "système", "system", "registry"];
    List<Processus0.Un> Vises() { var g = _gr.FirstOrDefault(x => x.Cle == _sel); return g == null ? [] : _selPid != 0 ? g.L.Where(p => p.Pid == _selPid).ToList() : g.L; }
    void Terminer()
    {
        var refus = new List<uint>(); foreach (var p in Vises()) { if (Vitaux.Contains(p.Nom.ToLowerInvariant())) continue; try { using var x = Process.GetProcessById((int)p.Pid); x.Kill(); } catch (ArgumentException) { } catch { refus.Add(p.Pid); } }
        if (refus.Count > 0) try { Process.Start(new ProcessStartInfo("taskkill.exe", "/F " + string.Join(" ", refus.Take(60).Select(i => "/PID " + i))) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden }); } catch { } // Windows demande l'accord
        _sel = null; _selPid = 0; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) }; t.Tick += (_, _) => { t.Stop(); _ = Tic(); }; t.Start();
    }
    void Menu()
    {
        var g = _gr.FirstOrDefault(x => x.Cle == _sel); if (g == null) return; var m = new MenuF(); if (_selPid == 0 && g.L.Count > 1) m.Ajouter(_ouverts.Contains(g.Cle) ? "Réduire" : "Détailler", "liste", () => { if (!_ouverts.Remove(g.Cle)) _ouverts.Add(g.Cle); Afficher(); });
        if (g.Exe != null) { m.Ajouter("Emplacement du fichier", "dossier", () => { if (Atelier.Est("fichiers")) Fichiers.Ouvrir(System.IO.Path.GetDirectoryName(g.Exe), g.Exe); else MenusSys.Lancer("explorer.exe", $"/select,\"{g.Exe}\""); }); m.Ajouter("Propriétés", "info", () => Coquille.Windows(new WindowInteropHelper(this).Handle, [g.Exe], 0, 0, "properties")); m.Ajouter("Rechercher en ligne", "loupe", () => MenusSys.Lancer("https://www.google.com/search?q=" + Uri.EscapeDataString(System.IO.Path.GetFileName(g.Exe)))); }
        m.Ligne(); m.Ajouter("Terminer", "croix", Terminer, "Suppr", true, Theme.B(255, 0xFF, 0x7B, 0x8C)); GetCursorPos(out var p); m.Ouvrir(new Point(p.X, p.Y));
    }

    /* performances */
    readonly List<(Polyline l, Polygon f, TextBlock v, TextBlock d, Canvas c, Func<(List<double>, string, string)> lire)> _gfx = []; static readonly List<double> Res = [];
    void Perf()
    {
        var g = new UniformGrid { Rows = 2, Columns = 2, Margin = new Thickness(14, 0, 14, 14) }; _perf.Children.Add(g);
        void Carte(string nom, Func<(List<double>, string, string)> lire)
        {
            var v = Theme.Texte("", 26, null, true); var d = Theme.Texte("", 13.5, Theme.Doux); var c = new Canvas { ClipToBounds = true, Margin = new Thickness(0, 16, 0, 0) }; var l = new Polyline { Stroke = Theme.Accent, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round }; var f = new Polygon { Fill = Theme.Accent, Opacity = .14 }; c.Children.Add(f); c.Children.Add(l); v.HorizontalAlignment = HorizontalAlignment.Right;
            var t = new StackPanel { Children = { Theme.Texte(nom, 15, null, true), d } }; var h = new Grid { Children = { t, v } }; var p = new DockPanel { Margin = new Thickness(20, 16, 20, 18) }; DockPanel.SetDock(h, Dock.Top); p.Children.Add(h); p.Children.Add(c); g.Children.Add(new Border { CornerRadius = new CornerRadius(18), Background = Theme.Plein, Margin = new Thickness(6), Child = p }); _gfx.Add((l, f, v, d, c, lire));
        }
        Carte("Processeur", () => (Mesures.Cpu, $"{(Mesures.Cpu.Count > 0 ? Mesures.Cpu[^1] : 0):0} %", $"{Mesures.NomCpu} · {_coeurs} threads")); Carte("Carte graphique", () => (Mesures.Gpu, Mesures.GpuVal is { } x ? $"{x:0} %" : "", Mesures.NomGpu + (GpuTemp() is { } t ? $" · {t} °C" : "")));
        Carte("Mémoire", () => (Mesures.Ram, $"{(Mesures.Ram.Count > 0 ? Mesures.Ram[^1] : 0):0} %", $"{Mesures.RamGo:0.0} sur {Mesures.RamTotal:0} Go")); Carte("Réseau", () => { Res.Add(Mesures.Recu + Mesures.Envoye); if (Res.Count > Mesures.N) Res.RemoveAt(0); double m = Math.Max(1e5, Res.Max()); return (Res.Select(r => r / m * 100).ToList(), Mesures.Debit(Mesures.Recu), "Envoi " + Mesures.Debit(Mesures.Envoye)); });
    }
    void DessinerPerf()
    {
        foreach (var (l, f, v, d, c, lire) in _gfx) { var (s, a, b) = lire(); v.Text = a; d.Text = b; double w = c.ActualWidth, h = c.ActualHeight; if (w < 4 || s.Count < 2) continue; var p = new PointCollection(s.Select((y, i) => new Point(w - (s.Count - 1 - i) * w / (Mesures.N - 1), 2 + (h - 4) * (1 - Math.Clamp(y, 0, 100) / 100)))); l.Points = p; f.Points = new PointCollection(p.Prepend(new Point(p[0].X, h)).Append(new Point(w, h))); }
    }

    /* apps lancees au demarrage */
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Approuve = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
    void Demarrage()
    {
        _dem.Children.Clear(); var p = new StackPanel { Margin = new Thickness(20, 4, 20, 16) }; _dem.Children.Add(Defilant(p));
        void Une(string nom, string cmd, string cle, RegistryKey base_)
        {
            using var k = base_.OpenSubKey(Approuve + cle); bool on = k?.GetValue(nom) is not byte[] b || b.Length == 0 || (b[0] & 1) == 0, sys = base_ == Registry.LocalMachine; var exe = Lanceur.Couper(cmd ?? "").f; if (exe != null && !File.Exists(exe) && File.Exists(exe + ".exe")) exe += ".exe"; var a = File.Exists(exe) ? Apps.PourExe(exe) : null;
            var et = Theme.Texte(sys ? (on ? "Activé, pour tous les comptes" : "Désactivé") : on ? "Activé" : "Désactivé", 13.5, on ? Theme.Encre : Theme.Doux); et.Margin = new Thickness(12, 0, 16, 1); DockPanel.SetDock(et, Dock.Right); var d = new DockPanel { Margin = new Thickness(16, 0, 0, 0), Children = { et, new Image { Source = a?.Icone, Width = 24, Height = 24, Margin = new Thickness(0, 0, 14, 0) }, Theme.Texte(a?.Nom is { Length: > 0 } n ? n : nom.Replace(".lnk", ""), 14.5, on ? null : Theme.Doux) } };
            var t = new Touche(d, 13) { Height = 50, Repos = Theme.Plein, Margin = new Thickness(0, 0, 0, 5), IsEnabled = !sys }; t.Peindre(); t.Clic += () => { using var w = Registry.CurrentUser.CreateSubKey(Approuve + cle); var v = new byte[12]; v[0] = (byte)(on ? 3 : 2); if (on) BitConverter.GetBytes(DateTime.Now.ToFileTime()).CopyTo(v, 4); w.SetValue(nom, v, RegistryValueKind.Binary); Demarrage(); }; p.Children.Add(t);
        }
        foreach (var b in new[] { Registry.CurrentUser, Registry.LocalMachine }) { using var k = b.OpenSubKey(Run); if (k != null) foreach (var n in k.GetValueNames().Where(n => n != "").Order()) Une(n, k.GetValue(n) as string, "Run", b); }
        foreach (var f in Directory.GetFiles(Environment.GetFolderPath(Environment.SpecialFolder.Startup)).Where(f => !f.EndsWith(".ini"))) { string c = f; try { if (f.EndsWith(".lnk")) { dynamic w = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); c = w.CreateShortcut(f).TargetPath; } } catch { } Une(System.IO.Path.GetFileName(f), c, "StartupFolder", Registry.CurrentUser); }
    }
}
