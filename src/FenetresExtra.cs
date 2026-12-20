using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Windows.Devices.Enumeration;
using Windows.Gaming.Input;
using static Barre.Natif;

namespace Barre;

/// <summary>Nos boutons à la place de ceux de Windows, sur la fenêtre active quand sa barre de titre est celle du système.</summary>
static class Boutons
{
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
    static IntPtr _a, _b, _c, _h; static uint _pid; static EventProc _p; static Vue1 _v; static bool _bouge;
    public static void Regler(bool v)
    {
        if (v == (_p != null)) return;
        if (!v) { foreach (var x in new[] { _a, _b, _c }) if (x != IntPtr.Zero) UnhookWinEvent(x); _a = _b = _c = _h = IntPtr.Zero; _pid = 0; _p = null; _v?.Close(); _v = null; return; }
        _p = (k, ev, h, obj, ch, t, tm) =>
        {
            try
            {
                if (obj != 0 || ch != 0) return; if (ev == 3) Cibler(h); else if (h != _h) return; else if (ev == 0xA) { _bouge = true; _v?.Cacher(); } else if (ev == 0xB) { _bouge = false; Suivre(); } else if (ev == 0x800B && !_bouge) Suivre();
            }
            catch (Exception e) { Dossier.Journal("boutons : " + e.Message); }
        };
        _a = SetWinEventHook(3, 3, IntPtr.Zero, _p, 0, 0, 0); _b = SetWinEventHook(0xA, 0xB, IntPtr.Zero, _p, 0, 0, 0); Cibler(GetForegroundWindow());
    }
    static void Cibler(IntPtr h)
    {
        _bouge = false; GetWindowThreadProcessId(h, out var pid); if (pid != _pid) { if (_c != IntPtr.Zero) UnhookWinEvent(_c); _c = IntPtr.Zero; _pid = pid; } _h = h; bool b = Bon(h, out _, out _); if (b && _c == IntPtr.Zero) _c = SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, _p, pid, 0, 0); if (b) Suivre(); else _v?.Cacher();
    }
    /// <summary>Barre de titre dessinée par Windows, avec ses trois boutons, et une fenêtre à laquelle nous pouvons parler.</summary>
    static bool Bon(IntPtr h, out RECT z, out bool seul)
    {
        z = default; seul = false; if (h == IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h)) return false; long s = GetLong(h, -16).ToInt64(), ex = GetLong(h, -20).ToInt64(); if ((s & 0xC80000) != 0xC80000 || (ex & 0x400480) != 0) return false;
        if (DwmRect(h, 5, out var b, Marshal.SizeOf<RECT>()) != 0 || b.W < 20 || b.H < 12 || !GetWindowRect(h, out var r)) return false; var o = new POINT(); ClientToScreen(h, ref o); if (o.Y - r.T < b.H * .8) return false; if (!PostMessage(h, 0, IntPtr.Zero, IntPtr.Zero)) return false;
        z = new RECT { L = r.L + b.L, T = r.T + b.T, R = r.L + b.R, B = r.T + b.B }; seul = (s & 0x30000) == 0; return true;
    }
    static void Suivre() { if (!Bon(_h, out var z, out var seul)) { _v?.Cacher(); return; } _v ??= new Vue1(); _v.Montrer(_h, z, seul); }

    internal class Vue1 : Couche
    {
        IntPtr _f; RECT _z; readonly StackPanel _p = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 7, 0) }; readonly Touche _m, _g; readonly System.Windows.Shapes.Path _ig = Theme.Icone("carre", 11); bool _la;
        internal Vue1() : base(false)
        {
            Touche B(System.Windows.Shapes.Path i, Action a, Brush f = null) { i.HorizontalAlignment = HorizontalAlignment.Center; var t = new Touche(new Grid { Children = { i } }, 8) { Width = 32, Height = 22, Margin = new Thickness(4, 0, 0, 0), Repos = f ?? Theme.Plein }; t.Peindre(); t.Clic += a; t.ClicDroit += () => { GetCursorPos(out var q); FenetreMenu.Ouvrir(_f, new Point(q.X, q.Y)); }; _p.Children.Add(t); return t; }
            _m = B(Theme.Icone("moins", 12), () => Apps.Reduire(_f)); _g = B(_ig, () => ShowWindowAsync(_f, IsZoomed(_f) ? 9 : 3)); B(Theme.Icone("croix", 12), () => PostMessage(_f, 0x112, new IntPtr(0xF060), IntPtr.Zero), Theme.B(70, Theme.Ton.R, Theme.Ton.G, Theme.Ton.B)); Content = new Border { Background = Theme.B(255, 0x16, 0x13, 0x13), Child = _p }; Show();
        }
        public void Montrer(IntPtr h, RECT z, bool seul)
        {
            bool neuve = h != _f || !_la; if (!neuve && z.L == _z.L && z.T == _z.T && z.R == _z.R && z.B == _z.B) return; _f = h; _z = z; long s = GetLong(h, -16).ToInt64(); _m.Visibility = _g.Visibility = seul ? Visibility.Collapsed : Visibility.Visible; _m.IsEnabled = (s & 0x20000) != 0; _g.IsEnabled = (s & 0x10000) != 0; _m.Opacity = _m.IsEnabled ? 1 : .35; _g.Opacity = _g.IsEnabled ? 1 : .35; _ig.Data = Geometry.Parse(Theme.Traces[IsZoomed(h) ? "restaurer" : "carre"]);
            if (neuve) { int sombre = 0x00131316; DwmSetWindowAttribute(h, 35, ref sombre, 4); } SetWindowPos(H, new IntPtr(-1), z.L, z.T, z.W, z.H, 0x10); if (!FenetreMenu.Devant(h)) SetWindowPos(H, new IntPtr(-2), 0, 0, 0, 0, 0x13); _la = true;
        }
        public void Cacher() { if (!_la) return; _la = false; SetWindowPos(H, IntPtr.Zero, -20000, -20000, 0, 0, 0x15); }
    }
}

/// <summary>Plusieurs fenêtres réunies sous une même barre d'onglets. Les onglets cachés sont des fenêtres réduites : rien n'est perdu si l'app s'arrête.</summary>
class Grappe : Couche
{
    const int Haut = 40; internal static bool Doux; /* essais : sans prendre la main */ static bool _actif; static IntPtr _a, _b; static EventProc _p; static readonly List<Grappe> _l = [];
    readonly List<(IntPtr h, IntPtr ev)> _f = []; IntPtr _n; RECT _r; bool _la, _occupe, _fini; readonly StackPanel _s = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 0, 5, 0) }; readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromMilliseconds(600) }; readonly double _e; string _vu;

    public static void Regler(bool v)
    {
        if (v == _actif) return; _actif = v; if (!v) { foreach (var g in _l.ToList()) g.Defaire(); UnhookWinEvent(_a); UnhookWinEvent(_b); _a = _b = IntPtr.Zero; _p = null; return; }
        _p = (k, ev, h, obj, ch, t, tm) => { if (obj != 0 || ch != 0 || _l.Count == 0 && ev != 0xB) return; try { if (ev == 0xB) Lacher(h); else if (ev == 3) foreach (var g in _l.ToList()) g.Devant(h); else if (ev == 0x800B) _l.FirstOrDefault(g => g._n == h)?.Suivre(); } catch (Exception e) { Dossier.Journal("onglets : " + e.Message); } };
        _a = SetWinEventHook(3, 3, IntPtr.Zero, _p, 0, 0, 0); _b = SetWinEventHook(0xB, 0xB, IntPtr.Zero, _p, 0, 0, 0);
    }
    static Grappe De(IntPtr h) => _l.FirstOrDefault(g => g._f.Any(x => x.h == h));
    static bool Bonne(IntPtr h) => IsWindow(h) && IsWindowVisible(h) && (GetLong(h, -16).ToInt64() & 0x60000) == 0x60000 && PostMessage(h, 0, IntPtr.Zero, IntPtr.Zero);
    /// <summary>Fenêtre posée sur nos onglets, ou sur une autre en tenant Maj : elles se réunissent.</summary>
    static void Lacher(IntPtr h)
    {
        GetCursorPos(out var p); var g = _l.FirstOrDefault(x => x._la && x._f.All(y => y.h != h) && x.Barre0.Contient(p.X, p.Y)); if (g != null) { De(h)?.Sortir(h, false); g.Ajouter(h); return; } if (GetAsyncKeyState(0x10) >= 0 || !Bonne(h)) return;
        foreach (var f in Apps.Ouvertes()) { if (f.H == h || !Bonne(f.H) || IsIconic(f.H)) continue; if (Contour(f.H).Contient(p.X, p.Y)) { Unir(f.H, h); return; } }
    }
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    public static void Unir(IntPtr a, IntPtr b) { if (!_actif || a == b || !Bonne(a) || !Bonne(b)) return; var g = De(a); if (g == null && De(b) is { } gb) { gb.Ajouter(a); return; } if (g == null) { g = new Grappe(a); _l.Add(g); } else if (De(b) == g) return; De(b)?.Sortir(b, false); g.Ajouter(b); }
    public static void Menu(MenuF m, IntPtr h)
    {
        if (!_actif) return; var g = De(h); if (g != null) m.Ajouter("Sortir des onglets", "onglet", () => g.Sortir(h, true));
        var l = Apps.Ouvertes().Where(f => f.H != h && Bonne(f.H) && (g == null || g._f.All(x => x.h != f.H))).Take(14).ToList(); m.Sous("Réunir en onglets", "onglet", null, x => { foreach (var f in l) { var c = f.H; x.Ajouter(Court(f.Titre), null, () => Unir(h, c), null, true, null, Apps.Pour(f).Icone); } return Task.CompletedTask; }, l.Count > 0);
    }
    static string Court(string t) => t.Length > 42 ? t[..40] + "…" : t;

    Grappe(IntPtr h) : base(false)
    {
        _n = h; _e = Ecran.Tous().FirstOrDefault(x => x.H == MonitorFromWindow(h, 2))?.Echelle ?? 1; Content = new Border { CornerRadius = new CornerRadius(14), Background = Theme.B(250, 24, 21, 21), BorderBrush = Theme.Trait, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 4), Child = _s }; Topmost = false; Show(); _f.Add((h, Ecouter(h)));
        if (IsZoomed(h)) { ShowWindow(h, 9); var i = Libre(h); GetWindowRect(h, out var w); var c = Contour(h); SetWindowPos(h, IntPtr.Zero, i.L + w.L - c.L, i.T + (int)(Haut * _e) + w.T - c.T, i.W + w.W - c.W, i.H - (int)(Haut * _e) + w.H - c.H, 0x14); } else { var c = Contour(h); var i = Libre(h); int d = i.T + (int)(Haut * _e) - c.T; if (d > 0) { GetWindowRect(h, out var w); SetWindowPos(h, IntPtr.Zero, w.L, w.T + d, w.W, Math.Min(w.H, i.B - w.T - d + (w.B - c.B)), 0x14); } }
        GetWindowRect(h, out _r); _t.Tick += (_, _) => Verifier(); _t.Start();
        MouseLeftButtonDown += (_, e) => { if (e.OriginalSource is DependencyObject o && Dans<Touche>(o)) return; GetCursorPos(out var d); var d0 = _r; CaptureMouse(); MouseEventHandler m = null; MouseButtonEventHandler u = null; m = (_, _) => { GetCursorPos(out var q); SetWindowPos(_n, IntPtr.Zero, d0.L + q.X - d.X, d0.T + q.Y - d.Y, 0, 0, 0x4015); }; u = (_, _) => { MouseMove -= m; MouseLeftButtonUp -= u; ReleaseMouseCapture(); }; MouseMove += m; MouseLeftButtonUp += u; };
    }
    static bool Dans<T>(DependencyObject o) { while (o != null) { if (o is T) return true; o = VisualTreeHelper.GetParent(o); } return false; }
    static RECT Libre(IntPtr h) { var i = new MONITORINFO { cb = Marshal.SizeOf<MONITORINFO>() }; GetMonitorInfo(MonitorFromWindow(h, 2), ref i); return i.Travail; }
    static IntPtr Ecouter(IntPtr h) { GetWindowThreadProcessId(h, out var pid); return SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, _p, pid, 0, 0); }
    RECT Barre0 { get { var c = Contour(_n); return new RECT { L = c.L, R = c.R, T = c.T - (int)(Haut * _e), B = c.T }; } }

    void Ajouter(IntPtr h) { if (_f.Any(x => x.h == h)) return; _f.Add((h, Ecouter(h))); Aller(h); }
    /// <summary>Met une fenêtre à la place de celle qui est affichée.</summary>
    async void Aller(IntPtr h)
    {
        if (_fini || _occupe) return; var avant = _n; _occupe = true; try
        {
            if (avant != h && IsWindow(avant) && !IsIconic(avant) && !IsZoomed(avant)) GetWindowRect(avant, out _r); if (IsIconic(h) || IsZoomed(h)) ShowWindow(h, Doux ? 4 : 9); SetWindowPos(h, IntPtr.Zero, _r.L, _r.T, _r.W, _r.H, 0x14); _n = h; if (!Doux) Apps.Activer(h); Dessiner(); Suivre(true);
            await Task.Delay(70); if (_fini) return; SetWindowPos(h, IntPtr.Zero, _r.L, _r.T, _r.W, _r.H, 0x14); foreach (var (x, _) in _f) if (x != h && IsWindow(x) && !IsIconic(x)) ShowWindowAsync(x, 7); Suivre(true);
        }
        catch (Exception e) { Dossier.Journal("onglets : " + e.Message); } finally { _occupe = false; }
    }
    void Devant(IntPtr h)
    {
        if (_fini || h == H) return; if (_f.Any(x => x.h == h)) { if (h != _n) Aller(h); else { Dessiner(); Suivre(true); } return; } Dessiner(); if (!_la) return; var p = IsWindow(_n) ? Natif.GetWindow(_n, 3) : IntPtr.Zero; if (p != IntPtr.Zero && p != H) SetWindowPos(H, p, 0, 0, 0, 0, 0x13);
    }
    void Suivre(bool devant = false)
    {
        if (_fini) return; if (!IsWindow(_n) || IsIconic(_n) || !IsWindowVisible(_n)) { Cacher(); return; }
        if (IsZoomed(_n)) { ShowWindow(_n, 9); var i = Libre(_n); GetWindowRect(_n, out var w); var c = Contour(_n); SetWindowPos(_n, IntPtr.Zero, i.L + w.L - c.L, i.T + (int)(Haut * _e) + w.T - c.T, i.W + w.W - c.W, i.H - (int)(Haut * _e) + w.H - c.H, 0x14); }
        GetWindowRect(_n, out _r); var b = Barre0; bool d = devant || !_la; if (d) { SetWindowPos(H, new IntPtr(-1), b.L, b.T, b.W, b.H, 0x10); if (!FenetreMenu.Devant(_n)) SetWindowPos(H, new IntPtr(-2), 0, 0, 0, 0, 0x13); } else SetWindowPos(H, IntPtr.Zero, b.L, b.T, b.W, b.H, 0x14); _la = true; Largeurs(b.W / _e);
    }
    void Cacher() { if (!_la) return; _la = false; SetWindowPos(H, IntPtr.Zero, -20000, -20000, 0, 0, 0x15); }
    void Largeurs(double l) { double w = Math.Clamp((l - 70) / Math.Max(1, _f.Count) - 4, 46, 230); foreach (var t in _s.Children.OfType<Touche>().Take(_f.Count)) t.Width = w; }
    void Dessiner()
    {
        var d = GetForegroundWindow(); var cle = string.Join("|", _f.Select(x => x.h + Titre(x.h))) + _n + (d == _n); if (cle == _vu) return; _vu = cle; _s.Children.Clear(); var fs = Apps.Ouvertes();
        foreach (var (h, _) in _f)
        {
            var x = Theme.Icone("croix", 9); x.HorizontalAlignment = HorizontalAlignment.Center; var c = new Touche(new Grid { Children = { x } }, 7) { Width = 22, Height = 22 }; c.Clic += () => PostMessage(h, 0x112, new IntPtr(0xF060), IntPtr.Zero); DockPanel.SetDock(c, Dock.Right); var f = fs.FirstOrDefault(y => y.H == h); var im = new Image { Width = 18, Height = 18, Source = f == null ? null : Apps.Pour(f).Icone, Margin = new Thickness(0, 0, 8, 0) }; var t = Theme.Texte(Titre(h), 13, h == _n ? Theme.Encre : Theme.Doux, h == _n); t.TextTrimming = TextTrimming.CharacterEllipsis;
            var b = new Touche(new DockPanel { Margin = new Thickness(10, 0, 6, 0), LastChildFill = true, Children = { c, im, t } }, 10) { Height = 28, Margin = new Thickness(2, 0, 2, 0), Actif = h == _n }; b.Clic += () => Aller(h); b.ClicMilieu += () => PostMessage(h, 0x112, new IntPtr(0xF060), IntPtr.Zero); b.ClicDroit += () => { GetCursorPos(out var q); var m = new MenuF(); m.Ajouter("Sortir des onglets", "fenetre", () => Sortir(h, true)); m.Ajouter("Séparer tout", "grille", Defaire); m.Ligne(); m.Ajouter("Fermer", "croix", () => PostMessage(h, 0x112, new IntPtr(0xF060), IntPtr.Zero)); m.Ouvrir(new Point(q.X, q.Y)); }; _s.Children.Add(b);
        }
        var pl = Theme.Icone("plus", 12); pl.HorizontalAlignment = HorizontalAlignment.Center; var a = new Touche(new Grid { Children = { pl } }, 9) { Width = 30, Height = 28, Margin = new Thickness(4, 0, 0, 0) }; a.Clic += () => { GetCursorPos(out var q); var m = new MenuF(); foreach (var f in Apps.Ouvertes().Where(f => Bonne(f.H) && _f.All(x => x.h != f.H)).Take(14)) { var c = f.H; m.Ajouter(Court(f.Titre), null, () => Unir(_n, c), null, true, null, Apps.Pour(f).Icone); } m.Ouvrir(new Point(q.X, q.Y)); }; _s.Children.Add(a); if (_la) Largeurs((_r.W) / _e);
    }
    void Verifier()
    {
        if (_occupe || _fini) return; var morts = _f.Where(x => !IsWindow(x.h) || !IsWindowVisible(x.h)).ToList(); if (morts.Count > 0) { bool affichee = morts.Any(x => x.h == _n); foreach (var m in morts) { UnhookWinEvent(m.ev); _f.Remove(m); } if (_f.Count < 2) { Defaire(); return; } if (affichee) { Aller(_f[^1].h); return; } } if (_la) Dessiner();
    }
    void Sortir(IntPtr h, bool montrer)
    {
        int i = _f.FindIndex(x => x.h == h); if (i < 0) return; UnhookWinEvent(_f[i].ev); _f.RemoveAt(i); if (montrer && IsWindow(h)) { if (IsIconic(h)) ShowWindow(h, 4); SetWindowPos(h, IntPtr.Zero, _r.L + (int)(46 * _e), _r.T + (int)(46 * _e), 0, 0, 0x15); } if (_f.Count < 2) { Defaire(); if (montrer) Apps.Activer(h); return; } if (h == _n) { _n = _f[Math.Min(i, _f.Count - 1)].h; Aller(_n); } else { _vu = null; Dessiner(); }
    }
    void Defaire()
    {
        if (_fini) return; _fini = true; _t.Stop(); _l.Remove(this); int n = 0; foreach (var (h, ev) in _f) { UnhookWinEvent(ev); if (!IsWindow(h) || h == _n && !IsIconic(h)) continue; n++; if (IsIconic(h)) ShowWindowAsync(h, 4); int d = (int)(34 * _e) * n; SetWindowPos(h, IntPtr.Zero, _r.L + d, _r.T + d, _r.W, _r.H, 0x4014); } Close();
    }
}

/// <summary>Carte quand un casque, une manette ou un clavier sans fil se connecte, avec sa batterie.</summary>
static class Appareils
{
    const string Batterie = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2", Conteneur = "System.Devices.Aep.ContainerId"; static readonly List<DeviceWatcher> _w = []; static readonly Dictionary<string, string> _noms = []; static readonly Dictionary<string, DateTime> _vus = []; static bool _actif;
    public static void Regler(bool v)
    {
        if (v == _actif) return; _actif = v; if (!v) { RawGameController.RawGameControllerAdded -= Manette; foreach (var w in _w) try { w.Stop(); } catch { } _w.Clear(); Carte1.ToutFermer(); return; }
        foreach (var s in new[] { Windows.Devices.Bluetooth.BluetoothDevice.GetDeviceSelectorFromConnectionStatus(Windows.Devices.Bluetooth.BluetoothConnectionStatus.Connected), Windows.Devices.Bluetooth.BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(Windows.Devices.Bluetooth.BluetoothConnectionStatus.Connected) })
            try { var w = DeviceInformation.CreateWatcher(s, [Conteneur]); bool pret = false; w.Added += (o, d) => { lock (_noms) _noms[d.Id] = d.Name; if (pret) _ = Arrive(d); }; w.Removed += (_, d) => { string n; lock (_noms) _noms.Remove(d.Id, out n); }; w.Updated += (_, _) => { }; w.EnumerationCompleted += (_, _) => pret = true; w.Start(); _w.Add(w); } catch (Exception e) { Dossier.Journal("appareils : " + e.Message); }
        var t = DateTime.Now; _debut = t; RawGameController.RawGameControllerAdded += Manette; _ = RawGameController.RawGameControllers.Count;
    }
    static DateTime _debut;
    static async Task Arrive(DeviceInformation d)
    {
        try { if (string.IsNullOrWhiteSpace(d.Name)) return; await Task.Delay(1800); int b = -1; if (d.Properties.TryGetValue(Conteneur, out var c) && c is Guid g) for (int i = 0; i < 3 && b < 0; i++) { foreach (var x in await DeviceInformation.FindAllAsync($"System.Devices.ContainerId:=\"{{{g}}}\"", [Batterie], DeviceInformationKind.Device)) if (x.Properties.TryGetValue(Batterie, out var v) && v is byte n && n <= 100) b = n; if (b < 0) await Task.Delay(900); } Dire(d.Name, Genre(d.Name), b); } catch (Exception e) { Dossier.Journal("appareil : " + e.Message); }
    }
    static string Genre(string n) { n = n.ToLowerInvariant(); bool A(params string[] l) => l.Any(n.Contains); return A("controller", "manette", "gamepad", "dualsense", "joy-con") ? "manette" : A("keyboard", "clavier") ? "clavier" : A("mouse", "souris", "phone", "redmi", "galaxy", "pixel") ? "bluetooth" : A("buds", "casque", "head", "ear", "airpods", "wh-", "wf-", "audio", "jbl", "bose", "sound", "speaker") ? "casque" : "bluetooth"; }
    static void Manette(object _, RawGameController m)
    {
        if (DateTime.Now - _debut < TimeSpan.FromSeconds(4)) return; try { int b = -1; var r = m.IsWireless ? m.TryGetBatteryReport() : null; if (r?.RemainingCapacityInMilliwattHours is int a && r.FullChargeCapacityInMilliwattHours is int f && f > 0) b = Math.Clamp(100 * a / f, 0, 100); Dire(string.IsNullOrWhiteSpace(m.DisplayName) ? "Manette" : m.DisplayName, "manette", b); } catch (Exception e) { Dossier.Journal("manette : " + e.Message); }
    }
    static void Dire(string nom, string ic, int bat) => Application.Current?.Dispatcher.BeginInvoke(() => { if (!_actif || _vus.TryGetValue(nom, out var t) && DateTime.Now - t < TimeSpan.FromSeconds(20)) return; _vus[nom] = DateTime.Now; if (Flottant.Fige == null && Apps.PleinEcran(Flottant.Principal().Zone, Flottant.Principal().Zone)) return; Carte1.Montrer(nom, ic, bat); });

    internal class Carte1 : Flottant
    {
        static readonly List<Carte1> _l = []; readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromSeconds(6) };
        public static void ToutFermer() { foreach (var c in _l.ToList()) c.Fermer(); }
        Carte1(string nom, string ic, int bat) : base(false, 22, .95)
        {
            var i = Theme.Icone(ic, 24); i.Stroke = Theme.Nuit; i.HorizontalAlignment = HorizontalAlignment.Center; var n = Theme.Texte(nom, 15.5, null, true); n.TextTrimming = TextTrimming.CharacterEllipsis; var d = new DockPanel { Width = 300, Margin = new Thickness(16) }; d.Children.Add(new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(16), Background = Theme.Accent, Child = i, Margin = new Thickness(0, 0, 14, 0) });
            if (bat >= 0) { var a = new Grid { Children = { new Anneau { Width = 48, Height = 48, V = bat }, Plein.Centre($"{bat}", 14, null, true) }, Margin = new Thickness(12, 0, 0, 0) }; DockPanel.SetDock(a, Dock.Right); d.Children.Add(a); } d.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { n, Theme.Texte(bat is >= 0 and < 20 ? "Batterie faible" : "Connecté", 13, bat is >= 0 and < 20 ? Theme.Accent : Theme.Doux) } });
            V.Contenu.Children.Add(d); _t.Tick += (_, _) => Fermer(); MouseEnter += (_, _) => _t.Stop(); MouseLeave += (_, _) => _t.Start(); MouseLeftButtonUp += (_, _) => Fermer();
        }
        public static void Montrer(string nom, string ic, int bat) { var c = new Carte1(nom, ic, bat); int n = _l.Count; _l.Add(c); c.Placer((w, h, z, s) => (z.R - w - (int)(14 * s), z.B - h - (int)(14 * s) - n * (h + (int)(10 * s))), 40, 0); c._t.Start(); }
        public override void Fermer() { if (Ferme) return; _t.Stop(); _l.Remove(this); base.Fermer(); }
    }
}
