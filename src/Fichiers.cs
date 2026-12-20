using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using static Barre.Natif;
using Path = System.IO.Path;

namespace Barre;

/// <summary>Explorateur de fichiers : processus à part, pour qu'un souci n'atteigne jamais la barre.</summary>
static class Fichiers
{
    static readonly string Iso = string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BARRE_DATA")) ? "" : ".Essai";
    static readonly string Version = "." + typeof(Fichiers).Assembly.GetName().Version; // apres une mise a jour, les fenetres de l'ancienne version finissent leur vie a part
    static string Tuyau => "PrimeSyntax.Barre.Fichiers" + Iso + Version + "." + Process.GetCurrentProcess().SessionId;
    public static string Laisser => @"Local\PrimeSyntax.Barre.Laisser" + Iso;
    public static readonly List<Exploreur> Ouvertes = []; public static Memoire M;
    static DispatcherTimer _fin; static bool _chaud;

    /// <summary>Demande l'ouverture d'un dossier, depuis la barre ou un autre processus.</summary>
    public static void Ouvrir(string chemin, string choix = null) => Task.Run(() =>
    {
        try { if (Envoyer(chemin, choix)) return; var p = new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false }; p.ArgumentList.Add("--fichiers"); p.ArgumentList.Add(chemin); if (choix != null) p.ArgumentList.Add(choix); Process.Start(p); }
        catch (Exception e) { Dossier.Journal("fichiers : " + e.Message); }
    });
    public static bool Envoyer(string chemin, string choix)
    {
        try { using var t = new NamedPipeClientStream(".", Tuyau, PipeDirection.Out, PipeOptions.CurrentUserOnly); t.Connect(120); var b = Encoding.UTF8.GetBytes(chemin + "\n" + choix); t.Write(b); t.Flush(); return true; } catch { return false; }
    }

    public static int Principal(string[] a)
    {
        var chemin = a.Length > 1 ? a[1] : "accueil:"; var choix = a.Length > 2 ? a[2] : null;
        using var seul = new Mutex(true, @"Local\PrimeSyntax.Barre.Fichiers" + Iso + Version, out bool premier);
        if (!premier) { for (int i = 0; i < 30; i++) { if (Envoyer(chemin, choix)) return 0; Thread.Sleep(100); } return 1; }
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
        app.DispatcherUnhandledException += (_, e) => { Dossier.Journal("fichiers : " + e.Exception); e.Handled = true; };
        Coquille.MenusSombres(); M = Memoire.Charger(); Theme.Choisir(Config.Charger().Couleur);
        _fin = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) }; _fin.Tick += (_, _) => { if (Ouvertes.Count > 0) return; if (Perime()) app.Shutdown(); else if (Mutex.TryOpenExisting(@"Local\PrimeSyntax.Barre" + Iso, out var barre)) barre.Dispose(); else app.Shutdown(); }; _fin.Start(); // reste pret tant que la barre tourne
        new Thread(Ecouter) { IsBackground = true, Name = "tuyau" }.Start();
        app.Dispatcher.BeginInvoke(() => Montrer(chemin, choix)); app.Run(); return 0;
    }
    /// <summary>Vrai quand une version plus récente a été installée pendant que ces fenêtres étaient ouvertes.</summary>
    public static bool Perime()
    {
        try { return string.Equals(Path.GetDirectoryName(Environment.ProcessPath), Atelier.Maison, StringComparison.OrdinalIgnoreCase) && File.Exists(Atelier.Exe) && new Version(FileVersionInfo.GetVersionInfo(Atelier.Exe).FileVersion) > typeof(Fichiers).Assembly.GetName().Version; } catch { return false; }
    }
    public static void Renouveler(List<string> l) { foreach (var c in l) { var p = new ProcessStartInfo(Atelier.Exe) { UseShellExecute = false }; p.ArgumentList.Add("--fichiers"); p.ArgumentList.Add(c); Process.Start(p); } }
    static void Ecouter()
    {
        while (true)
            try
            {
                using var t = new NamedPipeServerStream(Tuyau, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly); t.WaitForConnection();
                using var r = new StreamReader(t, Encoding.UTF8); var l = r.ReadToEnd().Split('\n'); Application.Current.Dispatcher.BeginInvoke(() => Montrer(l[0], l.Length > 1 && l[1].Length > 0 ? l[1] : null));
            }
            catch (Exception e) { Dossier.Journal("tuyau : " + e.Message); Thread.Sleep(500); }
    }
    /// <summary>Passe devant les autres fenêtres, même si Windows n'a donné que le clavier.</summary>
    static void Monter(IntPtr h) { if ((GetLong(h, -20).ToInt64() & 8) != 0) return; SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x4013); SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, 0x4013); }
    public static void Montrer(string chemin, string choix)
    {
        Atelier.Lire(); if (chemin == "veille:") { if (Ouvertes.Count == 0) { var v = new Exploreur(); v.Onglet("accueil:"); v.Close(); } if (!_chaud) { _chaud = true; Task.Delay(6000).ContinueWith(_ => Application.Current?.Dispatcher.BeginInvoke(MenuComplet.Chauffer)); } return; }
        if (chemin == "couleur:") { Theme.Choisir(Config.Charger().Couleur); foreach (var o in Ouvertes) o.InvalidateVisual(); return; }
        if (chemin == "quitter:") { if (Ouvertes.Count == 0) Application.Current.Shutdown(); return; }
        var f = chemin.Contains(':') && !chemin.StartsWith("accueil") ? Ouvertes.FirstOrDefault(x => Coquille.Pareil(x.Page?.Chemin, chemin)) : null;
        if (f != null) { if (choix != null) f.Page.Aller(chemin, [choix], false); }
        else { f = new Exploreur(); Ouvertes.Add(f); f.Closed += (_, _) => { Ouvertes.Remove(f); }; f.Onglet(chemin, choix); f.Show(); }
        if (f.WindowState == WindowState.Minimized) f.WindowState = WindowState.Normal; f.Activate(); var h = new WindowInteropHelper(f).Handle; PremierPlan(h); Monter(h);
        foreach (int ms in new[] { 250, 800 }) Task.Delay(ms).ContinueWith(_ => { if (GetForegroundWindow() == h) Monter(h); }); // la fenêtre de Windows qui se ferme peut en remonter une autre
    }
}

class VueDossier { public string Mode { get; set; } public string Tri { get; set; } = "nom"; public bool Inverse { get; set; } }
class Memoire
{
    public double Largeur { get; set; } = 1180; public double Hauteur { get; set; } = 740; public bool Max { get; set; } public bool Caches { get; set; } public bool Apercu { get; set; }
    public List<string> Epingles { get; set; } public Dictionary<string, VueDossier> Vues { get; set; } = new();
    public static Memoire Charger()
    {
        Memoire m; try { m = JsonSerializer.Deserialize<Memoire>(File.ReadAllText(Dossier.Fichier("fichiers.json"))) ?? new(); } catch { m = new(); }
        if (m.Epingles == null)
        {
            var u = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            m.Epingles = new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.MyMusic }.Select(Environment.GetFolderPath).ToList();
            m.Epingles.Insert(1, Path.Combine(u, "Downloads")); m.Epingles = m.Epingles.Where(Directory.Exists).ToList();
        }
        return m;
    }
    public void Enregistrer()
    {
        try { var f = Dossier.Fichier("fichiers.json"); File.WriteAllText(f + ".tmp", JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); File.Move(f + ".tmp", f, true); } catch (Exception e) { Dossier.Journal("fichiers.json : " + e.Message); }
    }
}

/// <summary>Menu dans le thème, ouvert sous la souris.</summary>
class MenuF : Couche
{
    readonly StackPanel _p = new() { Margin = new Thickness(6), MinWidth = 230 }; readonly ScrollViewer _s; bool _ferme; public static MenuF Actuel; public event Action Parti; public bool Serre;
    readonly MenuF _parent; MenuF _enfant; Touche _ligneEnfant; DispatcherTimer _attente; int _sel = -1; readonly List<(Touche t, Action a, bool sous)> _l = [];
    public MenuF() : this(null) { }
    MenuF(MenuF parent) : base(parent == null)
    {
        _parent = parent; _s = new ScrollViewer { Content = _p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }; _s.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), Theme.Defile);
        Content = new Border { Background = Theme.B(0xFB, 0x23, 0x1E, 0x1E), BorderBrush = Theme.B(0x30, 255, 255, 255), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Child = _s, SnapsToDevicePixels = true };
        if (parent != null) return; Deactivated += (_, _) => Fermer(); PreviewKeyDown += (_, e) => { e.Handled = true; var m = this; while (m._enfant != null && m._enfant._sel >= 0) m = m._enfant; m.Clavier0(e.Key); };
    }
    MenuF Racine => _parent?.Racine ?? this;
    void Clavier0(Key k)
    {
        if (k == Key.Escape) { if (_parent != null) _parent.FermerEnfant(); else Fermer(); } else if (k == Key.Left && _parent != null) _parent.FermerEnfant();
        else if (k is Key.Down or Key.Up) { int n = _l.Count, s = _sel; if (n == 0) return; for (int i = 0; i < n; i++) { s = ((s < 0 && k == Key.Up ? n : s) + (k == Key.Down ? 1 : -1) + n) % n; if (_l[s].t.IsEnabled) break; } Choisir(s); _l[s].t.BringIntoView(); }
        else if (_sel >= 0 && (k is Key.Enter or Key.Space || k == Key.Right && _l[_sel].sous)) { var x = _l[_sel]; x.a(); if (x.sous) _aller = true; }
    }
    bool _aller; // le clavier entre dans le sous-menu des qu'il est la
    void Choisir(int s) { if (_sel >= 0 && _sel < _l.Count) _l[_sel].t.Actif = false; _sel = s; if (s >= 0) _l[s].t.Actif = true; }
    void FermerEnfant() { _attente?.Stop(); _enfant?.Fermer(); _enfant = null; if (_ligneEnfant != null) { _ligneEnfant.Actif = false; _ligneEnfant = null; if (_sel >= 0) _l[_sel].t.Actif = true; } }
    public void Fermer() { if (_ferme) return; _ferme = true; FermerEnfant(); if (Actuel == this) Actuel = null; Dispatcher.BeginInvoke(Close); Parti?.Invoke(); }
    public void Ligne() { if (_p.Children.Count > 0 && _p.Children[^1] is Touche) _p.Children.Add(new Border { Height = 1, Background = Theme.Trait, Margin = new Thickness(10, Serre ? 4 : 5, 10, Serre ? 4 : 5) }); }
    Touche Rangee(string t, string icone, string cle, bool actif, Brush b, ImageSource img, bool gras, bool sous, Action a)
    {
        bool grande = img != null && t == ""; FrameworkElement i = img != null ? new Image { Source = img, Width = grande ? ((System.Windows.Media.Imaging.BitmapSource)img).PixelWidth : 18, Height = grande ? ((System.Windows.Media.Imaging.BitmapSource)img).PixelHeight : 18, Stretch = Stretch.Uniform } : icone == null ? new Border { Width = 18 } : Theme.Icone(icone, 18); if (i is System.Windows.Shapes.Path s) s.Stroke = b ?? Theme.Encre;
        var d = new DockPanel { Margin = new Thickness(11, 0, 12, 0) }; d.Children.Add(i); if (cle != null) { var k = Theme.Texte(cle, 12, Theme.Doux); k.Margin = new Thickness(24, 0, 0, 0); DockPanel.SetDock(k, Dock.Right); d.Children.Add(k); } if (sous) { var f = Theme.Icone("droite", 13); f.Stroke = Theme.Doux; f.Margin = new Thickness(24, 0, -4, 0); DockPanel.SetDock(f, Dock.Right); d.Children.Add(f); }
        var tx = Theme.Texte(t, 13.5, b, gras); tx.Margin = new Thickness(11, 0, 8, 1); tx.MaxWidth = 320; d.Children.Add(tx); var l = new Touche(d, 9) { Height = Serre ? 30 : 34, Opacity = actif ? 1 : .4, IsEnabled = actif }; l.Clic += a; _l.Add((l, a, sous)); int n = _l.Count - 1; l.MouseEnter += (_, _) => { Choisir(-1); _sel = n; if (_ligneEnfant != l) FermerEnfant(); }; _p.Children.Add(l); return l;
    }
    public void Ajouter(string t, string icone, Action a, string cle = null, bool actif = true, Brush b = null, ImageSource img = null, bool gras = false) => Rangee(t, icone, cle, actif, b, img, gras, false, () => { var r = Racine; r.Fermer(); r.Dispatcher.BeginInvoke(a, DispatcherPriority.Input); });
    /// <summary>Ligne qui ouvre un autre menu à côté, rempli au moment où on passe dessus.</summary>
    public void Sous(string t, string icone, ImageSource img, Func<MenuF, Task> remplir, bool actif = true)
    {
        Touche l = null; async void Montrer()
        {
            if (_ligneEnfant == l || _ferme) return; FermerEnfant(); var m = new MenuF(this); _enfant = m; _ligneEnfant = l; l.Actif = true;
            try { await remplir(m); } catch (Exception e) { Dossier.Journal("sous-menu : " + e.Message); } if (m._ferme || _ferme || m._l.Count == 0) return; var p = l.PointToScreen(new Point(0, 0)); var q = l.PointToScreen(new Point(l.ActualWidth, 0)); m.Placer(new Point(q.X + 4, p.Y - 7), p.X - 4); if (_aller) { _aller = false; m.Choisir(0); }
        }
        l = Rangee(t, icone, null, actif, null, img, false, true, Montrer); l.MouseEnter += (_, _) => { _attente?.Stop(); _attente = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) }; _attente.Tick += (_, _) => { _attente.Stop(); if (l.IsMouseOver) Montrer(); }; _attente.Start(); };
    }
    public void Ouvrir(Point p) { Actuel?.Fermer(); Actuel = this; Placer(p, null); if (Flottant.Fige != null) return; Activate(); PremierPlan(H); }
    void Placer(Point p, double? gauche)
    {
        if (_p.Children.Count > 0 && _p.Children[^1] is Border and not Touche) _p.Children.RemoveAt(_p.Children.Count - 1);
        var e = Flottant.Fige ?? Ecran.Tous().FirstOrDefault(x => p.X >= x.Zone.L && p.X < x.Zone.R && p.Y >= x.Zone.T && p.Y < x.Zone.B) ?? Ecran.Tous()[0]; if (gauche is { } g0 && Flottant.Fige == null) e = Ecran.Tous().FirstOrDefault(x => g0 >= x.Zone.L && g0 < x.Zone.R && p.Y >= x.Zone.T - 20 && p.Y < x.Zone.B) ?? e;
        var c = (FrameworkElement)Content; _s.MaxHeight = e.Zone.H / e.Echelle - 18; c.Measure(new Size(2000, 4000)); int w = (int)Math.Ceiling((c.DesiredSize.Width + 6) * e.Echelle), h = (int)Math.Ceiling(c.DesiredSize.Height * e.Echelle);
        int x = (int)Math.Max(e.Zone.L + 8, gauche is { } g && p.X + w + 8 > e.Zone.R ? g - w : Math.Min(p.X, e.Zone.R - w - 8)), y = p.Y + h + 8 <= e.Zone.B ? (int)p.Y : gauche == null && p.Y - h >= e.Zone.T + 8 ? (int)p.Y - h : Math.Max(e.Zone.T + 8, e.Zone.B - h - 8);
        c.Opacity = 0; Show(); Poser(new RECT { L = x, T = y, R = x + w, B = y + h }); Theme.Anime(c, OpacityProperty, 1, 110);
    }
}

/// <summary>Un onglet : son dossier, son historique et son contenu.</summary>
class Page
{
    public readonly Exploreur F; public string Chemin = ""; public string Titre = ""; public readonly Vue V = new(); public FrameworkElement Contenu; public string Cherche = ""; public string Message;
    readonly List<(string p, double y)> _avant = [], _apres = []; FileSystemWatcher _guet; readonly DispatcherTimer _maj; Lot _lot = new(); CancellationTokenSource _rech; int _tour; public bool Occupe;
    public bool PeutReculer => _avant.Count > 0; public bool PeutAvancer => _apres.Count > 0;
    public bool Reel => Path.IsPathRooted(Chemin);
    public Page(Exploreur f)
    {
        F = f; _maj = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; _maj.Tick += (_, _) => { _maj.Stop(); if (Cherche == "") _ = Charger(true, null); };
        V.Ouvrir += F.OuvrirElem; V.OuvrirOnglet += e => F.Onglet(e.Chemin, null, false); V.Menu += p => F.MenuContenu(p); V.Selection += () => F.Etat(this); V.Trier += k => { var v = Vue0(); v.Inverse = v.Tri == k ? !v.Inverse : k is "date" or "taille"; v.Tri = k; AppliquerVue(v); };
        V.Depot += (l, d, m) => F.Transferer(l, d, m); V.Renomme += F.Renommer;
    }
    VueDossier Vue0() => new() { Mode = V.Mode, Tri = V.Tri, Inverse = V.Inverse };
    public void AppliquerVue(VueDossier v)
    {
        (V.Mode, V.Tri, V.Inverse) = (v.Mode, v.Tri, v.Inverse); if (Reel) { Fichiers.M.Vues[Chemin.ToLowerInvariant()] = v; if (Fichiers.M.Vues.Count > 400) Fichiers.M.Vues.Remove(Fichiers.M.Vues.Keys.First()); }
        foreach (var e in V.L) e.T1 = e.T2 = e.T3 = e.T4 = null; V.Poser(Elem.Trier(V.L, V.Tri, V.Inverse), true); F.Barre();
    }
    public void Aller(string p, IEnumerable<string> choix = null, bool noter = true)
    {
        p = p.Length == 2 && p[1] == ':' ? p + "\\" : p.Length > 3 ? p.TrimEnd('\\') : p;
        if (noter && Chemin != "" && Chemin != p) { _avant.Add((Chemin, V.Position)); _apres.Clear(); }
        Cherche = ""; _rech?.Cancel(); Chemin = p; _ = Charger(false, choix);
    }
    public void Reculer() => Sauter(_avant, _apres); public void Avancer() => Sauter(_apres, _avant);
    async void Sauter(List<(string p, double y)> de, List<(string, double)> vers)
    {
        if (de.Count == 0) return; var (p, y) = de[^1]; de.RemoveAt(de.Count - 1); var dela = Chemin; vers.Add((Chemin, V.Position)); Cherche = ""; _rech?.Cancel(); Chemin = p; await Charger(false, dela.StartsWith(p, StringComparison.OrdinalIgnoreCase) ? [dela] : null); if (Chemin == p) V.Position = y;
    }
    public void Monter() { if (!Reel) return; var d = Path.GetDirectoryName(Chemin); var de = Chemin; Aller(d ?? "accueil:", [de]); }
    public void Actualiser() => _ = Charger(true, null);

    public async Task Charger(bool garder, IEnumerable<string> choix)
    {
        int t = ++_tour; var p = Chemin; if (!garder) { _lot.Mort = true; _lot = new Lot(); Guetter(null); }
        if (p == "accueil:") { Titre = "Accueil"; Contenu = new Accueil(F); Message = ""; F.Afficher(this); return; }
        Titre = p == "corbeille:" ? "Corbeille" : p.Length <= 3 ? Exploreur.NomDisque(p) : Coquille.NomAffiche(p); Contenu = V; V.Corbeille = p == "corbeille:"; V.Recherche = false; V.Dossier = Reel ? p : null;
        if (!garder) { V.Vide = ""; V.Poser([], false); } F.Afficher(this);
        try
        {
            var l = p == "corbeille:" ? await Coquille.Sta(Coquille.LireCorbeille) : await Task.Run(() => Elem.Lire(p, Fichiers.M.Caches)); if (t != _tour) return;
            if (!garder)
            {
                if (Fichiers.M.Vues.TryGetValue(p.ToLowerInvariant(), out var v)) (V.Mode, V.Tri, V.Inverse) = (v.Mode ?? "liste", v.Tri, v.Inverse);
                else { int f = l.Count(e => !e.Dossier), im = l.Count(e => e.VeutPhoto); V.Mode = f >= 4 && im > f * .6 ? "grille" : "liste"; V.Tri = p == "corbeille:" ? "date" : "nom"; V.Inverse = p == "corbeille:"; }
            }
            foreach (var e in l) e.Lot = _lot; Marquer(l); V.Vide = "Vide"; V.Poser(Elem.Trier(l, V.Tri, V.Inverse), garder); Message = null; if (choix != null) V.Choisir(choix); if (Reel && !garder) Guetter(p);
        }
        catch (Exception e)
        {
            if (t != _tour) return; V.Vide = e is UnauthorizedAccessException ? "Accès refusé" : e is DirectoryNotFoundException ? "Introuvable" : "Illisible"; V.Poser([], false); if (e is not (UnauthorizedAccessException or DirectoryNotFoundException)) Dossier.Journal($"lecture {p} : {e.Message}");
        }
        F.Afficher(this);
    }
    public void Marquer(List<Elem> l) { var (c, couper) = Coquille.Presse(); var h = couper ? c.ToHashSet(StringComparer.OrdinalIgnoreCase) : null; foreach (var e in l) e.Coupe = h != null && h.Contains(e.Chemin); }
    void Guetter(string p)
    {
        _guet?.Dispose(); _guet = null; if (p == null) return;
        try { _guet = new FileSystemWatcher(p) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size | NotifyFilters.LastWrite, InternalBufferSize = 32768 }; void f(object s, EventArgs e) => F.Dispatcher.BeginInvoke(() => { if (!_maj.IsEnabled) _maj.Start(); }); _guet.Changed += f; _guet.Created += f; _guet.Deleted += f; _guet.Renamed += (s, e) => f(s, e); _guet.Error += f; _guet.EnableRaisingEvents = true; } catch { }
    }

    /* recherche dans le dossier et ses sous-dossiers */
    public async void Chercher(string q)
    {
        q = q.Trim(); if (q == Cherche) return; _rech?.Cancel(); Cherche = q; if (q == "") { _ = Charger(false, null); return; }
        var racine = Reel ? Chemin : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); int t = ++_tour; _lot.Mort = true; var lot = _lot = new Lot(); Guetter(null);
        var ct = (_rech = new CancellationTokenSource()).Token; try { await Task.Delay(220, ct); } catch { return; }
        Contenu = V; V.Recherche = true; V.Corbeille = false; V.Dossier = null; V.Vide = ""; if (V.Mode != "liste") V.Mode = "liste"; V.Poser([], false); Occupe = true; F.Afficher(this);
        var mots = Catalogue.Norme(q).Split(' ', StringSplitOptions.RemoveEmptyEntries); var trouves = new List<Elem>(); bool caches = Fichiers.M.Caches;
        var travail = Task.Run(() =>
        {
            var file = new Queue<string>(); file.Enqueue(racine); var op = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = caches ? 0 : FileAttributes.Hidden | FileAttributes.System };
            while (file.Count > 0 && !ct.IsCancellationRequested)
                try
                {
                    foreach (var f in new DirectoryInfo(file.Dequeue()).EnumerateFileSystemInfos("*", op))
                    {
                        if (ct.IsCancellationRequested) return; bool d = (f.Attributes & FileAttributes.Directory) != 0; if (d && (f.Attributes & FileAttributes.ReparsePoint) == 0) file.Enqueue(f.FullName);
                        var n = Catalogue.Norme(f.Name); if (!mots.All(n.Contains)) continue; var e = Elem.De(f); e.Lot = lot; lock (trouves) { trouves.Add(e); if (trouves.Count >= 4000) return; }
                    }
                }
                catch { }
        }, ct);
        int vus = -1;
        while (true)
        {
            bool fini = travail.IsCompleted; List<Elem> l; lock (trouves) l = [.. trouves]; if (t != _tour || ct.IsCancellationRequested) { if (t == _tour) Occupe = false; return; }
            if (l.Count != vus) { vus = l.Count; V.Poser(l, true); } if (fini) break; await Task.Delay(180);
        }
        Occupe = false; V.Vide = "Aucun résultat"; V.Redessiner(); F.Etat(this);
    }
    public void Fermer() { _lot.Mort = true; _rech?.Cancel(); _maj.Stop(); _guet?.Dispose(); }
}

/// <summary>Page d'accueil : dossiers, disques et fichiers récents.</summary>
class Accueil : ScrollViewer
{
    public Accueil(Exploreur f)
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto; HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled; Focusable = false; Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), Theme.Defile);
        var p = new StackPanel { Margin = new Thickness(26, 20, 20, 24) }; Content = p; void Titre(string t) { var x = Theme.Texte(t, 14, null, true); x.Margin = new Thickness(4, p.Children.Count == 0 ? 0 : 24, 0, 10); x.HorizontalAlignment = HorizontalAlignment.Left; p.Children.Add(x); }
        Titre("Dossiers"); var g = new WrapPanel(); p.Children.Add(g);
        foreach (var d in Fichiers.M.Epingles)
        {
            var e = new Elem { Nom = Coquille.NomAffiche(d), Chemin = d, Dossier = true }; var t = Theme.Texte(e.Nom, 13.5); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(6, 10, 6, 0);
            var b = new Touche(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new IconeElem(e, 62, 56), t } }, 14) { Width = 132, Height = 122, Margin = new Thickness(0, 0, 10, 10), Repos = Theme.Plein }; b.Peindre();
            b.Clic += () => f.Page.Aller(d); b.ClicMilieu += () => f.Onglet(d, null, false); b.ClicDroit += () => f.MenuDe(d, () => f.MenuEpingle(d)); g.Children.Add(b);
        }
        Titre("Disques"); var h = new WrapPanel(); p.Children.Add(h);
        foreach (var d in Exploreur.Disques())
        {
            var c = new StackPanel { Margin = new Thickness(16, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center }; var n = Theme.Texte(d.nom, 14, null, true); var i = Theme.Icone("disque", 19); i.Margin = new Thickness(0, 0, 10, 0);
            c.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { i, n } }); c.Children.Add(Exploreur.Jauge(d.pris, 238, 7)); c.Children.Add(Theme.Texte($"{Coquille.Poids(d.libre)} libres sur {Coquille.Poids(d.total)}", 12.5, Theme.Doux));
            var b = new Touche(c, 14) { Width = 270, Height = 92, Margin = new Thickness(0, 0, 10, 10), Repos = Theme.Plein }; b.Peindre(); b.Clic += () => f.Page.Aller(d.racine); b.ClicMilieu += () => f.Onglet(d.racine, null, false); b.ClicDroit += () => f.MenuDe(d.racine, () => f.MenuEpingle(d.racine)); h.Children.Add(b);
        }
        Recents(p, f, Titre);
    }
    static async void Recents(StackPanel p, Exploreur f, Action<string> titre)
    {
        List<string> l;
        try { l = await Coquille.Sta(() => { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); var r = new List<string>(); foreach (dynamic i in sh.NameSpace("shell:::{679f85cb-0220-4080-b29b-5540cc05aab6}").Items()) { string c = i.Path; if (File.Exists(c) && !r.Contains(c)) r.Add(c); } return r; }); }
        catch { return; }
        if (l.Count == 0) return; titre("Récents");
        foreach (var c in l.Take(14))
        {
            var e = Elem.De(new FileInfo(c)); var d = new DockPanel { Margin = new Thickness(12, 0, 14, 0) }; var ou = Theme.Texte(Coquille.NomAffiche(Path.GetDirectoryName(c)), 13, Theme.Doux); ou.Width = 210; DockPanel.SetDock(ou, Dock.Right); d.Children.Add(ou);
            d.Children.Add(new IconeElem(e, 24)); var n = Theme.Texte(e.Nom, 13.5); n.Margin = new Thickness(13, 0, 16, 1); d.Children.Add(n);
            var b = new Touche(d, 10) { Height = 40 }; b.Clic += () => f.OuvrirElem(e); b.ClicDroit += () => f.MenuDe(c, () => f.MenuRecent(e)); p.Children.Add(b);
        }
    }
}

/// <summary>Fil du chemin : masque les premiers dossiers quand la place manque.</summary>
class Fil : Panel
{
    protected override Size MeasureOverride(Size s) { double h = 0, w = 0; foreach (UIElement c in InternalChildren) { c.Measure(new Size(double.PositiveInfinity, s.Height)); h = Math.Max(h, c.DesiredSize.Height); w += c.DesiredSize.Width; } return new Size(double.IsInfinity(s.Width) ? w : Math.Min(w, s.Width), h); }
    protected override Size ArrangeOverride(Size s)
    {
        double total = 0; foreach (UIElement c in InternalChildren) total += c.DesiredSize.Width; double x = 0; int n = InternalChildren.Count;
        for (int i = 0; i < n; i++) { var c = InternalChildren[i]; if (total > s.Width && i < n - 1) { total -= c.DesiredSize.Width; c.Arrange(new Rect(0, 0, 0, 0)); c.Visibility = Visibility.Hidden; continue; } c.Visibility = Visibility.Visible; double w = Math.Min(c.DesiredSize.Width, Math.Max(0, s.Width - x)); c.Arrange(new Rect(x, 0, w, s.Height)); x += w; }
        return s;
    }
}

/// <summary>La fenêtre de l'explorateur.</summary>
class Exploreur : Window
{
    readonly Verre _v = new(); readonly StackPanel _onglets = new() { Orientation = Orientation.Horizontal }; readonly StackPanel _cote = new() { Margin = new Thickness(10, 4, 6, 12) }; readonly Border _centre = new() { CornerRadius = new CornerRadius(14), Background = Theme.B(0x0E, 255, 255, 255), BorderBrush = Theme.B(0x12, 255, 255, 255), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 10, 10), ClipToBounds = true };
    readonly Border _volet = new() { Width = 270, Margin = new Thickness(0, 0, 10, 10), CornerRadius = new CornerRadius(14), Background = Theme.B(0x0E, 255, 255, 255) }; readonly Grid _adresse = new(); readonly Fil _fil = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0), ClipToBounds = true }; readonly TextBox _saisie, _q; readonly TextBlock _indice, _etat = Theme.Texte("", 12.5, Theme.Doux);
    readonly Touche _recule, _avance, _monte, _vue, _apercu, _max; readonly List<Page> _pages = []; public Page Page; readonly Grid _racine; BitmapSource _flou; IntPtr _ecran; bool _muet; readonly DispatcherTimer _dire; string _texte;
    IntPtr H => new WindowInteropHelper(this).Handle;

    public Exploreur()
    {
        Title = "Explorateur"; Background = Theme.B(255, 22, 19, 19); FontFamily = Theme.Police; Foreground = Theme.Encre; UseLayoutRounding = true; MinWidth = 620; MinHeight = 400; Icon = IconeFenetre(); AllowDrop = true;
        var m = Fichiers.M; Width = Math.Min(m.Largeur, SystemParameters.WorkArea.Width); Height = Math.Min(m.Hauteur, SystemParameters.WorkArea.Height); WindowStartupLocation = WindowStartupLocation.CenterScreen; if (m.Max) WindowState = WindowState.Maximized;
        if (Fichiers.Ouvertes.Count > 0) { var o = Fichiers.Ouvertes[^1]; if (o.WindowState == WindowState.Normal) { WindowStartupLocation = WindowStartupLocation.Manual; Left = o.Left + 34; Top = o.Top + 34; } }
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 46, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0, 0, 0, 1), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });
        _v.Style(0, .9, new Thickness(0)); _racine = new Grid(); Content = new Grid { Children = { _v } }; _v.Contenu.Children.Add(_racine);
        _racine.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) }); _racine.RowDefinitions.Add(new RowDefinition { Height = new GridLength(50) }); _racine.RowDefinitions.Add(new RowDefinition());

        /* onglets et boutons de fenetre */
        var haut = new DockPanel { LastChildFill = false, Margin = new Thickness(10, 7, 6, 0) }; var bt = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(bt, Dock.Right); haut.Children.Add(bt);
        Touche Fen(string i, Action a) { var ic = Theme.Icone(i, 15); ic.HorizontalAlignment = HorizontalAlignment.Center; var b = new Touche(new Grid { Children = { ic } }, 9) { Width = 42, Height = 32, Margin = new Thickness(2, 0, 0, 0) }; b.Clic += a; WindowChrome.SetIsHitTestVisibleInChrome(b, true); bt.Children.Add(b); return b; }
        Fen("moins", () => WindowState = WindowState.Minimized); _max = Fen("carre", Agrandir); Fen("croix", Close);
        var plus = Theme.Icone("plus", 16); plus.HorizontalAlignment = HorizontalAlignment.Center; var pl = new Touche(new Grid { Children = { plus } }, 9) { Width = 34, Height = 32, Margin = new Thickness(4, 0, 0, 0) }; pl.Clic += () => Onglet("accueil:"); WindowChrome.SetIsHitTestVisibleInChrome(pl, true); WindowChrome.SetIsHitTestVisibleInChrome(_onglets, true);
        haut.Children.Add(_onglets); haut.Children.Add(pl); _racine.Children.Add(haut);

        /* barre d'outils */
        var outils = new DockPanel { Margin = new Thickness(10, 3, 10, 9) }; Grid.SetRow(outils, 1); _racine.Children.Add(outils);
        Touche Bt(string i, Action a, Dock d = Dock.Left) { var ic = Theme.Icone(i, 18); ic.HorizontalAlignment = HorizontalAlignment.Center; var b = new Touche(new Grid { Children = { ic } }, 10) { Width = 38, Height = 38, Margin = new Thickness(d == Dock.Left ? 0 : 4, 0, d == Dock.Left ? 2 : 0, 0) }; b.Clic += a; DockPanel.SetDock(b, d); outils.Children.Add(b); return b; }
        _recule = Bt("gauche", () => Page.Reculer()); _avance = Bt("droite", () => Page.Avancer()); _monte = Bt("haut", () => Page.Monter()); Touche ac = null; var tour = new RotateTransform(); ac = Bt("redemarrer", () => { tour.BeginAnimation(RotateTransform.AngleProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(420)) { EasingFunction = new System.Windows.Media.Animation.CubicEase(), FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop }); Page.Actualiser(); }); ac.Child.RenderTransformOrigin = new Point(.5, .5); ac.Child.RenderTransform = tour;
        _apercu = Bt("volet", () => { Fichiers.M.Apercu = !Fichiers.M.Apercu; Fichiers.M.Enregistrer(); Etat(Page); }, Dock.Right); _vue = Bt("liste", MenuVue, Dock.Right); Bt("plus", MenuNouveau, Dock.Right);
        _q = Champ(13.5); _indice = Theme.Texte("Rechercher", 13.5, Theme.Doux); _indice.Margin = new Thickness(39, 0, 0, 1); _indice.IsHitTestVisible = false; _q.Margin = new Thickness(36, 0, 8, 1); var lo = Theme.Icone("loupe", 16); lo.HorizontalAlignment = HorizontalAlignment.Left; lo.Margin = new Thickness(13, 0, 0, 0); lo.Stroke = Theme.Doux;
        var rech = new Border { Width = 232, CornerRadius = new CornerRadius(11), Background = Theme.Plein, Margin = new Thickness(10, 0, 4, 0), Child = new Grid { Children = { lo, _indice, _q } } }; DockPanel.SetDock(rech, Dock.Right); outils.Children.Add(rech);
        _q.TextChanged += (_, _) => { _indice.Visibility = _q.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden; if (!_muet) Page?.Chercher(_q.Text); };
        _q.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { _q.Text = ""; Page.V.Focus(); e.Handled = true; } else if (e.Key is Key.Down or Key.Enter && Page.V.L.Count > 0) { Page.V.Focus(); Page.V.Choisir([Page.V.L[0].Chemin]); e.Handled = true; } };
        _saisie = Champ(13.5); _saisie.Margin = new Thickness(12, 0, 8, 1); _saisie.Visibility = Visibility.Collapsed; _adresse.Children.Add(_fil); _adresse.Children.Add(_saisie); var ad = new Border { CornerRadius = new CornerRadius(11), Background = Theme.Plein, Margin = new Thickness(6, 0, 0, 0), Child = _adresse, Cursor = Cursors.Arrow }; outils.Children.Add(ad); ad.MouseLeftButtonDown += (_, _) => Saisir();
        _saisie.LostKeyboardFocus += (_, _) => FinSaisie(); _saisie.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { FinSaisie(); Page.V.Focus(); e.Handled = true; } else if (e.Key == Key.Enter) { e.Handled = true; var t = Environment.ExpandEnvironmentVariables(_saisie.Text.Trim().Trim('"')); FinSaisie(); Page.V.Focus(); Adresse(t); } };

        /* corps */
        var corps = new DockPanel(); Grid.SetRow(corps, 2); _racine.Children.Add(corps);
        var sc = new ScrollViewer { Width = 218, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _cote, Focusable = false }; sc.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), Theme.Defile); corps.Children.Add(sc); DockPanel.SetDock(_volet, Dock.Right); corps.Children.Add(_volet);
        _etat.HorizontalAlignment = HorizontalAlignment.Right; _etat.Margin = new Thickness(0, 0, 16, 9); var bas = new DockPanel(); DockPanel.SetDock(_etat, Dock.Bottom); bas.Children.Add(_etat); bas.Children.Add(_centre0); _centre.Child = bas; corps.Children.Add(_centre);

        _dire = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) }; _dire.Tick += (_, _) => { _dire.Stop(); _texte = null; Etat(Page); };
        SourceInitialized += (_, _) => { int un = 1, rond = 2, trait = 0x00453A38; DwmSetWindowAttribute(H, 20, ref un, 4); DwmSetWindowAttribute(H, 33, ref rond, 4); DwmSetWindowAttribute(H, 34, ref trait, 4); Identifier(H, "Microsoft.Windows.Explorer"); };
        Loaded += (_, _) => { HwndSource.FromHwnd(H).AddHook(Hook); Etendre(); Fond0(); }; LocationChanged += (_, _) => Fond0(); SizeChanged += (_, _) => { Fond0(); Largeurs(); if (Page != null) Onglets(); }; StateChanged += (_, _) => { Etendre(); Fond0(); };
        PreviewKeyDown += Clavier0; PreviewMouseDown += (_, e) => { if (e.ChangedButton == MouseButton.XButton1) { Page.Reculer(); e.Handled = true; } else if (e.ChangedButton == MouseButton.XButton2) { Page.Avancer(); e.Handled = true; } };
        Activated += (_, _) => { if (Fichiers.Perime()) try { Fichiers.Renouveler(_pages.Select(p => p.Chemin).Distinct().ToList()); Close(); return; } catch (Exception e) { Dossier.Journal("renouveler : " + e.Message); } Cote(); foreach (var p in _pages) { p.Marquer(p.V.L); p.V.Redessiner(); } };
        Closing += (_, _) => { var b = RestoreBounds; if (b.Width > 100) { m.Largeur = b.Width; m.Hauteur = b.Height; } m.Max = WindowState == WindowState.Maximized; m.Enregistrer(); foreach (var p in _pages) p.Fermer(); };
        Cote();
    }
    readonly Border _centre0 = new();
    static TextBox Champ(double t) => new() { ContextMenu = null, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Theme.Encre, CaretBrush = Theme.Accent, SelectionBrush = Theme.Accent, FontSize = t, VerticalContentAlignment = VerticalAlignment.Center, FocusVisualStyle = null };
    static ImageSource _ico; static ImageSource IconeFenetre() { if (_ico != null) return _ico; var d = new DrawingVisual(); using (var c = d.RenderOpen()) Dessin.Dossier(c, new Rect(2, 2, 60, 60)); var b = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32); b.Render(d); b.Freeze(); return _ico = b; }

    /* fenetre */
    void Agrandir() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void Etendre() { bool x = WindowState == WindowState.Maximized; _racine.Margin = new Thickness(x ? 7 : 0); ((System.Windows.Shapes.Path)((Grid)_max.Child).Children[0]).Data = Geometry.Parse(Theme.Traces[x ? "restaurer" : "carre"]); }
    async void Fond0()
    {
        if (!IsLoaded || WindowState == WindowState.Minimized) return; var e = MonitorFromWindow(H, 2); if (e != _ecran) { _ecran = e; var z = Zone(e); _flou = await Task.Run(() => Fond.Flou(z)); }
        if (_flou != null && GetWindowRect(H, out var r)) _v.Placer(_flou, Zone(_ecran), r);
    }
    static RECT Zone(IntPtr e) { var i = new MONITORINFO { cb = System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFO>() }; GetMonitorInfo(e, ref i); return i.Ecran; }
    IntPtr Hook(IntPtr h, int m, IntPtr w, IntPtr l, ref bool ok)
    {
        if (Coquille.MessageMenu(m, w, l)) { ok = true; return m == 0x117 ? 0 : 1; }
        // bouton agrandir : laisse Windows proposer ses dispositions de fenetres
        if (m == 0x84) { var p = _max.PointFromScreen(new Point((short)(l.ToInt64() & 0xFFFF), (short)(l.ToInt64() >> 16 & 0xFFFF))); bool d = p.X >= 0 && p.Y >= 0 && p.X < _max.ActualWidth && p.Y < _max.ActualHeight; _max.Background = d ? Theme.Survol : Theme.Rien; if (d) { ok = true; return 9; } }
        else if (m == 0x2A2) _max.Background = Theme.Rien;
        else if (m == 0xA1 && w == 9) ok = true; else if (m == 0xA2 && w == 9) { ok = true; Agrandir(); }
        return IntPtr.Zero;
    }

    /* onglets */
    public void Onglet(string chemin, string choix = null, bool devant = true) { var p = new Page(this); _pages.Insert(Page == null ? 0 : _pages.IndexOf(Page) + 1, p); if (devant || Page == null) Page = p; p.Aller(chemin, choix == null ? null : [choix], false); }
    void FermerOnglet(Page p) { int i = _pages.IndexOf(p); _pages.Remove(p); p.Fermer(); if (_pages.Count == 0) { Close(); return; } if (Page == p) Prendre(_pages[Math.Min(i, _pages.Count - 1)]); else Onglets(); }
    void Prendre(Page p) { Page = p; Afficher(p); p.V.Focus(); }
    void Onglets()
    {
        _onglets.Children.Clear(); double w = Math.Clamp(((ActualWidth > 0 ? ActualWidth : Width) - 220) / Math.Max(1, _pages.Count), 76, 210);
        foreach (var p in _pages)
        {
            var d = new DockPanel { Margin = new Thickness(11, 0, 5, 0) }; var x = Theme.Icone("croix", 13); x.HorizontalAlignment = HorizontalAlignment.Center; x.Stroke = Theme.Doux; var f = new Touche(new Grid { Children = { x } }, 7) { Width = 24, Height = 24 }; f.Clic += () => FermerOnglet(p); DockPanel.SetDock(f, Dock.Right); d.Children.Add(f);
            var i = Theme.Icone(Symbole(p.Chemin), 16); i.Stroke = p == Page ? Theme.Accent : Theme.Doux; d.Children.Add(i); var t = Theme.Texte(p.Titre, 13, p == Page ? Theme.Encre : Theme.Doux); t.Margin = new Thickness(9, 0, 4, 1); d.Children.Add(t);
            var b = new Touche(d, 10) { Width = w, Height = 34, Margin = new Thickness(0, 0, 4, 0), Repos = p == Page ? Theme.Survol : Theme.Rien, AllowDrop = true }; b.Peindre(); b.Clic += () => Prendre(p); b.ClicMilieu += () => FermerOnglet(p); Recevoir(b, () => p.Reel ? p.Chemin : null); _onglets.Children.Add(b);
        }
    }
    static string Symbole(string p)
    {
        if (p == "accueil:") return "maison"; if (p == "corbeille:") return "poubelle"; if (p.Length <= 3) return "disque";
        foreach (var (d, i) in new[] { (Environment.SpecialFolder.DesktopDirectory, "bureau"), (Environment.SpecialFolder.MyDocuments, "doc"), (Environment.SpecialFolder.MyPictures, "image"), (Environment.SpecialFolder.MyVideos, "video"), (Environment.SpecialFolder.MyMusic, "note") }) if (Coquille.Pareil(Environment.GetFolderPath(d), p)) return i;
        return Coquille.Pareil(p, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")) ? "telecharger" : "dossier";
    }

    /* affichage */
    public void Afficher(Page p)
    {
        Onglets(); if (p != Page) return; _centre0.Child = null; _centre0.Child = p.Contenu; Title = p.Titre; _muet = true; if (_q.Text.Trim() != p.Cherche) _q.Text = p.Cherche; _muet = false; Barre(); Chemin0(); Cote(); Etat(p);
        if (!_q.IsKeyboardFocused && !_saisie.IsKeyboardFocused && IsActive) p.V.Focus();
    }
    public void Barre()
    {
        void On(Touche t, bool v) { t.IsEnabled = v; t.Child.Opacity = v ? 1 : .32; } if (Page == null) return; On(_recule, Page.PeutReculer); On(_avance, Page.PeutAvancer); On(_monte, Page.Reel);
        ((System.Windows.Shapes.Path)((Grid)_vue.Child).Children[0]).Data = Geometry.Parse(Theme.Traces[Page.V.Mode == "grille" ? "grille" : Page.V.Mode == "grand" ? "grand" : "liste"]);
    }
    void Chemin0()
    {
        _fil.Children.Clear(); var l = new List<(string nom, string p)>(); var c = Page.Chemin;
        if (c == "accueil:") l.Add(("Accueil", c)); else if (c == "corbeille:") l.Add(("Corbeille", c));
        else { for (var d = c; d != null; d = Path.GetDirectoryName(d)) l.Insert(0, (d.Length <= 3 ? NomDisque(d) : Coquille.NomAffiche(d), d)); var u = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); int i = l.FindIndex(x => Coquille.Pareil(x.p, u)); if (i > 0 && l.Count > i + 1) l.RemoveRange(0, i + 1); }
        for (int i = 0; i < l.Count; i++)
        {
            var (nom, p) = l[i]; var s = new StackPanel { Orientation = Orientation.Horizontal }; if (i > 0) { var f = Theme.Icone("droite", 12); f.Stroke = Theme.Doux; f.Margin = new Thickness(1, 1, 1, 0); s.Children.Add(f); }
            var t = Theme.Texte(nom, 13.5, i == l.Count - 1 ? Theme.Encre : Theme.Doux, i == l.Count - 1); t.Margin = new Thickness(8, 0, 8, 1); var b = new Touche(t, 8) { Height = 28, AllowDrop = true }; b.Clic += () => Page.Aller(p); b.ClicMilieu += () => Onglet(p, null, false); if (Path.IsPathRooted(p)) b.ClicDroit += () => MenuDe(p, () => MenuEpingle(p)); Recevoir(b, () => Path.IsPathRooted(p) ? p : null); s.Children.Add(b); _fil.Children.Add(s);
        }
    }
    void Saisir() { if (_saisie.IsVisible) return; _fil.Visibility = Visibility.Collapsed; _saisie.Visibility = Visibility.Visible; _saisie.Text = Page.Reel ? Page.Chemin : ""; _saisie.Focus(); _saisie.SelectAll(); }
    void FinSaisie() { _saisie.Visibility = Visibility.Collapsed; _fil.Visibility = Visibility.Visible; }
    void Adresse(string t) { if (t == "") return; if (Directory.Exists(t)) Page.Aller(Path.GetFullPath(t)); else if (File.Exists(t)) Page.Aller(Path.GetDirectoryName(Path.GetFullPath(t)), [Path.GetFullPath(t)]); else Dire("Introuvable : " + t); }
    public void Dire(string t) { _texte = t; _dire.Stop(); _dire.Start(); Etat(Page); }
    void Largeurs() { bool v = Fichiers.M.Apercu && ActualWidth > 860 && Page?.Contenu == Page?.V; _volet.Visibility = v ? Visibility.Visible : Visibility.Collapsed; }
    public void Etat(Page p)
    {
        if (p == null || p != Page) return; Largeurs(); _apercu.Actif = Fichiers.M.Apercu; var c = p.V.Choix;
        if (_texte != null) _etat.Text = _texte; else if (p.Contenu != p.V) _etat.Text = "";
        else { int n = p.V.L.Count; _etat.Text = (n == 1 ? "1 élément" : n + " éléments") + (p.Occupe ? "…" : "") + (c.Count == 0 ? "" : $"  ·  {c.Count} sélectionné{(c.Count > 1 ? "s" : "")}" + (c.Any(e => e.Taille > 0) ? "  ·  " + Coquille.Poids(c.Where(e => e.Taille > 0).Sum(e => e.Taille)) : "")); }
        _etat.Visibility = _etat.Text == "" ? Visibility.Collapsed : Visibility.Visible; if (_volet.IsVisible) Volet(c);
    }
    int _tourVolet;
    async void Volet(List<Elem> c)
    {
        int t = ++_tourVolet; await Task.Delay(90); if (t != _tourVolet) return; var s = new StackPanel { Margin = new Thickness(18, 20, 18, 18) }; _volet.Child = s; if (c.Count != 1) { if (c.Count > 1) s.Children.Add(Theme.Texte(c.Count + " éléments", 15, null, true)); return; }
        var e = c[0]; s.Children.Add(new IconeElem(e, 232, e.VeutPhoto ? 190 : 120)); var n = Theme.Texte(e.Nom, 14.5, null, true); n.TextWrapping = TextWrapping.Wrap; n.TextTrimming = TextTrimming.None; n.Margin = new Thickness(0, 18, 0, 10); s.Children.Add(n);
        void L(string a, string b) { if (string.IsNullOrEmpty(b)) return; var d = new DockPanel { Margin = new Thickness(0, 5, 0, 0) }; var k = Theme.Texte(a, 12.5, Theme.Doux); k.Width = 76; d.Children.Add(k); var v = Theme.Texte(b, 12.5); v.TextWrapping = TextWrapping.Wrap; d.Children.Add(v); s.Children.Add(d); }
        L("Type", Page.V.Corbeille ? null : e.Type); L("Taille", Coquille.Poids(e.Taille)); L(Page.V.Corbeille ? "Supprimé" : "Modifié", e.Date == default ? null : e.Date.ToString("d MMMM yyyy HH:mm")); L("Origine", e.Origine);
        if (e.Dossier) { try { var (nb, po) = await Task.Run(() => { int k = 0; foreach (var _ in Directory.EnumerateFileSystemEntries(e.Chemin)) k++; return (k, 0); }); if (t == _tourVolet) L("Contenu", nb + (nb > 1 ? " éléments" : " élément")); } catch { } }
        else if (e.Ext is ".txt" or ".md" or ".log" or ".json" or ".xml" or ".ini" or ".cfg" or ".lua" or ".js" or ".ts" or ".py" or ".cs" or ".css" or ".html" or ".ps1" or ".bat" or ".csv" or ".sii" or ".sui" && ((int)e.At & 0x401000) == 0)
            try { var x = await Task.Run(() => { using var f = new StreamReader(new FileStream(e.Chemin, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)); var b = new char[1800]; int k = f.Read(b, 0, b.Length); return new string(b, 0, k); }); if (t == _tourVolet) s.Children.Add(new Border { Margin = new Thickness(0, 16, 0, 0), Padding = new Thickness(11, 9, 11, 9), CornerRadius = new CornerRadius(10), Background = Theme.Plein, MaxHeight = 320, ClipToBounds = true, Child = new TextBlock { Text = x, FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 11, Foreground = Theme.Doux, TextWrapping = TextWrapping.Wrap } }); } catch { }
        else if (e.VeutPhoto && e.Ext is not (".mp4" or ".mkv" or ".avi" or ".mov" or ".webm" or ".wmv" or ".m4v" or ".pdf" or ".svg" or ".psd" or ".dds"))
            try { var d = await Task.Run(() => { using var f = new FileStream(e.Chemin, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); var b = BitmapDecoder.Create(f, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0]; return $"{b.PixelWidth} × {b.PixelHeight}"; }); if (t == _tourVolet) L("Image", d); } catch { }
    }

    /* colonne de gauche */
    string _coteVu;
    public static string NomDisque(string r) { try { var d = new DriveInfo(r); return (d.IsReady && d.VolumeLabel.Length > 0 ? d.VolumeLabel : d.DriveType == DriveType.Removable ? "Clé USB" : "Disque") + $" ({r[..2]})"; } catch { return r; } }
    public static List<(string racine, string nom, double pris, long libre, long total)> Disques() { var l = new List<(string, string, double, long, long)>(); foreach (var d in DriveInfo.GetDrives()) try { if (d.DriveType != DriveType.Network && d.IsReady && d.TotalSize > 0) l.Add((d.Name, NomDisque(d.Name), 1 - (double)d.TotalFreeSpace / d.TotalSize, d.TotalFreeSpace, d.TotalSize)); } catch { } return l; }
    public static FrameworkElement Jauge(double v, double w, double m) => new Grid { Height = 5, Width = w, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, m, 0, m), Children = { new Border { CornerRadius = new CornerRadius(2.5), Background = Theme.Survol }, new Border { CornerRadius = new CornerRadius(2.5), Background = v > .9 ? Theme.B(255, 0xFF, 0x5D, 0x73) : Theme.Accent, Width = Math.Max(5, w * v), HorizontalAlignment = HorizontalAlignment.Left } } };
    public void Cote()
    {
        var dq = Disques(); var cle = string.Join("|", Fichiers.M.Epingles) + "|" + string.Join("|", dq.Select(d => d.nom + (int)(d.pris * 200))) + "|" + Page?.Chemin; if (cle == _coteVu) return; _coteVu = cle; _cote.Children.Clear();
        Touche L(string nom, string p, FrameworkElement sous = null)
        {
            bool ici = Coquille.Pareil(Page?.Chemin, p); var i = Theme.Icone(Symbole(p), 18); i.Stroke = ici ? Theme.Accent : Theme.Encre; var t = Theme.Texte(nom, 13.5, ici ? Theme.Encre : null, ici); t.Margin = new Thickness(12, 0, 0, 1); var d = new DockPanel { Margin = new Thickness(11, 0, 8, 0) }; d.Children.Add(i);
            if (sous == null) d.Children.Add(t); else { t.Margin = new Thickness(12, 0, 0, 0); var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { t, sous } }; sous.Margin = new Thickness(12, 5, 0, 0); d.Children.Add(s); }
            var b = new Touche(d, 10) { Height = sous == null ? 36 : 46, Margin = new Thickness(0, 0, 0, 2), Repos = ici ? Theme.Plein : Theme.Rien, AllowDrop = true }; b.Peindre(); b.Clic += () => Page.Aller(p); b.ClicMilieu += () => Onglet(p, null, false); if (Path.IsPathRooted(p)) Recevoir(b, () => p); _cote.Children.Add(b); return b;
        }
        void Trait() => _cote.Children.Add(new Border { Height = 1, Background = Theme.Trait, Margin = new Thickness(10, 9, 10, 10) });
        L("Accueil", "accueil:"); Trait(); foreach (var p in Fichiers.M.Epingles) { var b = L(Coquille.NomAffiche(p), p); b.ClicDroit += () => MenuDe(p, () => MenuEpingle(p)); } Trait();
        foreach (var d in dq) { var b = L(d.nom, d.racine, Jauge(d.pris, 136, 0)); b.ClicDroit += () => MenuDe(d.racine, () => MenuEpingle(d.racine)); } Trait(); var c = L("Corbeille", "corbeille:"); c.ClicDroit += () => { var m = new MenuF(); m.Ajouter("Vider la corbeille", "poubelle", ViderCorbeille); m.Ouvrir(Souris()); };
        c.DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; }; c.Drop += (_, e) => { e.Handled = true; if (e.Data.GetData(DataFormats.FileDrop) is string[] l) { e.Effects = DragDropEffects.None; Supprimer([.. l], false); } };
    }
    void Recevoir(Touche b, Func<string> but)
    {
        b.DragOver += (_, e) => { e.Handled = true; e.Effects = Depose.Effet(e, but()); b.Background = e.Effects == DragDropEffects.None ? b.Repos : Theme.Survol; }; b.DragLeave += (_, _) => b.Peindre();
        b.Drop += (_, e) => { e.Handled = true; b.Peindre(); var d = but(); Depose.Faire(e, d, Depose.Effet(e, d), (l, m) => Transferer(l, d, m)); };
    }
    static Point Souris() { GetCursorPos(out var p); return new Point(p.X, p.Y); }

    /* actions */
    async void Faire(Func<Task> a) { try { await a(); } catch (Exception e) { Dossier.Journal("action : " + e.Message); Dire(e is AggregateException x ? x.InnerException?.Message : e.Message.Split('\r', '\n')[0]); } }
    public void OuvrirElem(Elem e)
    {
        if (Page.V.Corbeille && Page.Contenu == Page.V) return; if (e.Dossier) { Page.Aller(e.Chemin); return; }
        Faire(() => { if (e.Ext == ".lnk" && Coquille.CibleDossier(e.Chemin) is { } d) Page.Aller(d); else Coquille.Ouvrir(H, e.Chemin); return Task.CompletedTask; });
    }
    void Proprietes(List<string> l) { if (!Outils.Proprietes(l)) Coquille.Windows(H, l, 0, 0, "properties"); }
    void Apres(IEnumerable<string> l) { var p = Page; if (p.Cherche == "" && p.Contenu == p.V) _ = p.Charger(true, l); }
    public void Transferer(List<string> l, string d, bool m) => Faire(async () => { var n = await Coquille.Transferer(H, l, d, m); Apres(Coquille.Pareil(Page.Chemin, d) ? n : null); });
    public void Supprimer(List<string> l, bool definitif) => Faire(async () =>
    {
        if (l.Count == 0) return; if (Page.V.Corbeille && Page.Contenu == Page.V) { await Coquille.Supprimer(H, l, true); Apres(null); return; }
        var p = Page; await Coquille.Supprimer(H, l, definitif); if (p.Cherche != "") p.V.Poser(p.V.L.Where(e => File.Exists(e.Chemin) || Directory.Exists(e.Chemin)).ToList(), true); else Apres(null);
    });
    public void Renommer(Elem e, string nom) => Faire(async () =>
    {
        if (nom.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { Dire("Nom non autorisé"); return; } var n = await Coquille.Renommer(H, e.Chemin, nom); if (Page.Cherche != "") { e.Chemin = n; e.Nom = Path.GetFileName(n); e.T1 = null; Page.V.Redessiner(); } else Apres([n]);
    });
    async void ViderCorbeille() { if (!await Coquille.Vider(H)) return; if (Page.V.Corbeille) Apres(null); }
    List<string> Choix => Page.Contenu == Page.V ? Page.V.Choix.Select(e => e.Chemin).ToList() : [];
    void Copier(bool couper) { var l = Choix; if (l.Count == 0 || Page.V.Corbeille) return; Faire(() => { Coquille.Copier(l, couper); Page.Marquer(Page.V.L); Page.V.Redessiner(); return Task.CompletedTask; }); }
    void Coller(string d = null) { d ??= Page.Reel && Page.Cherche == "" ? Page.Chemin : null; var (l, c) = Coquille.Presse(); if (d == null || l.Count == 0) return; Faire(async () => { var n = await Coquille.Transferer(H, l, d, c); if (c) try { Clipboard.Clear(); } catch { } Apres(Coquille.Pareil(d, Page.Chemin) ? n : null); }); }
    void Creer(bool doc) { if (!Page.Reel || Page.Cherche != "") return; Faire(async () => { var n = Coquille.Creer(Page.Chemin, doc); await Page.Charger(true, [n]); if (Page.V.L.FirstOrDefault(e => Coquille.Pareil(e.Chemin, n)) is { } e) _ = Dispatcher.BeginInvoke(() => Page.V.Renommer(e), DispatcherPriority.Input); }); }
    void Annuler() => Faire(async () => { if (await Coquille.Annuler(H)) Apres(null); });
    void Restaurer() { var l = Choix; if (l.Count > 0) Faire(async () => { await Coquille.Sta(() => { Coquille.Corbeille(l, "undelete"); return true; }); Apres(null); }); }
    void WindowsExplorer(string p)
    {
        try { if (EventWaitHandle.TryOpenExisting(Fichiers.Laisser, out var e)) { e.Set(); e.Dispose(); } } catch { }
        Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { p } });
    }

    /* menus */
    void MenuNouveau() { var m = new MenuF(); bool r = Page.Reel && Page.Cherche == ""; m.Ajouter("Nouveau dossier", "dossier", () => Creer(false), "Ctrl Maj N", r); m.Ajouter("Document texte", "doc", () => Creer(true), null, r); m.Ligne(); m.Ajouter("Nouvel onglet", "onglet", () => Onglet("accueil:"), "Ctrl T"); m.Ajouter("Nouvelle fenêtre", "fenetre", () => Fichiers.Montrer("accueil:", null), "Ctrl N"); m.Ouvrir(Souris()); }
    void MenuVue()
    {
        var m = new MenuF(); var v = Page.V; bool ok = Page.Contenu == v; void Mode(string t, string i, string k) => m.Ajouter(t, i, () => Page.AppliquerVue(new VueDossier { Mode = k, Tri = v.Tri, Inverse = v.Inverse }), v.Mode == k ? "●" : null, ok);
        Mode("Liste", "liste", "liste"); Mode("Grille", "grille", "grille"); Mode("Grandes images", "grand", "grand"); m.Ligne();
        foreach (var (t, k) in new[] { ("Trier par nom", "nom"), ("Trier par date", "date"), ("Trier par type", "type"), ("Trier par taille", "taille") }) m.Ajouter(t, v.Tri == k ? (v.Inverse ? "bas" : "haut") : null, () => Page.AppliquerVue(new VueDossier { Mode = v.Mode, Tri = k, Inverse = v.Tri == k ? !v.Inverse : k is "date" or "taille" }), null, ok);
        m.Ligne(); m.Ajouter("Fichiers cachés", "oeil", Caches, Fichiers.M.Caches ? "●" : null); m.Ouvrir(Souris());
    }
    void Caches() { Fichiers.M.Caches = !Fichiers.M.Caches; Fichiers.M.Enregistrer(); Page.Actualiser(); }
    void Epingler(string p) { var l = Fichiers.M.Epingles; if (l.RemoveAll(x => Coquille.Pareil(x, p)) == 0) l.Add(p); Fichiers.M.Enregistrer(); foreach (var f in Fichiers.Ouvertes) { f.Cote(); if (f.Page.Chemin == "accueil:") f.Page.Actualiser(); } }
    static bool EstEpingle(string p) => Fichiers.M.Epingles.Any(x => Coquille.Pareil(x, p));
    /// <summary>Menu complet d'un élément montré hors de la liste : accueil, colonne de gauche, chemin.</summary>
    void Teinte() { Cote(); foreach (var p in _pages) p.V.Redessiner(); }
    public void MenuDe(string p, Action court)
    {
        bool d = Directory.Exists(p), racine = p.Length <= 3; if (!d && !File.Exists(p)) { court(); return; } var pt = Souris(); List<string> l = [p];
        var rp = new MenuComplet.Reprises { Fini = () => Task.Delay(700).ContinueWith(_ => Dispatcher.BeginInvoke(() => { Cote(); if (Page.Reel || Page.Chemin == "accueil:") Page.Actualiser(); })) }; var v = rp.Verbes;
        v["open"] = () => { if (d) Page.Aller(p); else OuvrirElem(Elem.De(new FileInfo(p))); }; v["copy"] = () => Coquille.Copier(l, false); v["copyaspath"] = () => Texte0(p); if (d) v["paste"] = () => Coller(p); if (!racine) { v["cut"] = () => Coquille.Copier(l, true); v["delete"] = () => Faire(async () => { if (d && await Question.Poser($"Supprimer « {Coquille.NomAffiche(p)} » ?", null, "Supprimer", "Annuler") != 0) return; await Coquille.Supprimer(H, l, false); Cote(); Page.Actualiser(); }); }
        v["rename"] = () => { string ext = !d && Path.GetExtension(p).ToLowerInvariant() is ".lnk" or ".url" ? Path.GetExtension(p) : ""; string nom = racine ? new DriveInfo(p).VolumeLabel : Path.GetFileName(p); Saisie.Demander("Renommer", nom[..^ext.Length], pt, async n => { if (racine) new DriveInfo(p).VolumeLabel = n; else { var x = await Coquille.Renommer(H, p, n + ext); int i = Fichiers.M.Epingles.FindIndex(y => Coquille.Pareil(y, p)); if (i >= 0) { Fichiers.M.Epingles[i] = x; Fichiers.M.Enregistrer(); } } Cote(); Page.Actualiser(); }); };
        if (Atelier.Est("proprietes")) v["properties"] = () => Proprietes(l);
        rp.Debut = x => { if (d) { x.Ajouter("Nouvel onglet", "onglet", () => Onglet(p)); x.Ajouter("Nouvelle fenêtre", "fenetre", () => Fichiers.Montrer(p, null)); if (!racine) x.Ajouter(EstEpingle(p) ? "Détacher" : "Épingler dans l'explorateur", "epingle", () => Epingler(p)); Teintes.Menu(x, p, Teinte); } else x.Ajouter("Ouvrir l'emplacement", "dossier", () => Page.Aller(Path.GetDirectoryName(p), [p])); };
        MenuComplet.Ouvrir(pt, l, rp, court);
    }
    public void MenuEpingle(string p) { var m = new MenuF(); m.Ajouter("Ouvrir dans un nouvel onglet", "onglet", () => Onglet(p)); m.Ajouter("Ouvrir dans une nouvelle fenêtre", "fenetre", () => Fichiers.Montrer(p, null)); m.Ligne(); m.Ajouter("Détacher", "epingle", () => Epingler(p)); m.Ajouter("Propriétés", "info", () => Coquille.Windows(H, [p], 0, 0, "properties")); m.Ouvrir(Souris()); }
    public void MenuRecent(Elem e) { var m = new MenuF(); m.Ajouter("Ouvrir", "fenetre", () => OuvrirElem(e)); m.Ajouter("Ouvrir l'emplacement", "dossier", () => Page.Aller(Path.GetDirectoryName(e.Chemin), [e.Chemin])); m.Ajouter("Copier le chemin", "lien", () => Texte0(e.Chemin)); m.Ouvrir(Souris()); }
    static void Texte0(string t) { try { Clipboard.SetDataObject(t, true); } catch { } }
    public void MenuContenu(Point pt)
    {
        var m = new MenuF(); var c = Page.V.Choix; var l = c.Select(e => e.Chemin).ToList(); var rouge = Theme.B(255, 0xFF, 0x7B, 0x8C);
        if (Page.V.Corbeille)
        {
            if (c.Count > 0) { m.Ajouter("Restaurer", "retour", Restaurer); m.Ajouter("Supprimer définitivement", "poubelle", () => Supprimer(l, true), null, true, rouge); } else m.Ajouter("Vider la corbeille", "poubelle", ViderCorbeille, null, Page.V.L.Count > 0);
            m.Ouvrir(pt); return;
        }
        if (c.Count == 0)
        {
            bool r = Page.Reel && Page.Cherche == ""; m.Ajouter("Nouveau dossier", "dossier", () => Creer(false), "Ctrl Maj N", r); m.Ajouter("Document texte", "doc", () => Creer(true), null, r); m.Ajouter("Coller", "coller", () => Coller(), "Ctrl V", r && Coquille.Presse().l.Count > 0); m.Ligne();
            m.Ajouter("Actualiser", "redemarrer", Page.Actualiser, "F5"); if (r) { var d = Page.Chemin; m.Ajouter("Ouvrir dans le terminal", "terminal", () => Terminal(d)); m.Ajouter("Copier le chemin", "lien", () => Texte0(d)); m.Ajouter("Ouvrir dans l'explorateur Windows", "fenetre", () => WindowsExplorer(d)); m.Ligne(); m.Ajouter("Propriétés", "info", () => Coquille.Windows(H, [d], 0, 0, "properties")); }
            m.Ouvrir(pt); return;
        }
        var rp = new MenuComplet.Reprises { Fini = () => Task.Delay(700).ContinueWith(_ => Dispatcher.BeginInvoke(() => { if (Page.Reel) Page.Actualiser(); })), Verbes = { ["cut"] = () => Copier(true), ["copy"] = () => Copier(false), ["delete"] = () => Supprimer(l, false), ["copyaspath"] = () => Texte0(string.Join("\r\n", l)) } }; if (Atelier.Est("proprietes")) rp.Verbes["properties"] = () => Proprietes(l);
        if (c.Count == 1)
        {
            var e1 = c[0]; rp.Verbes["open"] = () => OuvrirElem(e1); rp.Verbes["rename"] = () => Page.V.Renommer(e1); if (e1.Dossier) rp.Verbes["paste"] = () => Coller(e1.Chemin); else rp.Verbes["setdesktopwallpaper"] = () => Papiers.Image(e1.Chemin);
            rp.Debut = x => { if (e1.Dossier) { x.Ajouter("Nouvel onglet", "onglet", () => Onglet(e1.Chemin)); x.Ajouter("Nouvelle fenêtre", "fenetre", () => Fichiers.Montrer(e1.Chemin, null)); x.Ajouter(EstEpingle(e1.Chemin) ? "Détacher" : "Épingler dans l'explorateur", "epingle", () => Epingler(e1.Chemin)); Teintes.Menu(x, e1.Chemin, Teinte); } else if (Atelier.Est("archives") && Archives.Ext.Contains(e1.Ext)) x.Ajouter("Extraire ici", "archive", () => Faire(async () => { var n = await Archives.Tout(e1.Chemin); if (n != null) Apres([n]); })); else if (Page.Cherche != "") x.Ajouter("Ouvrir l'emplacement", "dossier", () => Page.Aller(Path.GetDirectoryName(e1.Chemin), [e1.Chemin])); };
        }
        var deb = rp.Debut; if (c.Count > 1 && Atelier.Est("lots") || Atelier.Est("convertir")) rp.Debut = x => { deb?.Invoke(x); if (c.Count > 1 && Atelier.Est("lots")) x.Ajouter("Renommer en série", "crayon", () => Lots.Ouvrir(l, n => Apres(n))); Convertir.Menu(x, l, n => Apres(n)); };
        MenuComplet.Ouvrir(pt, l, rp, () => MenuCourt(pt)); return;
    }
    void MenuCourt(Point pt)
    {
        var m = new MenuF(); var c = Page.V.Choix; if (c.Count == 0) return; var l = c.Select(e => e.Chemin).ToList(); var rouge = Theme.B(255, 0xFF, 0x7B, 0x8C);
        var e0 = c[0]; bool un = c.Count == 1; if (un)
        {
            m.Ajouter("Ouvrir", e0.Dossier ? "dossier" : "fenetre", () => OuvrirElem(e0), "Entrée");
            if (e0.Dossier) { m.Ajouter("Nouvel onglet", "onglet", () => Onglet(e0.Chemin)); m.Ajouter("Nouvelle fenêtre", "fenetre", () => Fichiers.Montrer(e0.Chemin, null)); } else { m.Ajouter("Ouvrir avec…", "autre", () => Coquille.OuvrirAvec(H, e0.Chemin)); if (e0.Ext is ".exe" or ".bat" or ".cmd" or ".msi") m.Ajouter("Exécuter en administrateur", "cadenas", () => Coquille.Ouvrir(H, e0.Chemin, e0.Ext == ".msi" ? null : "runas")); if (Page.Cherche != "") m.Ajouter("Ouvrir l'emplacement", "dossier", () => Page.Aller(Path.GetDirectoryName(e0.Chemin), [e0.Chemin])); }
            m.Ligne();
        }
        m.Ajouter("Couper", "couper", () => Copier(true), "Ctrl X"); m.Ajouter("Copier", "copier", () => Copier(false), "Ctrl C"); if (un && e0.Dossier && Coquille.Presse().l.Count > 0) m.Ajouter("Coller dedans", "coller", () => Coller(e0.Chemin));
        if (un) m.Ajouter("Renommer", "crayon", () => Page.V.Renommer(e0), "F2"); m.Ajouter("Supprimer", "poubelle", () => Supprimer(l, false), "Suppr", true, rouge); m.Ligne();
        if (un && e0.Ext == ".zip") m.Ajouter("Extraire ici", "archive", () => Faire(async () => { Dire("Extraction…"); var n = await Coquille.Extraire(e0.Chemin); Dire("Extrait"); Apres([n]); })); else m.Ajouter("Compresser en zip", "archive", () => Faire(async () => { Dire("Compression…"); var n = await Coquille.Compresser(l); Dire("Compressé"); Apres([n]); }));
        m.Ajouter(un ? "Copier le chemin" : "Copier les chemins", "lien", () => Texte0(string.Join("\r\n", l))); if (un && e0.Dossier) m.Ajouter(EstEpingle(e0.Chemin) ? "Détacher" : "Épingler", "epingle", () => Epingler(e0.Chemin)); m.Ligne();
        m.Ajouter("Plus d'options", "autre", () => { Coquille.Windows(H, l, (int)pt.X, (int)pt.Y); Apres(null); }); m.Ajouter("Propriétés", "info", () => Proprietes(l), "Alt Entrée"); m.Ouvrir(pt);
    }
    void Terminal(string d) { try { Process.Start(new ProcessStartInfo("wt.exe") { UseShellExecute = true, ArgumentList = { "-d", d.Length <= 3 ? d + "." : d } }); } catch { try { Process.Start(new ProcessStartInfo("powershell.exe") { UseShellExecute = true, WorkingDirectory = d }); } catch (Exception e) { Dire(e.Message); } } }

    /* clavier */
    void Clavier0(object s, KeyEventArgs e)
    {
        var k = e.Key == Key.System ? e.SystemKey : e.Key; var mo = Keyboard.Modifiers; bool ctrl = mo == ModifierKeys.Control, alt = mo == ModifierKeys.Alt, cm = mo == (ModifierKeys.Control | ModifierKeys.Shift); bool texte = Keyboard.FocusedElement is TextBox; e.Handled = true;
        if (ctrl && k == Key.T) Onglet("accueil:"); else if (ctrl && k == Key.W) FermerOnglet(Page); else if (ctrl && k == Key.N) Fichiers.Montrer(Page.Chemin == "accueil:" ? "accueil:" : "accueil:", null); else if (ctrl && k == Key.Tab) Prendre(_pages[(_pages.IndexOf(Page) + 1) % _pages.Count]); else if (cm && k == Key.Tab) Prendre(_pages[(_pages.IndexOf(Page) + _pages.Count - 1) % _pages.Count]);
        else if (ctrl && k is Key.F or Key.E && ctrl) { _q.Focus(); _q.SelectAll(); } else if (ctrl && k == Key.L || alt && k == Key.D || k == Key.F4 && mo == 0) Saisir(); else if (alt && k == Key.Left) Page.Reculer(); else if (alt && k == Key.Right) Page.Avancer(); else if (alt && k == Key.Up) Page.Monter(); else if (k == Key.F5) Page.Actualiser(); else if (alt && k == Key.P) { Fichiers.M.Apercu = !Fichiers.M.Apercu; Etat(Page); }
        else if (cm && k == Key.N) Creer(false); else if (texte) e.Handled = false;
        else if (k == Key.Space && mo == 0 && !Page.V.Tape && !Page.V.Corbeille && Page.V.Choix is { Count: > 0 } ap && Atelier.Est("apercu")) { var v = Page.V; Coup.Basculer(ap[0].Chemin, d => { int n = v.L.FindIndex(x => x.Choisi) + d; if (n < 0 || n >= v.L.Count) return null; v.Choisir([v.L[n].Chemin]); return v.L[n].Chemin; }, f => { if (Directory.Exists(f)) Page.Aller(f); else Coquille.Ouvrir(H, f); }); }
        else if (k == Key.Back && mo == 0) Page.Reculer(); else if (ctrl && k == Key.A) Page.V.Tout(); else if (ctrl && k == Key.C) Copier(false); else if (ctrl && k == Key.X) Copier(true); else if (ctrl && k == Key.V) Coller(); else if (ctrl && k == Key.Z) Annuler(); else if (ctrl && k == Key.H) Caches();
        else if (k == Key.Delete && mo is 0 or ModifierKeys.Shift && k == Key.Delete) Supprimer(Choix, mo == ModifierKeys.Shift); else if (k == Key.F2 && !Page.V.Corbeille && Page.V.Choix is { Count: > 0 } c) Page.V.Renommer(c[0]); else if (alt && k == Key.Enter && Choix.Count > 0 && !Page.V.Corbeille) Coquille.Windows(H, Choix, 0, 0, "properties"); else if (k == Key.Escape) Page.V.Rien(); else e.Handled = false;
    }
}
