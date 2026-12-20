using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Barre.Natif;

namespace Barre;

/// <summary>Lumière du soir : couleurs plus chaudes entre deux heures, sauf en jeu.</summary>
static class Nuit
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct MIX { public int cb; public RECT e, t; public uint f; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string nom; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")] static extern bool Infos(IntPtr m, ref MIX i);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDC(string p, string d, string o, IntPtr m); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr h);
    [DllImport("gdi32.dll")] static extern bool GetDeviceGammaRamp(IntPtr h, ushort[] r); [DllImport("gdi32.dll")] static extern bool SetDeviceGammaRamp(IntPtr h, ushort[] r);
    static DispatcherTimer _t, _v; static double _n, _but; static bool _essai; static string F => Dossier.Fichier("gamma.json"); static Dictionary<string, ushort[]> _o = [];
    public static bool Force; // allumee a la main jusqu'a la prochaine bascule
    public static void Regler(bool v)
    {
        if (!v) { if (_t == null) return; _t.Stop(); _t = null; _v?.Stop(); _v = null; _n = _but = 0; Rendre(); return; } if (_t == null) { Rendre(); _t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) }; _t.Tick += (_, _) => Voir(); _t.Start(); } Voir();
    }
    /// <summary>Force voulue à cette heure, de 0 à 1.</summary>
    internal static double Pour(DateTime d, int de, int a, int force) { if (de == a) return 0; double h = d.TimeOfDay.TotalHours; bool dedans = de < a ? h >= de && h < a : h >= de || h < a; return dedans ? force / 100.0 : 0; }
    static void Voir()
    {
        var c = Config.Charger(); double b = Force ? c.NuitForce / 100.0 : Pour(DateTime.Now, c.NuitDe, c.NuitA, c.NuitForce); if (b > 0) { var e = Flottant.Principal(); if (Apps.PleinEcran(e.Zone, e.Zone)) b = 0; } if (Math.Abs(b - _but) < .001) { if (b > 0 && _v == null) Mettre(b); return; } _but = b; if (_v != null) return;
        _v = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) }; _v.Tick += (_, _) => { double d = _but - _n; _n = Math.Abs(d) < .015 ? _but : _n + Math.Sign(d) * .015; Mettre(_n); if (_n == _but) { _v?.Stop(); _v = null; if (_n == 0) Rendre(); } }; _v.Start();
    }
    internal static ushort[] Rampe(ushort[] o, double n) { var r = new ushort[768]; double[] k = [1, 1 - .26 * n, 1 - .5 * n]; for (int c = 0; c < 3; c++) for (int i = 0; i < 256; i++) r[c * 256 + i] = (ushort)(o[c * 256 + i] * k[c]); return r; }
    static IEnumerable<string> Noms() { foreach (var e in Ecran.Tous()) { var i = new MIX { cb = Marshal.SizeOf<MIX>() }; if (Infos(e.H, ref i)) yield return i.nom; } }
    static void Mettre(double n)
    {
        if (Atelier.Isole) return; bool neuf = false; foreach (var e in Noms().ToList()) { var h = CreateDC(e, null, null, IntPtr.Zero); if (h == IntPtr.Zero) continue; if (!_o.ContainsKey(e)) { var r = new ushort[768]; if (GetDeviceGammaRamp(h, r)) { _o[e] = r; neuf = true; } else { DeleteDC(h); continue; } } if (neuf) { try { File.WriteAllText(F, JsonSerializer.Serialize(_o)); } catch { } neuf = false; } if (!SetDeviceGammaRamp(h, Rampe(_o[e], n)) && !_essai) { _essai = true; Dossier.Journal("lumiere du soir refusee par " + e); } DeleteDC(h); }
    }
    /// <summary>Remet les couleurs d'origine ; sert aussi au gardien après un arrêt brutal.</summary>
    public static void Rendre() { if (Atelier.Isole) return; try { if (!File.Exists(F)) return; foreach (var (e, r) in JsonSerializer.Deserialize<Dictionary<string, ushort[]>>(File.ReadAllText(F))) { var h = CreateDC(e, null, null, IntPtr.Zero); if (h == IntPtr.Zero) continue; SetDeviceGammaRamp(h, r); DeleteDC(h); } File.Delete(F); _o.Clear(); } catch (Exception e) { Dossier.Journal("lumiere : " + e.Message); } }
    static void Changer(Action<Config> f) { var c = Config.Charger(); f(c); c.Enregistrer(); Atelier.Prevenir(); }
    public static void Menu(Point p)
    {
        var c = Config.Charger(); var m = new MenuF(); m.Sous($"Début : {c.NuitDe} h", "lune", null, s => { foreach (int h in new[] { 17, 18, 19, 20, 21, 22, 23, 0 }) { int k = h; s.Ajouter($"{k} h", k == c.NuitDe ? "coche" : null, () => Changer(x => x.NuitDe = k)); } return Task.CompletedTask; }); m.Sous($"Fin : {c.NuitA} h", "soleil", null, s => { foreach (int h in new[] { 5, 6, 7, 8, 9, 10 }) { int k = h; s.Ajouter($"{k} h", k == c.NuitA ? "coche" : null, () => Changer(x => x.NuitA = k)); } return Task.CompletedTask; });
        m.Sous($"Force : {c.NuitForce} %", "reglages", null, s => { foreach (int h in new[] { 25, 40, 55, 70, 85, 100 }) { int k = h; s.Ajouter($"{k} %", k == c.NuitForce ? "coche" : null, () => Changer(x => x.NuitForce = k)); } return Task.CompletedTask; }); m.Ouvrir(p);
    }
}

/// <summary>Ondes au clic et projecteur (Ctrl deux fois). Arrêté quand un jeu est en plein écran.</summary>
static class Souris1
{
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k); static DispatcherTimer _t; static bool _onde, _ctrl, _jeu, _g, _d, _c; static int _tours; static DateTime _der; static Projecteur _p; static readonly Stack<Onde> _l = new();
    public static void Regler(bool v)
    {
        var c = Config.Charger(); _onde = c.SourisOnde; _ctrl = c.SourisCtrl; v &= _onde || _ctrl; if (v == (_t != null)) return; if (!v) { _t.Stop(); _t = null; _p?.Fin(); while (_l.Count > 0) _l.Pop().Close(); return; } _t = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(30) }; _t.Tick += (_, _) => Voir(); _t.Start();
    }
    static void Voir()
    {
        if (--_tours < 0) { _tours = 33; var e = Flottant.Principal(); _jeu = Apps.PleinEcran(e.Zone, e.Zone); } if (_jeu) return;
        if (_onde) { int a = GetAsyncKeyState(1), b = GetAsyncKeyState(2); bool g = a < 0, d = b < 0; if ((g || (a & 1) != 0) && !_g) Onde_(Theme.Ton); if ((d || (b & 1) != 0) && !_d) Onde_(Colors.White); _g = g; _d = d; }
        if (!_ctrl) return; bool c = GetAsyncKeyState(0x11) < 0; if (c == _c) return; _c = c; if (c) { if (_p != null) { _p.Fin(); _der = default; } else if (DateTime.Now - _der < TimeSpan.FromMilliseconds(380)) { _der = default; bool autre = false; for (int k = 0x20; k < 0x5B && !autre; k++) autre = GetAsyncKeyState(k) < 0; if (!autre) { _p = new Projecteur(); _p.Closed += (_, _) => _p = null; } } else _der = DateTime.Now; }
    }
    static void Onde_(Color c) { if (!GetCursorPos(out var p)) return; var o = _l.Count > 0 ? _l.Pop() : new Onde(); o.Partir(p, c, () => { if (_t == null || _l.Count > 4) o.Close(); else _l.Push(o); }); }
    public static void Menu(Point p) { var c = Config.Charger(); var m = new MenuF(); void B(string n, bool v, Action<Config> f) => m.Ajouter(n, v ? "coche" : null, () => { var x = Config.Charger(); f(x); x.Enregistrer(); Atelier.Prevenir(); }); B("Ondes au clic", c.SourisOnde, x => x.SourisOnde = !x.SourisOnde); B("Projecteur avec Ctrl deux fois", c.SourisCtrl, x => x.SourisCtrl = !x.SourisCtrl); m.Ouvrir(p); }

    internal class Onde : Couche
    {
        readonly Ellipse _e = new() { StrokeThickness = 3, RenderTransformOrigin = new Point(.5, .5), Margin = new Thickness(4) }; readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromMilliseconds(400) }; Action _fin;
        public Onde() : base(false) { SetLong(H, -20, new IntPtr(GetLong(H, -20).ToInt64() | 0x20)); Content = _e; _t.Tick += (_, _) => { _t.Stop(); Hide(); _fin(); }; }
        public void Partir(POINT p, Color c, Action fin)
        {
            _fin = fin; GetDpiForMonitor(MonitorDe(p), 0, out var d, out _); int r = (int)(30 * Math.Max(96, d) / 96.0); _e.Stroke = new SolidColorBrush(c); _e.Fill = new SolidColorBrush(Color.FromArgb(40, c.R, c.G, c.B)); var s = new ScaleTransform(.25, .25); _e.RenderTransform = s; _e.BeginAnimation(OpacityProperty, null); _e.Opacity = .95; if (!IsVisible) Show(); Poser(new RECT { L = p.X - r, T = p.Y - r, R = p.X + r, B = p.Y + r }); Theme.Anime(s, ScaleTransform.ScaleXProperty, 1, 340); Theme.Anime(s, ScaleTransform.ScaleYProperty, 1, 340); Theme.Anime(_e, OpacityProperty, 0, 380); _t.Start();
        }
        [DllImport("user32.dll", EntryPoint = "MonitorFromPoint")] static extern IntPtr MonitorFromPoint(POINT p, uint f); static IntPtr MonitorDe(POINT p) => MonitorFromPoint(p, 2);
    }
    /// <summary>Assombrit tout sauf un rond autour de la souris.</summary>
    internal class Projecteur : Couche
    {
        readonly EllipseGeometry _r = new() { RadiusX = 900, RadiusY = 900 }; readonly RectangleGeometry _z = new(); readonly System.Windows.Shapes.Path _f = new() { Fill = Theme.B(175, 0, 0, 0), Opacity = 0 }; readonly DispatcherTimer _t = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(12) }; readonly Ecran _e; int _n; bool _fin;
        public Projecteur(POINT? ou = null) : base(false)
        {
            SetLong(H, -20, new IntPtr(GetLong(H, -20).ToInt64() | 0x20)); GetCursorPos(out var p); if (ou is { } o) p = o; _e = Flottant.Fige ?? Ecran.Tous().FirstOrDefault(x => p.X >= x.Zone.L && p.X < x.Zone.R && p.Y >= x.Zone.T && p.Y < x.Zone.B) ?? Flottant.Principal(); _z.Rect = new Rect(0, 0, _e.Zone.W / _e.Echelle + 4, _e.Zone.H / _e.Echelle + 4); _f.Data = new CombinedGeometry(GeometryCombineMode.Exclude, _z, _r); Content = _f; Suivre(p); Show(); Poser(_e.Zone); Theme.Anime(_f, OpacityProperty, 1, 160); Theme.Anime(_r, EllipseGeometry.RadiusXProperty, 110, 260); Theme.Anime(_r, EllipseGeometry.RadiusYProperty, 110, 260);
            if (ou != null) return; _t.Tick += (_, _) => { if (GetCursorPos(out var q)) Suivre(q); if (++_n > 190 || GetAsyncKeyState(1) < 0 || GetAsyncKeyState(0x1B) < 0) Fin(); }; _t.Start();
        }
        void Suivre(POINT p) => _r.Center = new Point((p.X - _e.Zone.L) / _e.Echelle, (p.Y - _e.Zone.T) / _e.Echelle);
        public void Fin() { if (_fin) return; _fin = true; Theme.Anime(_f, OpacityProperty, 0, 180); var d = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(190) }; d.Tick += (_, _) => { d.Stop(); _t.Stop(); Close(); }; d.Start(); }
    }
}

/// <summary>Tour des fenêtres toutes les deux secondes, partagé : places par écran, apps bloquées, dernière app fermée.</summary>
static class Ronde
{
    [StructLayout(LayoutKind.Sequential)] struct PLACE { public int n, f, cmd; public POINT min, max; public RECT normal; }
    [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref PLACE p); [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr h, ref PLACE p); [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h); [DllImport("user32.dll")] static extern IntPtr HungWindowFromGhostWindow(IntPtr h);
    static DispatcherTimer _t; static bool _places, _bloque, _rouvrir;
    public static void Places(bool v) { _places = v; if (!v) { _par.Clear(); _cle = null; } Marche(); } public static void Bloque(bool v) { _bloque = v; if (!v) { foreach (var c in _cartes.Values.ToList()) c.Fermer(); _depuis.Clear(); } Marche(); } public static void Rouvrir_(bool v) { _rouvrir = v; if (!v) { _fermees.Clear(); _avant = null; } Marche(); }
    static void Marche() { bool v = _places || _bloque || _rouvrir; if (v == (_t != null)) return; if (!v) { _t.Stop(); _t = null; return; } _t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) }; _t.Tick += (_, _) => { try { Tour(); } catch (Exception e) { Dossier.Journal("ronde : " + e.Message); } }; _t.Start(); }
    static void Tour() { var l = Apps.Ouvertes(); if (_places) Noter(l); if (_bloque) Bloquees(l); if (_rouvrir) Fermees(l); }

    /* places */
    static readonly Dictionary<string, Dictionary<IntPtr, PLACE>> _par = []; static string _cle; static int _calme;
    static string Cle() => string.Join("|", Ecran.Tous().Select(e => $"{e.Zone.L},{e.Zone.T},{e.Zone.W},{e.Zone.H}").Order());
    static void Noter(List<Fen> l)
    {
        var k = Cle(); if (k != _cle) { bool retour = _cle != null && _par.ContainsKey(k); _cle = k; _calme = retour ? -2 : 3; return; } if (_calme == -2) { _calme = -1; return; } if (_calme == -1) { _calme = 3; Remettre(_par[k]); return; } if (_calme > 0) { _calme--; return; }
        var d = new Dictionary<IntPtr, PLACE>(); foreach (var f in l) { var p = new PLACE { n = Marshal.SizeOf<PLACE>() }; if (GetWindowPlacement(f.H, ref p)) d[f.H] = p; } _par[k] = d; if (_par.Count > 8) _par.Remove(_par.Keys.First(x => x != k));
    }
    static void Remettre(Dictionary<IntPtr, PLACE> d) { int n = 0; foreach (var (h, p) in d) { if (!IsWindow(h) || IsHungAppWindow(h)) continue; var a = new PLACE { n = Marshal.SizeOf<PLACE>() }; if (!GetWindowPlacement(h, ref a) || a.normal.Equals(p.normal) && a.cmd == p.cmd) continue; var q = p; q.f |= 4; if (q.cmd == 3) { var r = q; r.cmd = 9; SetWindowPlacement(h, ref r); } SetWindowPlacement(h, ref q); n++; } Dossier.Journal($"ecrans revenus : {n} fenetre(s) remises"); }

    /* app bloquee */
    static readonly Dictionary<IntPtr, int> _depuis = []; static readonly Dictionary<uint, Bloquee> _cartes = [];
    static void Bloquees(List<Fen> l)
    {
        var vus = new Dictionary<IntPtr, Fen>(); foreach (var f in l) { if (Classe(f.H) == "Ghost") { IntPtr v; try { v = HungWindowFromGhostWindow(f.H); } catch { continue; } if (v == IntPtr.Zero) continue; GetWindowThreadProcessId(v, out var pid); var (exe, au) = Processus(pid); vus[v] = new Fen { H = v, Pid = pid, Exe = exe, Aumid = au, Titre = f.Titre }; } else if (IsHungAppWindow(f.H)) vus[f.H] = f; }
        foreach (var h in _depuis.Keys.Where(h => !vus.ContainsKey(h)).ToList()) _depuis.Remove(h); foreach (var (p, c) in _cartes.ToList()) if (!vus.Values.Any(f => f.Pid == p)) c.Fermer();
        foreach (var (h, f) in vus) { int n = _depuis[h] = _depuis.GetValueOrDefault(h) + 1; if (n != 4 || f.Exe == null || _cartes.ContainsKey(f.Pid) || System.IO.Path.GetFileName(f.Exe).ToLowerInvariant() is "explorer.exe" or "parure.exe") continue; var e = Flottant.Principal(); if (Apps.PleinEcran(e.Zone, e.Zone)) { _depuis[h] = 3; continue; } uint pid = f.Pid; var a = Apps.PourExe(f.Exe); var c = new Bloquee(a.Nom, a.Icone, () => Tuer(pid), () => _depuis[h] = -26); _cartes[pid] = c; c.Closed += (_, _) => _cartes.Remove(pid); c.Montrer(_cartes.Count - 1); }
    }
    static void Tuer(uint pid) { try { Process.GetProcessById((int)pid).Kill(true); } catch (Exception e) { Dossier.Journal("fermer l'app bloquee : " + e.Message); } }

    /* derniere app fermee */
    static Dictionary<string, Fen> _avant; static readonly List<Fen> _fermees = [];
    static void Fermees(List<Fen> l)
    {
        var d = new Dictionary<string, Fen>(); foreach (var f in l) if (f.Exe != null && !f.Exe.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase) && !f.Exe.EndsWith(@"\explorer.exe", StringComparison.OrdinalIgnoreCase)) d[f.Cle] = f; if (_avant != null) foreach (var (k, f) in _avant) if (!d.ContainsKey(k)) { _fermees.RemoveAll(x => x.Cle == k); _fermees.Add(f); if (_fermees.Count > 15) _fermees.RemoveAt(0); } _avant = d; _fermees.RemoveAll(x => d.ContainsKey(x.Cle));
    }
    /// <summary>Win + Maj + T : relance la dernière app fermée.</summary>
    public static void Rouvrir() { if (_avant != null) Fermees(Apps.Ouvertes()); if (_fermees.Count == 0) { Vignette0.Dire("Aucune app fermée"); return; } var f = _fermees[^1]; _fermees.RemoveAt(_fermees.Count - 1); Apps.Pour(f).Lancer(); }
}

/// <summary>Une app ne répond plus.</summary>
class Bloquee : Flottant
{
    public Bloquee(string nom, ImageSource icone, Action tuer, Action attendre) : base(false, 22, .95)
    {
        var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Theme.Texte(nom, 15.5, null, true), Theme.Texte("Ne répond plus", 13, Theme.Doux) } }; var im = new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(16), Background = Theme.Survol, Margin = new Thickness(0, 0, 14, 0), Child = new Image { Source = icone, Width = 30, Height = 30 } };
        Touche B(string s, bool fort, Action a) { var y = Theme.Texte(s, 14.5, fort ? Theme.Nuit : Theme.Encre, fort); y.HorizontalAlignment = HorizontalAlignment.Center; var b = new Touche(y, 13) { Height = 40, Repos = fort ? Theme.Accent : Theme.Plein, Margin = new Thickness(4, 0, 4, 0) }; b.Peindre(); b.Clic += () => { Fermer(); a(); }; return b; }
        V.Contenu.Children.Add(new StackPanel { Width = 332, Margin = new Thickness(18), Children = { new DockPanel { Children = { im, t } }, new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(-4, 16, -4, 0), Children = { B("Attendre", true, attendre), B("Forcer à quitter", false, tuer) } } } });
    }
    public void Montrer(int n) => Placer((w, h, z, s) => (z.R - w - (int)(14 * s), z.B - h - (int)(14 * s) - n * (h + (int)(10 * s))), 40, 0);
}
