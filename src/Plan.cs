using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using static Barre.Natif;
using Path = System.IO.Path;

namespace Barre;

/// <summary>Fenêtre collée au bureau : toujours derrière les autres, même quand on clique dessus.</summary>
class Collee : Window
{
    [StructLayout(LayoutKind.Sequential)] struct WP { public IntPtr h, apres; public int x, y, w, hh; public uint f; }
    public IntPtr H { get; private set; } bool _ordre, _dessus; public Ecran E;
    protected Collee(Ecran e, bool claire = true)
    {
        E = e; WindowStyle = WindowStyle.None; AllowsTransparency = claire; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.Manual; Left = Top = -20000; Width = Height = 10;
        FontFamily = Theme.Police; Foreground = Theme.Encre; UseLayoutRounding = true; Title = "Atelier.Bureau"; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        H = new WindowInteropHelper(this).EnsureHandle(); SetLong(H, -20, new IntPtr(GetLong(H, -20).ToInt64() | 0x80L)); HwndSource.FromHwnd(H).AddHook(Hook);
    }
    IntPtr Hook(IntPtr h, int m, IntPtr w, IntPtr l, ref bool ok)
    {
        if (m == 0x46 && !_ordre) { var p = Marshal.PtrToStructure<WP>(l); p.f |= 4; Marshal.StructureToPtr(p, l, false); } // un clic ne la fait pas passer devant
        return IntPtr.Zero;
    }
    public void Poser(RECT r) => SetWindowPos(H, IntPtr.Zero, r.L, r.T, r.W, r.H, 0x14);
    void Ordre(IntPtr apres) { _ordre = true; SetWindowPos(H, apres, 0, 0, 0, 0, 0x213); _ordre = false; }
    /// <summary>Juste devant le bureau, mais au-dessus du fond animé.</summary>
    void Bas_() { if (this is Vivant.Toile) { if (!Vivant.AuFond(H)) Ordre(new IntPtr(1)); } else if (!Vivant.Actif) Ordre(new IntPtr(1)); else if (!Vivant.Posee(H)) Ordre(Vivant.Dessus(H)); }
    /// <summary>Dernière fenêtre « toujours devant » (barre, îlot…) : le bureau montré par Windows passe sous elle, jamais devant.</summary>
    static IntPtr SousLaBarre() { var d = new IntPtr(-1); for (var h = GetTopWindow(IntPtr.Zero); h != IntPtr.Zero; h = Natif.GetWindow(h, 2)) if (IsWindowVisible(h) && (GetLong(h, -20).ToInt64() & 8) != 0 && !Plan.Mienne(h) && !EstBureau(h)) d = h; return d; }
    [DllImport("user32.dll")] static extern IntPtr GetTopWindow(IntPtr h);
    static bool EstBureau(IntPtr h) => Classe(h) is "Progman" or "WorkerW";
    /// <summary>Remet la fenêtre juste devant le bureau ; si Windows montre le bureau (Win+D), elle passe devant lui.</summary>
    public void Ranger()
    {
        bool couvert = false; for (var h = H; (h = Natif.GetWindow(h, 3)) != IntPtr.Zero;) if (IsWindowVisible(h) && EstBureau(h)) { GetWindowRect(h, out var r); if (r.W > 200 && !Voilee(h)) { couvert = true; break; } }
        if (couvert) { _dessus = true; var b = SousLaBarre(); Ordre(new IntPtr(-1)); if (b != new IntPtr(-1)) Ordre(b); } else if (!_dessus) Bas_(); else if (!EstBureau(GetForegroundWindow()) && !Plan.Mienne(GetForegroundWindow())) { _dessus = false; Ordre(new IntPtr(-2)); Bas_(); }
    }
}

/// <summary>Une icône du bureau.</summary>
class IconePlan : FrameworkElement
{
    public const double L = 96, Ht = 98; public string Cle, Nom; public Elem E; public int X, Y; bool _sel, _sur, _recoit; FormattedText _t, _o;
    public List<IconePlan> Membres; /* dossier d'applis */ string _chef; public string Chef { get => _chef ?? Cle; set => _chef = value; } // icône de Windows dont on occupe la case
    /// <summary>Une autre icône est tenue au-dessus : la lâcher ici les réunit.</summary>
    public bool Accueille { get => _recoit; set { if (_recoit == value) return; _recoit = value; InvalidateVisual(); } }
    public bool Sel { get => _sel; set { if (_sel == value) return; _sel = value; InvalidateVisual(); } }
    public bool Sur { get => _sur; set { if (_sur == value) return; _sur = value; InvalidateVisual(); } }
    public IconePlan() { Width = L; Height = Ht; IsHitTestVisible = false; }
    protected override void OnRender(DrawingContext dc)
    {
        var a = Theme.Ton; var pl = new Rect(21, 4, 54, 54); if (_recoit) dc.DrawRoundedRectangle(Theme.B(90, a.R, a.G, a.B), new Pen(Theme.B(255, a.R, a.G, a.B), 2), new Rect(15, -1, 66, 64), 21, 21);
        dc.DrawRoundedRectangle(_sel ? Theme.B(120, a.R, a.G, a.B) : _sur ? Theme.B(205, 62, 55, 54) : Theme.B(178, 27, 23, 23), new Pen(_sel ? Theme.B(255, a.R, a.G, a.B) : Theme.B(_sur ? (byte)80 : (byte)38, 255, 255, 255), _sel ? 1.6 : 1), pl, 17, 17);
        if (Membres != null) { int n = Membres.Count <= 4 ? 2 : 3; double t = n == 2 ? 19 : 12.5, e = n == 2 ? 4 : 3, o = (54 - n * t - (n - 1) * e) / 2; int li = Math.Min(n, (Membres.Count + n - 1) / n); double v = (54 - li * t - (li - 1) * e) / 2; for (int k = 0; k < Math.Min(Membres.Count, n * n); k++) Dessiner(dc, Membres[k].Cle, Membres[k].E, new Rect(21 + o + k % n * (t + e), 4 + v + k / n * (t + e), t, t)); }
        else Dessiner(dc, Cle, E, E is { Photo: true } ? new Rect(26, 9, 44, 44) : new Rect(30, 13, 36, 36));
        _t ??= F(Theme.Encre); _o ??= F(Theme.B(190, 0, 0, 0)); foreach (var (x, y) in new[] { (0.0, 1.2), (.8, .6), (-.8, .6) }) dc.DrawText(_o, new Point(5 + x, 62 + y)); dc.DrawText(_t, new Point(5, 62));
    }
    public static void Dessiner(DrawingContext dc, string Cle, Elem E, Rect r)
    {
        var a = Theme.Ton; if (E != null) Dessin.Elem(dc, E, r);
        else
        {
            var i = Cle.Contains("645FF040") ? "poubelle" : Cle.Contains("20D04FE0") ? "bureau" : Cle.Contains("59031A47") ? "maison" : Cle.Contains("F02C1A0D") ? "wifi" : "autre"; double s = r.Width / 24; dc.PushTransform(new MatrixTransform(s, 0, 0, s, r.X + r.Width * .085, r.Y + r.Width * .085));
            dc.DrawGeometry(null, new Pen(Theme.B(255, a.R, a.G, a.B), 1.6) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Geometry.Parse(Theme.Traces[i])); dc.Pop();
        }
    }
    FormattedText F(Brush b) => new(Nom, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Theme.Police, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 11.8, b, 1) { MaxTextWidth = 86, MaxLineCount = 2, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center };
}

/// <summary>Bureau maison : les mêmes éléments aux mêmes places que Windows, dessinés dans le thème, plus des widgets.</summary>
static class Plan
{
    static bool _actif, _pret, _lit, _encore; static readonly List<Feuille> _f = []; public static readonly List<IconePlan> Tous = []; static DispatcherTimer _t, _vite; static FileSystemWatcher[] _g = []; static IntPtr _h; static EventProc _p; static int _tours;
    public static bool Actif => _actif && _pret;
    static (int x, int y) Origine() { if (Flottant.Fige != null) return (Flottant.Fige.Zone.L, Flottant.Fige.Zone.T); var e = Ecran.Tous(); return (e.Min(x => x.Zone.L), e.Min(x => x.Zone.T)); }
    static IntPtr Liste()
    {
        foreach (var c in new[] { "Progman", "WorkerW" })
            for (var h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, c, null)) != IntPtr.Zero;) { var d = FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null); if (d != IntPtr.Zero) return FindWindowEx(d, IntPtr.Zero, "SysListView32", null); }
        return IntPtr.Zero;
    }
    static void Cacher() { if (Atelier.Isole) return; var l = Liste(); if (l != IntPtr.Zero && IsWindowVisible(l)) ShowWindowAsync(l, 0); }
    /// <summary>Rend ses icônes à Windows ; sert aussi au gardien.</summary>
    public static void Rendre() { if (Atelier.Isole || Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideIcons", 0) is 1) return; var l = Liste(); if (l != IntPtr.Zero) ShowWindowAsync(l, 5); }

    static FileSystemWatcher Guetter(string d)
    {
        var g = new FileSystemWatcher(d) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite }; void Ev() => Application.Current?.Dispatcher.BeginInvoke(Bientot);
        g.Created += (_, _) => Ev(); g.Deleted += (_, _) => Ev(); g.Renamed += (_, _) => Ev(); g.Changed += (_, _) => Ev(); g.EnableRaisingEvents = true; return g;
    }
    public static void Regler(bool v)
    {
        if (v == _actif) return; _actif = v;
        if (!v)
        {
            _pret = false; UnhookWinEvent(_h); SystemEvents.DisplaySettingsChanged -= Ecrans; _t.Stop(); _vite.Stop(); foreach (var g in _g) g.Dispose(); _g = [];
            Vider(); Rendre(); return;
        }
        _t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; _t.Tick += (_, _) => Seconde(); _t.Start(); _vite = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(420) }; _vite.Tick += (_, _) => { _vite.Stop(); Relire(); };
        _g = new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory }.Select(d => Guetter(Environment.GetFolderPath(d))).ToArray();
        _p = (k, ev, h, obj, ch, th, tm) => { if (obj != 0) return; Ranger(); if (Classe(h) is "Progman" or "WorkerW") foreach (int ms in new[] { 40, 150, 400 }) Task.Delay(ms).ContinueWith(_ => Application.Current?.Dispatcher.BeginInvoke(Ranger)); }; _h = SetWinEventHook(3, 3, IntPtr.Zero, _p, 0, 0, 0); SystemEvents.DisplaySettingsChanged += Ecrans; Relire();
    }
    static void Vider() { foreach (var f in _f) f.Close(); _f.Clear(); Tous.Clear(); Widgets.Arreter(); Vivant.Arreter(); }
    static void Ecrans(object s, EventArgs e) => Application.Current?.Dispatcher.BeginInvoke(() => { if (!_actif) return; _pret = false; Vider(); Bientot(); });
    public static bool Pret => _actif && _pret;
    public static void Bientot() { if (!_actif) return; _vite.Stop(); _vite.Start(); }
    /// <summary>Après un changement de couleur.</summary>
    public static void Repeindre() { if (!_actif) return; foreach (var i in Tous) i.InvalidateVisual(); Widgets.Arreter(); if (_pret) { Widgets.Demarrer(); Ranger(); } }
    static void Ranger() { if (!_pret) return; Vivant.Ranger(); foreach (var w in Widgets.Tous) w.Ranger(); foreach (var f in _f) f.Ranger(); }
    static void Seconde()
    {
        _tours++; if (!_pret) { if (_tours % 2 == 0) Relire(); return; }
        Cacher(); if (_tours % 3 == 0) Ranger(); if (_tours % 2 != 0) return;
        var e = Flottant.Principal(); if (Apps.PleinEcran(e.Zone, e.Zone)) return; Widgets.Seconde(_tours); if (_tours % 30 == 0) Relire();
    }
    /// <summary>Widgets installés ou retirés pendant que le bureau tourne.</summary>
    public static void Widgets_() { if (!_pret) return; if (Atelier.Est("widgets")) Widgets.Demarrer(); else Widgets.Arreter(); Ranger(); }
    public static bool Mienne(IntPtr h) { foreach (var f in _f.ToArray()) if (f.H == h) return true; foreach (var w in Widgets.Tous.ToArray()) if (w.H == h) return true; return Vivant.Mienne(h); }

    public static async void Relire()
    {
        if (_lit) { _encore = true; return; } _lit = true;
        try
        {
            var l = await Coquille.Sta(() => Bureau.Tout().Select(i => (i.cle, i.nom, i.p, Element(i.cle))).ToList()); if (!_actif) return; Appliquer(l);
            if (!_pret && l.Count > 0) { _pret = true; Cacher(); Vivant.Regler(); Widgets.Demarrer(); Ranger(); Dossier.Journal($"bureau : {l.Count} elements"); }
        }
        catch (Exception e) { if (_tours < 3 || _tours % 60 == 0) Dossier.Journal("bureau maison : " + e.Message); }
        finally { _lit = false; if (_encore) { _encore = false; Bientot(); } }
    }
    public static Elem Element(string c) { try { return !Path.IsPathRooted(c) ? null : Directory.Exists(c) ? Elem.De(new DirectoryInfo(c)) : File.Exists(c) ? Elem.De(new FileInfo(c)) : null; } catch { return null; } }
    static List<(string cle, string nom, Bureau.PT p, Elem e)> _tout = [];
    /// <summary>Redessine avec la dernière lecture, sans attendre Windows.</summary>
    public static void Reafficher() { if (_tout.Count > 0 && _f.Count > 0) Appliquer(_tout); }
    public static void Appliquer(List<(string cle, string nom, Bureau.PT p, Elem e)> l)
    {
        _tout = l; var dej = new Dictionary<string, Elem>(); foreach (var i in Tous.SelectMany(i => i.Membres ?? [i])) if (i.E != null) dej[i.Cle] = i.E;
        for (int k = 0; k < l.Count; k++) if (l[k].e is { } n0 && dej.TryGetValue(l[k].cle, out var d0) && d0 != n0 && d0.Date == n0.Date && d0.Nom == n0.Nom) l[k] = (l[k].cle, l[k].nom, l[k].p, d0); // garde les images deja chargees
        var groupes = Groupes.Tous.Select(g => (g, m: g.Cles.Select(c => l.FindIndex(x => Groupes.Meme(x.cle, c) && (x.e != null || !Path.IsPathRooted(x.cle)))).Where(k => k >= 0).Select(k => l[k]).ToList())).Where(x => x.m.Count > 1).ToList(); var dedans = groupes.SelectMany(x => x.m).Select(x => x.cle).ToHashSet();
        if (_f.Count == 0) foreach (var e in Plein.Ecrans()) { var f = new Feuille(e); _f.Add(f); f.Show(); f.Poser(e.Zone); }
        var (ox, oy) = Origine(); var vus = new HashSet<string>();
        foreach (var (cle, nom, p, e) in l)
        {
            if (Path.IsPathRooted(cle) && e == null || dedans.Contains(cle)) continue; vus.Add(cle); var i = Tous.FirstOrDefault(x => x.Cle == cle); int x = ox + p.X, y = oy + p.Y; var n = e?.Titre ?? nom;
            if (i != null && i.X == x && i.Y == y && i.Nom == n && i.E == e) continue;
            bool sel = i?.Sel ?? false; if (i != null) Oter(i);
            var j = new IconePlan { Cle = cle, Nom = n, E = e, X = x, Y = y, Sel = sel }; Tous.Add(j);
            Mettre(j); if (e != null) Vignettes.Demander(e, () => j.Dispatcher.BeginInvoke(j.InvalidateVisual));
        }
        void Mettre(IconePlan j) => (_f.FirstOrDefault(f => j.X >= f.E.Zone.L && j.X < f.E.Zone.R && j.Y >= f.E.Zone.T && j.Y < f.E.Zone.B) ?? _f.FirstOrDefault(f => f.E.Principal) ?? _f[0]).Mettre(j);
        foreach (var (g, m) in groupes)
        {
            var cle = Groupes.Debut + g.Id; vus.Add(cle); var i = Tous.FirstOrDefault(x => x.Cle == cle); var chef = m.Find(k => Groupes.Meme(k.cle, g.Chef)); if (chef.cle == null) chef = m[0]; int x = ox + chef.p.X, y = oy + chef.p.Y;
            if (i != null && i.X == x && i.Y == y && i.Nom == g.Nom && i.Membres.Select(k => (k.Cle, k.E)).SequenceEqual(m.Select(k => (k.cle, k.e)))) continue; if (i != null) Oter(i);
            var j = new IconePlan { Cle = cle, Chef = chef.cle, Nom = g.Nom, X = x, Y = y, Sel = i?.Sel ?? false, Membres = m.Select(k => new IconePlan { Cle = k.cle, Nom = k.e?.Titre ?? k.nom, E = k.e }).ToList() }; Tous.Add(j); Mettre(j);
            foreach (var k in j.Membres) if (k.E != null) Vignettes.Demander(k.E, () => j.Dispatcher.BeginInvoke(() => { foreach (var v in Tous) if (v.Membres?.Any(q => q.E == k.E) == true) v.InvalidateVisual(); }));
        }
        foreach (var i in Tous.Where(i => !vus.Contains(i.Cle)).ToList()) Oter(i);
    }
    static void Oter(IconePlan i) { (i.Parent as Panel)?.Children.Remove(i); Tous.Remove(i); }

    /// <summary>Case libre la plus proche de l'endroit voulu, pour chaque icône. Une icône rangée dans un dossier laisse sa case si on la lui prend.</summary>
    public static (Dictionary<string, Bureau.PT> places, Dictionary<string, Bureau.PT> chassees) Places(List<(string cle, int x, int y)> l, double s)
    {
        var (ox, oy) = Origine(); int pl = (int)(IconePlan.L * s), ph = (int)(IconePlan.Ht * s), ax = (int)(24 * s), ay = (int)(2 * s); var ecrans = Plein.Ecrans(); Dictionary<string, Bureau.PT> d = [], ch = [];
        (int, int) C(double x, double y) => ((int)Math.Round((x - ox - ax) / pl), (int)Math.Round((y - oy - ay) / ph)); Bureau.PT Pt((int x, int y) c) => new() { X = ax + c.x * pl, Y = ay + c.y * ph };
        var bouge = l.Select(i => i.cle).ToHashSet(); var visibles = Tous.Select(i => i.Chef).ToHashSet(); var pris = Tous.Where(i => !bouge.Contains(i.Chef)).Select(i => C(i.X, i.Y)).ToHashSet();
        var caches = new Dictionary<(int, int), string>(); foreach (var t in _tout) if (!visibles.Contains(t.cle) && !bouge.Contains(t.cle)) caches[C(ox + t.p.X, oy + t.p.Y)] = t.cle; var avant = _tout.Select(t => C(ox + t.p.X, oy + t.p.Y)).ToHashSet();
        (int x, int y)? Trouver((int x, int y) c, Func<(int, int), bool> non)
        {
            for (int r = 0; r < 24; r++) for (int x = c.x - r; x <= c.x + r; x++) for (int y = c.y - r; y <= c.y + r; y++)
                    if (Math.Max(Math.Abs(x - c.x), Math.Abs(y - c.y)) == r && !non((x, y))) { int px = ox + x * pl, py = oy + y * ph; if (ecrans.Any(e => px >= e.Zone.L && px + pl <= e.Zone.R + 4 && py >= e.Zone.T && py + ph <= e.Zone.B)) return (x, y); }
            return null;
        }
        foreach (var (cle, x, y) in l)
        {
            if (Trouver(C(x, y), pris.Contains) is not { } c) continue; pris.Add(c); d[cle] = Pt(c); if (!caches.Remove(c, out var h)) continue;
            if (Trouver(c, q => pris.Contains(q) || avant.Contains(q)) is { } n) { avant.Add(n); caches[n] = h; ch[h] = Pt(n); }
        }
        return (d, ch);
    }
    /// <summary>Windows garde les places : elles sont donc les mêmes une fois l'élément retiré.</summary>
    static async void Poser(List<(string cle, int x, int y)> l, double s)
    {
        var (d, ch) = Places(l, s); for (int k = 0; k < _tout.Count; k++) if (d.TryGetValue(_tout[k].cle, out var p) || ch.TryGetValue(_tout[k].cle, out p)) _tout[k] = (_tout[k].cle, _tout[k].nom, p, _tout[k].e); Reafficher(); if (Atelier.Isole) return;
        try { await Coquille.Sta(() => { if (ch.Count > 0) Bureau.Mettre(ch); foreach (var (cle, _, _) in l.Skip(1).Where(i => Prise(i.cle))) Bureau.Mettre(new() { [cle] = d[cle] }); Bureau.Mettre(d); return 0; }); } catch (Exception e) { Dossier.Journal("rangement : " + e.Message); } Relire();
        bool Prise(string c) => l.Count == 2 && d.ContainsKey(c); // celle qui cede sa place part avant l'autre
    }
    public static void Deplacer(int dx, int dy, double s) => Poser(Tous.Where(i => i.Sel).Select(i => (i.Chef, i.X + dx, i.Y + dy)).ToList(), s);
    /// <summary>Sort une icône de son dossier et la pose sous la souris.</summary>
    public static void Sortir(Groupe g, string cle, int x, int y, double s)
    {
        var t = Tous.FirstOrDefault(i => i.Cle == Groupes.Debut + g.Id); bool chef = t != null && Groupes.Meme(t.Chef, cle); int tx = t?.X ?? 0, ty = t?.Y ?? 0; var suivant = chef ? t.Membres.FirstOrDefault(m => !Groupes.Meme(m.Cle, cle))?.Cle : null; if (suivant != null) g.Chef = suivant;
        Groupes.Retirer(g, cle); List<(string, int, int)> l = suivant != null ? [(suivant, tx, ty)] : []; l.Add((cle, x, y)); Poser(l, s);
    }
    public static void Renommer(string p)
    {
        var i = Tous.FirstOrDefault(x => Coquille.Pareil(x.Cle, p)); var nom = Path.GetFileName(p); var ext = Path.GetExtension(p).ToLowerInvariant() is ".lnk" or ".url" ? Path.GetExtension(p) : "";
        Saisie.Demander("Renommer", nom[..^ext.Length], i != null ? new Point(i.X - 20, i.Y + 92) : null, async n => { Groupes.Renomme(p, await Coquille.Renommer(IntPtr.Zero, p, n + ext)); Bientot(); });
    }
}

/// <summary>Surface du bureau sur un écran.</summary>
class Feuille : Collee
{
    const string Interne = "Atelier.Bureau"; readonly Canvas _c = new() { Background = Theme.Rien, Focusable = true, FocusVisualStyle = null };
    readonly Border _cadre = new() { BorderThickness = new Thickness(1), BorderBrush = Theme.Accent, CornerRadius = new CornerRadius(6), Background = Theme.B(30, 255, 255, 255), Visibility = Visibility.Hidden };
    Point? _bas; IconePlan _sur, _pris; bool _cadrage, _seul; HashSet<IconePlan> _avant = []; static POINT _depart;
    public Feuille(Ecran e) : base(e)
    {
        Content = _c; _c.Children.Add(_cadre); Panel.SetZIndex(_cadre, 9); AllowDrop = true;
        MouseMove += (_, ev) => Bouge(ev); MouseLeave += (_, _) => Sur(null); MouseLeftButtonDown += (_, ev) => Bas(ev); MouseLeftButtonUp += (_, _) => Haut(); MouseRightButtonUp += (_, ev) => Droit(ev.GetPosition(_c));
        DragLeave += (_, _) => Viser(null); DragOver += (_, ev) => { var po = ev.GetPosition(_c); Sur(Sous(po) is { } i && Recoit(i) ? i : null); Viser(ev.Data.GetDataPresent(Interne) ? Reunit(po) : null); ev.Effects = Effet(ev); ev.Handled = true; }; Drop += (_, ev) => { ev.Handled = true; Lache(ev); }; PreviewKeyDown += (_, ev) => Clavier_(ev);
    }
    double S => E.Echelle; IEnumerable<IconePlan> Ici => _c.Children.OfType<IconePlan>();
    public void Mettre(IconePlan i) { Canvas.SetLeft(i, (i.X - E.Zone.L) / S - 24); Canvas.SetTop(i, (i.Y - E.Zone.T) / S - 2); _c.Children.Add(i); }
    static Rect R(IconePlan i) => new(Canvas.GetLeft(i) + 10, Canvas.GetTop(i) + 2, 76, 90);
    IconePlan Sous(Point p) => Ici.FirstOrDefault(i => R(i).Contains(p));
    static bool Corbeille(IconePlan i) => i.Cle.Contains("645FF040"); static bool Recoit(IconePlan i) => i.E?.Dossier == true || Corbeille(i);
    /// <summary>Icône du bureau sur laquelle on peut en poser une autre pour faire un dossier ; il faut viser l'icône, pas le bord de la case.</summary>
    IconePlan Reunit(Point p) => Sous(p) is { } i && !Recoit(i) && (GroupeVue.Prise != null || !i.Sel) && new Rect(Canvas.GetLeft(i) + 24, Canvas.GetTop(i) + 7, 48, 48).Contains(p) ? i : null;
    IconePlan _vise; void Viser(IconePlan i) { if (_vise == i) return; if (_vise != null) _vise.Accueille = false; _vise = i; if (i != null) i.Accueille = true; }
    static void Ouvrir_(string c) { if (!Groupes.Est(c)) ClicBureau.Ouvrir(c); else if (Plan.Tous.FirstOrDefault(i => i.Cle == c) is { } g) GroupeVue.Montrer(g); }
    void Sur(IconePlan i) { if (_sur == i) return; if (_sur != null) _sur.Sur = false; _sur = i; if (i != null) i.Sur = true; }
    static bool Ctrl => (Keyboard.Modifiers & ModifierKeys.Control) != 0;
    static void Seul(IconePlan i) { foreach (var x in Plan.Tous) x.Sel = x == i; }
    static List<string> Choix() => Plan.Tous.Where(i => i.Sel).Select(i => i.Cle).ToList();
    static string Dos => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    void Bas(MouseButtonEventArgs e)
    {
        MenuF.Actuel?.Fermer(); Activate(); _c.Focus(); var p = e.GetPosition(_c); var i = Sous(p); if (e.ClickCount == 2 && i != null) { _bas = null; foreach (var c in Choix()) Ouvrir_(c); return; }
        _bas = p; _pris = i; _seul = false; if (i == null) { if (!Ctrl) Seul(null); _avant = Plan.Tous.Where(x => x.Sel).ToHashSet(); CaptureMouse(); } else if (Ctrl) i.Sel = !i.Sel; else if (!i.Sel) Seul(i); else _seul = true;
    }
    void Bouge(MouseEventArgs e)
    {
        var p = e.GetPosition(_c); if (_bas is not { } b || e.LeftButton != MouseButtonState.Pressed) { Sur(Sous(p)); return; }
        if (_pris != null) { if ((p - b).Length < 6 || !_pris.Sel) return; _bas = null; Glisser(); return; }
        if (!_cadrage && (p - b).Length < 4) return; _cadrage = true; var r = new Rect(b, p); _cadre.Visibility = Visibility.Visible; Canvas.SetLeft(_cadre, r.X); Canvas.SetTop(_cadre, r.Y); _cadre.Width = r.Width; _cadre.Height = r.Height;
        foreach (var i in Ici) i.Sel = r.IntersectsWith(R(i)) != _avant.Contains(i);
    }
    void Haut() { if (_seul && _bas != null) Seul(_pris); if (_bas != null && !Ctrl && _pris?.Membres != null) GroupeVue.Montrer(_pris); _bas = null; _cadrage = false; _cadre.Visibility = Visibility.Hidden; if (IsMouseCaptured) ReleaseMouseCapture(); }
    void Droit(Point p) { var i = Sous(p); if (i == null) Seul(null); else if (!i.Sel) Seul(i); GetCursorPos(out var c); var pt = new Point(c.X, c.Y); var l = Choix(); if (i == null) ClicBureau.Vide(pt); else if (i.Membres != null) Groupes.Menu(pt, i); else { l.RemoveAll(Groupes.Est); ClicBureau.Element(pt, l, l.Count < 2 ? null : m => { m.Ajouter("Réunir dans un dossier", "grille", () => Groupes.Reunir(i.Cle, l.Where(x => x != i.Cle))); m.Ligne(); }); } }
    void Glisser()
    {
        GetCursorPos(out _depart); var d = new DataObject(); d.SetData(Interne, "1"); var l = Choix().Where(Path.IsPathRooted).ToArray(); if (l.Length > 0) d.SetData(DataFormats.FileDrop, l);
        try { DragDrop.DoDragDrop(_c, d, DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); } catch (Exception e) { Dossier.Journal("glisser : " + e.Message); } Sur(null); Viser(null); Plan.Bientot();
    }
    static DragDropEffects Effet(DragEventArgs e) => e.Data.GetDataPresent(Interne) ? DragDropEffects.Move : !e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.None
        : (e.KeyStates & DragDropKeyStates.ControlKey) != 0 && e.AllowedEffects.HasFlag(DragDropEffects.Copy) ? DragDropEffects.Copy : e.AllowedEffects.HasFlag(DragDropEffects.Move) ? DragDropEffects.Move : e.AllowedEffects & DragDropEffects.Copy;
    async void Lache(DragEventArgs e)
    {
        var po = e.GetPosition(_c); var i = Sous(po); Sur(null); Viser(null); bool moi = e.Data.GetDataPresent(Interne); var l = (e.Data.GetData(DataFormats.FileDrop) as string[])?.ToList() ?? []; var ef = Effet(e);
        e.Effects = moi ? DragDropEffects.None : e.AllowedEffects & DragDropEffects.Copy; // le deplacement est fait ici : la source ne doit rien supprimer elle-meme
        try
        {
            if (i != null && (!i.Sel || GroupeVue.Prise != null) && l.Count > 0 && Recoit(i)) { if (Corbeille(i)) await Coquille.Supprimer(H, l, false); else await Coquille.Transferer(H, l, i.Cle, ef == DragDropEffects.Move); Plan.Bientot(); return; }
            if (moi && GroupeVue.Prise is { } s) { GetCursorPos(out var c); if (Reunit(po) is { } r) { if (Groupes.De(r.Cle) != s.g) { if (Groupes.Meme(s.g.Chef, s.cle)) Plan.Sortir(s.g, s.cle, c.X, c.Y, S); Groupes.Reunir(r.Cle, [s.cle]); } } else Plan.Sortir(s.g, s.cle, c.X, c.Y, S); return; }
            if (moi && Reunit(po) is { } cible) { Groupes.Reunir(cible.Cle, Choix()); Seul(null); return; }
            if (moi) { GetCursorPos(out var c); Plan.Deplacer(c.X - _depart.X, c.Y - _depart.Y, S); return; }
            var deja = l.Where(x => Coquille.Pareil(Path.GetDirectoryName(x), Dos)).ToList(); l.RemoveAll(deja.Contains); if (l.Count > 0) deja.AddRange(await Coquille.Transferer(H, l, Dos, ef == DragDropEffects.Move && string.Equals(Path.GetPathRoot(l[0]), Path.GetPathRoot(Dos), StringComparison.OrdinalIgnoreCase)) ?? []); if (i?.Membres != null && deja.Count > 0) Groupes.Reunir(i.Cle, deja); Plan.Bientot();
        }
        catch (Exception x) { Dossier.Journal("depot : " + x.Message); }
    }
    async void Clavier_(KeyEventArgs e)
    {
        var l = Choix(); var r = l.Where(Path.IsPathRooted).ToList(); e.Handled = true;
        try
        {
            if (e.Key == Key.System && e.SystemKey == Key.F4) { if (Atelier.Est("arret")) Arret.Montrer(); }
            else if (e.Key == Key.Enter) foreach (var c in l) Ouvrir_(c);
            else if (e.Key == Key.F2 && l.Count == 1 && Groupes.Est(l[0])) Groupes.Renommer(Plan.Tous.First(i => i.Cle == l[0]));
            else if (e.Key == Key.F2 && r.Count == 1) Plan.Renommer(r[0]);
            else if (e.Key == Key.Escape) Seul(null);
            else if (e.Key == Key.F5) Plan.Relire();
            else if (e.Key == Key.Space && r.Count > 0 && Keyboard.Modifiers == 0 && Atelier.Est("apercu")) { var t = Plan.Tous.Where(i => Path.IsPathRooted(i.Cle)).OrderBy(i => i.X).ThenBy(i => i.Y).ToList(); Coup.Basculer(r[0], d => { int n = t.FindIndex(i => i.Sel) + d; if (n < 0 || n >= t.Count) return null; foreach (var i in Plan.Tous) i.Sel = i == t[n]; return t[n].Cle; }, Ouvrir_); }
            else if (e.Key == Key.Delete && r.Count > 0) { await Coquille.Supprimer(H, r, false); Plan.Bientot(); }
            else if (Ctrl && e.Key == Key.A) foreach (var i in Plan.Tous) i.Sel = true;
            else if (Ctrl && e.Key is Key.C or Key.X && r.Count > 0) Coquille.Copier(r, e.Key == Key.X);
            else if (Ctrl && e.Key == Key.V) { var (p, c) = Coquille.Presse(); if (p.Count > 0) await Coquille.Transferer(H, p, Dos, c); Plan.Bientot(); }
            else e.Handled = false;
        }
        catch (Exception x) { Dossier.Journal("bureau, clavier : " + x.Message); }
    }
}

/* ------------------------------------------------------------------ widgets */

class Widget : Collee
{
    public readonly string Id; readonly Verre V = new(); RECT _r, _d0; POINT _d; bool _tire; public RECT Zone => _r; Action<int> _maj; public bool Vide;
    public Widget(string id, Ecran e) : base(e)
    {
        Id = id; V.Style(24, .74, new Thickness(1)); Content = V; V.Contenu.Children.Add(id switch { "horloge" => Horloge(), "calendrier" => Calendrier(), "perf" => Perf(), _ => Musique() }); Seconde(0);
        MouseLeftButtonDown += (_, _) => { GetCursorPos(out _d); _d0 = _r; _tire = true; CaptureMouse(); }; MouseMove += (_, _) => { if (!_tire) return; GetCursorPos(out var p); Aller(_d0.L + p.X - _d.X, _d0.T + p.Y - _d.Y); };
        MouseLeftButtonUp += (_, _) => { if (!_tire) return; _tire = false; ReleaseMouseCapture(); if (_r.L != _d0.L || _r.T != _d0.T) Widgets.Noter(this); }; MouseRightButtonUp += (_, _) => { GetCursorPos(out var p); Widgets.Menu(new Point(p.X, p.Y)); };
    }
    public (int w, int h) Mesure() { V.InvalidateMeasure(); V.Measure(new Size(2000, 2000)); return ((int)Math.Ceiling(V.DesiredSize.Width * E.Echelle), (int)Math.Ceiling(V.DesiredSize.Height * E.Echelle)); }
    public void Aller(int x, int y)
    {
        var (w, h) = Mesure(); int cx = x + w / 2, cy = y + h / 2; E = Plein.Ecrans().OrderBy(q => Math.Max(0, Math.Max(q.Zone.L - cx, cx - q.Zone.R)) + Math.Max(0, Math.Max(q.Zone.T - cy, cy - q.Zone.B))).First(); var z = E.Zone;
        x = Math.Clamp(x, z.L + 8, Math.Max(z.L + 8, z.R - w - 8)); y = Math.Clamp(y, z.T + 8, Math.Max(z.T + 8, z.B - h - 8)); _r = new RECT { L = x, T = y, R = x + w, B = y + h }; V.Placer(Fond.FlouDe(z), z, _r); if (!IsVisible) Show(); Poser(_r);
    }
    public void Seconde(int t) { try { _maj?.Invoke(t); } catch (Exception e) { Dossier.Journal($"widget {Id} : {e.Message}"); } }
    FrameworkElement Horloge()
    {
        var h = Plein.Centre("", 62, null, true); h.Margin = new Thickness(0, -10, 0, -4); var d = Plein.Centre("", 15.5, Theme.Accent, true); _maj = _ => { h.Text = DateTime.Now.ToString("HH:mm"); d.Text = Plein.Jour(); }; return new StackPanel { Width = 224, Margin = new Thickness(18, 20, 18, 18), Children = { h, d } };
    }
    FrameworkElement Perf()
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 16, 14, 14) }; var a = new List<(Anneau a, TextBlock t)>();
        foreach (var n in new[] { "CPU", "GPU", "RAM" }) { var an = new Anneau { Width = 64, Height = 64 }; var t = Plein.Centre("0", 15, null, true); var l = Plein.Centre(n, 12.5, Theme.Doux, false); l.Margin = new Thickness(0, 7, 0, 0); p.Children.Add(new StackPanel { Width = 76, Children = { new Grid { Children = { an, t } }, l } }); a.Add((an, t)); }
        _maj = _ => { if (!Atelier.Est("barre") || Mesures.Cpu.Count == 0) Mesures.Relever(); double[] v = [Mesures.Cpu.LastOrDefault(), Mesures.GpuVal ?? 0, Mesures.RamTotal > 0 ? 100 * Mesures.RamGo / Mesures.RamTotal : 0]; for (int i = 0; i < 3; i++) { a[i].a.V = v[i]; a[i].t.Text = $"{v[i]:0}"; } }; return p;
    }
    FrameworkElement Calendrier()
    {
        var m = Theme.Texte("", 15, null, true); m.Margin = new Thickness(8, 0, 0, 10); var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7 }; DateTime vu = default;
        _maj = _ =>
        {
            var n = DateTime.Today; if (n == vu) return; vu = n; var t = n.ToString("MMMM yyyy"); m.Text = char.ToUpper(t[0]) + t[1..]; g.Children.Clear(); foreach (var j in "LMMJVSD") g.Children.Add(C(j.ToString(), Theme.Doux, null)); int d = ((int)new DateTime(n.Year, n.Month, 1).DayOfWeek + 6) % 7; for (int i = 0; i < d; i++) g.Children.Add(new Border());
            for (int i = 1; i <= DateTime.DaysInMonth(n.Year, n.Month); i++) g.Children.Add(C(i.ToString(), i == n.Day ? Theme.Nuit : Theme.Encre, i == n.Day ? Theme.Accent : null));
        };
        return new StackPanel { Margin = new Thickness(16, 16, 16, 12), Children = { m, g } };
        static Border C(string s, Brush b, Brush f) => new() { Width = 29, Height = 29, Margin = new Thickness(1.5), CornerRadius = new CornerRadius(10), Background = f, Child = Plein.Centre(s, 12.8, b, f != null) };
    }
    FrameworkElement Musique()
    {
        var po = new Border { Width = 64, Height = 64, CornerRadius = new CornerRadius(15), Background = Theme.Survol }; var ti = Theme.Texte("", 14.5, null, true); var ar = Theme.Texte("", 13, Theme.Doux); string cle = null; var ic = Theme.Icone("lecture", 17); Vide = true;
        Touche B(System.Windows.Shapes.Path x, int a) { x.HorizontalAlignment = HorizontalAlignment.Center; var b = new Touche(x, 10) { Width = 34, Height = 32 }; b.Clic += async () => { await Media.Action(a); await Task.Delay(300); Lire(); }; return b; }
        var bt = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-7, 3, 0, 0), Children = { B(Theme.Icone("precedent", 17), -1), B(ic, 0), B(Theme.Icone("suivant", 17), 1) } }; _maj = t => { if (t % 4 == 0) Lire(); };
        return new StackPanel { Orientation = Orientation.Horizontal, Width = 260, Margin = new Thickness(14), Children = { po, new StackPanel { Width = 182, Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Children = { ti, ar, bt } } } };
        async void Lire()
        {
            var m = await Media.Lire(); var k = m == null ? "" : $"{m.Titre}|{m.Artiste}|{m.Lecture}"; if (k == cle) return; cle = k; Vide = m == null;
            if (m != null) { ti.Text = m.Titre; ar.Text = m.Artiste ?? ""; ic.Data = Geometry.Parse(Theme.Traces[m.Lecture ? "pause" : "lecture"]); po.Background = m.Pochette != null ? new ImageBrush(m.Pochette) { Stretch = Stretch.UniformToFill } : Theme.Survol; } Widgets.Voir(this);
        }
    }
}
/// <summary>Jauge ronde.</summary>
class Anneau : FrameworkElement
{
    double _v; public double V { set { if (Math.Abs(_v - value) < .5) return; _v = value; InvalidateVisual(); } }
    protected override void OnRender(DrawingContext dc)
    {
        double c = ActualWidth / 2, r = c - 4; dc.DrawEllipse(null, new Pen(Theme.Survol, 6), new Point(c, c), r, r); if (_v < .5) return; double a = Math.Clamp(_v, 0, 99.9) * 3.6 * Math.PI / 180;
        var f = new PathFigure(new Point(c, c - r), [new ArcSegment(new Point(c + r * Math.Sin(a), c - r * Math.Cos(a)), new Size(r, r), 0, a > Math.PI, SweepDirection.Clockwise, true)], false); dc.DrawGeometry(null, new Pen(Theme.Accent, 6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new PathGeometry([f]));
    }
}
static class Widgets
{
    public class Place { public bool On { get; set; } public int? X { get; set; } public int? Y { get; set; } }
    public static readonly List<Widget> Tous = []; static Dictionary<string, Place> _m; static string F => Dossier.Fichier("widgets.json");
    static readonly (string id, string nom, string ic)[] Noms = [("horloge", "Horloge", "activite"), ("perf", "Performances", "activite"), ("musique", "Musique", "note"), ("calendrier", "Calendrier", "grille")];
    static Dictionary<string, Place> M { get { if (_m != null) return _m; try { _m = JsonSerializer.Deserialize<Dictionary<string, Place>>(File.ReadAllText(F)); } catch { _m = []; } foreach (var n in Noms) _m.TryAdd(n.id, new Place { On = n.id != "calendrier" }); return _m; } }
    static void Ecrire() { try { File.WriteAllText(F, JsonSerializer.Serialize(M)); } catch (Exception e) { Dossier.Journal("widgets : " + e.Message); } }
    public static void Demarrer() { if (!Atelier.Est("widgets") && Flottant.Fige == null) return; foreach (var n in Noms) if (M[n.id].On && Tous.All(w => w.Id != n.id)) { var w = new Widget(n.id, Flottant.Principal()); Tous.Add(w); Voir(w); } }
    public static void Arreter() { foreach (var w in Tous) w.Close(); Tous.Clear(); }
    public static void Seconde(int t) { foreach (var w in Tous.ToList()) w.Seconde(t); }
    public static void Voir(Widget w) { if (!Tous.Contains(w)) return; if (w.Vide) { w.Hide(); return; } var m = M[w.Id]; if (m is { X: { } x, Y: { } y }) w.Aller(x, y); else { var (a, b) = Libre(w); w.Aller(a, b); } w.Ranger(); }
    // une place ou il ne cache aucune icone : a droite de l'ecran principal d'abord
    static (int, int) Libre(Widget w)
    {
        var (l, h) = w.Mesure(); var occ = Plan.Tous.Select(i => new RECT { L = i.X - 24, T = i.Y, R = i.X + 72, B = i.Y + 94 }).Concat(Tous.Where(o => o != w && !o.Vide).Select(o => new RECT { L = o.Zone.L - 12, T = o.Zone.T - 12, R = o.Zone.R + 12, B = o.Zone.B + 12 })).ToList();
        foreach (var e in Plein.Ecrans().OrderByDescending(e => e.Principal)) for (int x = e.Zone.R - l - 24; x >= e.Zone.L + 24; x -= 12) for (int y = e.Zone.T + 24; y + h <= e.Zone.B - 110; y += 12) { var r = new RECT { L = x, T = y, R = x + l, B = y + h }; if (!occ.Any(o => o.Touche(r))) return (x, y); }
        return (w.E.Zone.R - l - 24, w.E.Zone.T + 24);
    }
    public static void Noter(Widget w) { M[w.Id].X = w.Zone.L; M[w.Id].Y = w.Zone.T; Ecrire(); }
    static void Basculer(string id) { var m = M[id]; m.On = !m.On; Ecrire(); if (m.On) Demarrer(); else foreach (var w in Tous.Where(w => w.Id == id).ToList()) { w.Close(); Tous.Remove(w); } }
    public static void Menu(Point p) { var m = new MenuF(); foreach (var (id, nom, ic) in Noms) m.Ajouter(nom, ic, () => Basculer(id), M[id].On ? "●" : null); m.Ouvrir(p); }
}

/// <summary>Petite question : un titre, un champ.</summary>
class Saisie : Flottant
{
    readonly TextBox _q;
    public static void Demander(string titre, string valeur, Point? ou, Func<string, Task> f)
    {
        var s = new Saisie(titre, valeur, f); if (ou is { } o && Fige == null) s.E = Ecran.Tous().FirstOrDefault(x => o.X >= x.Zone.L - 30 && o.X < x.Zone.R && o.Y >= x.Zone.T && o.Y < x.Zone.B + 100) ?? s.E;
        s.Placer((w, h, z, e) => ou is { } p ? ((int)Math.Clamp(p.X, z.L + 8, z.R - w - 8), (int)(p.Y + h > z.B ? p.Y - h - 100 * e : p.Y)) : ((z.L + z.R - w) / 2, (z.T + z.B - h) / 2)); if (Fige != null) return;
        s.Activate(); PremierPlan(s.H); s._q.Focus(); Keyboard.Focus(s._q); int i = valeur.LastIndexOf('.'); s._q.Select(0, i > 0 ? i : valeur.Length);
    }
    Saisie(string titre, string valeur, Func<string, Task> f) : base(true, 18, .94)
    {
        _q = new TextBox { Text = valeur, ContextMenu = null, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Theme.Encre, CaretBrush = Theme.Accent, SelectionBrush = Theme.Accent, FontSize = 15, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
        var t = Theme.Texte(titre, 13.5, Theme.Doux); t.Margin = new Thickness(2, 0, 0, 9); var er = Theme.Texte("", 13, Theme.B(255, 0xFF, 0x7B, 0x8C)); er.Visibility = Visibility.Collapsed; er.Margin = new Thickness(2, 8, 0, 0);
        V.Contenu.Children.Add(new StackPanel { Width = 300, Margin = new Thickness(16), Children = { t, new Border { Height = 42, CornerRadius = new CornerRadius(12), Background = Theme.Plein, BorderBrush = Theme.Accent, BorderThickness = new Thickness(1), Child = _q }, er } }); Deactivated += (_, _) => Fermer();
        PreviewKeyDown += async (_, e) =>
        {
            if (e.Key == Key.Escape) Fermer(); if (e.Key != Key.Enter) return; e.Handled = true; var n = _q.Text.Trim(); if (n == "" || n == valeur) { Fermer(); return; }
            try { await f(n); Fermer(); } catch (Exception x) { er.Text = x.Message.Split('\r', '\n')[0]; er.Visibility = Visibility.Visible; }
        };
    }
}
