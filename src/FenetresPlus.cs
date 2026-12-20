using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Barre.Natif;

namespace Barre;

/// <summary>Menu des barres de titre et déplacement des fenêtres avec la touche Windows. Le crochet de la souris n'est posé que le temps utile, jamais dans un jeu en plein écran.</summary>
static class Gestes
{
    delegate IntPtr Proc(int c, IntPtr w, IntPtr l); delegate void TProc(IntPtr h, uint m, IntPtr id, uint t);
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct MS { public POINT p; public uint data, flags, time; public IntPtr x; }
    [StructLayout(LayoutKind.Sequential)] struct PLACE { public int n, f, cmd; public POINT min, max; public RECT normal; }
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr m, uint t);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG m);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint t, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, TProc p);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref PLACE p);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string s);

    static uint _fil; static IntPtr _h; static Proc _p; static TProc _t; static volatile bool _titre, _bouger;
    static bool _roue, _molette;
    public static void Regler(bool titre, bool bouger, bool roue = false)
    {
        _titre = titre; _bouger = bouger; _roue = roue; bool v = titre || bouger || roue; if (!v) FenetreMenu.ToutRendre(); if (v == (_fil != 0)) return; if (!v) { PostThreadMessage(_fil, 0x12, IntPtr.Zero, IntPtr.Zero); _fil = 0; return; }
        var pret = new ManualResetEventSlim();
        new Thread(() =>
        {
            _fil = GetCurrentThreadId(); _p = Crochet; _t = (_, _, _, _) => Verifier(); SetTimer(IntPtr.Zero, IntPtr.Zero, 40, _t); pret.Set();
            while (GetMessage(out var m, IntPtr.Zero, 0, 0) > 0) DispatchMessage(ref m); if (_h != IntPtr.Zero) UnhookWindowsHookEx(_h); _h = IntPtr.Zero;
        }) { IsBackground = true, Name = "gestes", Priority = ThreadPriority.AboveNormal }.Start(); pret.Wait(2000);
    }
    static bool Win => GetAsyncKeyState(0x5B) < 0 || GetAsyncKeyState(0x5C) < 0;
    static readonly HashSet<string> _jamais = ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "TopLevelWindowForOverflowXamlIsland", "#32768", "Xaml_WindowedPopupClass"];
    /// <summary>Fenêtre sous la souris que l'on peut bouger : ni le bureau, ni un jeu en plein écran, ni un panneau.</summary>
    static IntPtr Cible(POINT p, out RECT r)
    {
        r = default; var h = GetAncestor(WindowFromPoint(p), 2); if (h == IntPtr.Zero || !GetWindowRect(h, out r) || IsIconic(h) || _jamais.Contains(Classe(h))) return IntPtr.Zero;
        long s = GetLong(h, -16).ToInt64(), ex = GetLong(h, -20).ToInt64(); if ((ex & (0x80 | 0x08000000)) != 0 || (s & 0x40000000) != 0) return IntPtr.Zero; bool cadre = (s & 0xC00000) == 0xC00000;
        var i = new MONITORINFO { cb = Marshal.SizeOf<MONITORINFO>() }; if (!GetMonitorInfo(MonitorFromWindow(h, 2), ref i)) return IntPtr.Zero; return r.Contient(i.Ecran) && !(cadre && IsZoomed(h)) ? IntPtr.Zero : h;
    }
    static POINT _vu; static bool _haut;
    static bool PresDuTitre(POINT p)
    {
        if (p.X == _vu.X && p.Y == _vu.Y) return _haut; _vu = p; var h = Cible(p, out var r); return _haut = h != IntPtr.Zero && p.Y - r.T < 90 && (GetLong(h, -16).ToInt64() & 0x80000) != 0;
    }
    static void Verifier()
    {
        if (!GetCursorPos(out var p)) return; bool v = _quoi != 0 || _droit != IntPtr.Zero || _avale || _molette || (_bouger || _roue) && Win || _titre && PresDuTitre(p);
        if (v && _h == IntPtr.Zero) _h = SetWindowsHookEx(14, _p, GetModuleHandle(null), 0); else if (!v && _h != IntPtr.Zero) { UnhookWindowsHookEx(_h); _h = IntPtr.Zero; }
    }
    static int Touche0(IntPtr h, POINT p) => SendMessageTimeout(h, 0x84, IntPtr.Zero, new IntPtr((p.Y & 0xFFFF) << 16 | p.X & 0xFFFF), 2, 60, out var r) == IntPtr.Zero ? 0 : r.ToInt32();

    static int _quoi; /* 1 déplace, 2 agrandit */ static IntPtr _f, _droit; static POINT _d; static RECT _r; static int _cx, _cy; static long _dernier; static bool _avale;
    static IntPtr Crochet(int c, IntPtr w, IntPtr l)
    {
        if (c != 0) return CallNextHookEx(IntPtr.Zero, c, w, l); var m = Marshal.PtrToStructure<MS>(l); int e = w.ToInt32();
        if (_quoi != 0)
        {
            if (e == 0x200) { var t = Environment.TickCount64; if (t - _dernier >= 7) { _dernier = t; Appliquer(m.p); } }
            else if (_quoi == 1 && e == 0x202 || _quoi == 2 && e == 0x205) { Appliquer(m.p); _quoi = 0; return 1; }
            else if (e != 0x200) return 1; return CallNextHookEx(IntPtr.Zero, c, w, l);
        }
        if (_avale && e is 0x202 or 0x205) { _avale = false; return 1; }
        if (_molette && e == 0x208) { _molette = false; return 1; }
        if (_roue && e == 0x207 && Win && (Cible(m.p, out _) != IntPtr.Zero || _jamais.Contains(Classe(GetAncestor(WindowFromPoint(m.p), 2))))) { Clavier.Servi(); FinWin(0); _molette = true; var q = m.p; Application.Current?.Dispatcher.BeginInvoke(() => Roue.Ouvrir(q.X, q.Y)); return 1; }
        if (_bouger && e is 0x201 or 0x204 or 0x20A && Win)
        {
            var h = Cible(m.p, out var r); if (h == IntPtr.Zero) return CallNextHookEx(IntPtr.Zero, c, w, l); Clavier.Servi(); FinWin(0);
            if (e == 0x20A) { int d = (short)(m.data >> 16) > 0 ? 6 : -6; Application.Current?.Dispatcher.BeginInvoke(() => FenetreMenu.Opacite(h, FenetreMenu.Opacite(h) + d)); return 1; }
            Saisir(h, r, m.p, e == 0x201 ? 1 : 2); return 1;
        }
        if (_titre && e == 0x204) { var h = Cible(m.p, out _); if (h != IntPtr.Zero && Touche0(h, m.p) is 2 or 3) { _droit = h; return 1; } }
        if (e == 0x205 && _droit != IntPtr.Zero) { var h = _droit; _droit = IntPtr.Zero; var p = m.p; Application.Current?.Dispatcher.BeginInvoke(() => FenetreMenu.Ouvrir(h, new Point(p.X, p.Y))); return 1; }
        return CallNextHookEx(IntPtr.Zero, c, w, l);
    }
    static void Saisir(IntPtr h, RECT r, POINT p, int quoi)
    {
        if (IsZoomed(h))
        {
            if (quoi == 2) { _avale = true; return; }
            var pl = new PLACE { n = Marshal.SizeOf<PLACE>() }; GetWindowPlacement(h, ref pl); int nw = Math.Max(200, pl.normal.W), nh = Math.Max(150, pl.normal.H); double k = (double)(p.X - r.L) / Math.Max(1, r.W); ShowWindowAsync(h, 9);
            r = new RECT { L = p.X - (int)(k * nw), T = p.Y - Math.Min(p.Y - r.T, 24) }; r.R = r.L + nw; r.B = r.T + nh; SetWindowPos(h, IntPtr.Zero, r.L, r.T, nw, nh, 0x4014);
        }
        (_f, _d, _r) = (h, p, r); _cx = p.X < r.L + r.W / 2 ? -1 : 1; _cy = p.Y < r.T + r.H / 2 ? -1 : 1; _quoi = quoi; if (GetForegroundWindow() != h) Application.Current?.Dispatcher.BeginInvoke(() => Apps.Activer(h));
    }
    internal static RECT Calcul(RECT r, int dx, int dy, int quoi, int cx, int cy)
    {
        if (quoi == 1) return new RECT { L = r.L + dx, T = r.T + dy, R = r.R + dx, B = r.B + dy };
        if (cx < 0) r.L = Math.Min(r.L + dx, r.R - 160); else r.R = Math.Max(r.R + dx, r.L + 160); if (cy < 0) r.T = Math.Min(r.T + dy, r.B - 100); else r.B = Math.Max(r.B + dy, r.T + 100); return r;
    }
    static void Appliquer(POINT p) { var r = Calcul(_r, p.X - _d.X, p.Y - _d.Y, _quoi, _cx, _cy); SetWindowPos(_f, IntPtr.Zero, r.L, r.T, r.W, r.H, _quoi == 1 ? 0x4015u : 0x4014u); }
}

/// <summary>Remplace le menu système des fenêtres (clic droit sur le titre, Alt + Espace).</summary>
static class FenetreMenu
{
    static readonly Dictionary<IntPtr, bool> _clair = []; /* vrai : la fenetre n'etait pas deja translucide */ static readonly HashSet<IntPtr> _devant = [];
    [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint c, out byte a, out uint f);
    public static bool Devant(IntPtr h) => (GetLong(h, -20).ToInt64() & 8) != 0;
    public static void Devant(IntPtr h, bool v) { SetWindowPos(h, new IntPtr(v ? -1 : -2), 0, 0, 0, 0, 0x4013); if (v) _devant.Add(h); else _devant.Remove(h); }
    public static int Opacite(IntPtr h) => (GetLong(h, -20).ToInt64() & 0x80000) != 0 && GetLayeredWindowAttributes(h, out _, out var a, out var f) && (f & 2) != 0 ? (int)Math.Round(a / 2.55) : 100;
    public static void Opacite(IntPtr h, int v)
    {
        v = Math.Clamp(v, 25, 100); long ex = GetLong(h, -20).ToInt64(); bool couche = (ex & 0x80000) != 0; if (v == 100 && !couche) return; if (!_clair.ContainsKey(h)) { _clair[h] = !couche; foreach (var x in _clair.Keys.Where(x => !IsWindow(x)).ToList()) _clair.Remove(x); }
        if (!couche) SetLong(h, -20, new IntPtr(ex | 0x80000)); SetLayeredWindowAttributes(h, 0, (byte)(v * 2.55), 2); if (v == 100 && _clair.Remove(h, out bool posee) && posee) SetLong(h, -20, new IntPtr(GetLong(h, -20).ToInt64() & ~0x80000L));
    }
    /// <summary>L'élément est retiré ou l'app s'arrête : chaque fenêtre redevient comme avant.</summary>
    public static void ToutRendre() { foreach (var h in _clair.Keys.ToList()) if (IsWindow(h)) Opacite(h, 100); foreach (var h in _devant.ToList()) if (IsWindow(h)) Devant(h, false); Voile.Lever(); foreach (var m in Miniature.Toutes.ToList()) m.Fermer(); }

    /// <summary>Alt + Espace : sous le coin de la fenêtre active.</summary>
    public static void Active() { var h = GetForegroundWindow(); if (h == IntPtr.Zero) return; var r = Contour(h); Ouvrir(h, new Point(r.L + 12, r.T + 44)); }
    public static void Ouvrir(IntPtr h, Point p)
    {
        if (!IsWindow(h)) return; long s = GetLong(h, -16).ToInt64(); bool grand = IsZoomed(h), petit = IsIconic(h), taille = (s & 0x40000) != 0; var m = new MenuF(); GetWindowThreadProcessId(h, out var pid); var exe = Processus(pid).exe; var ec = Ecran.Tous(); var moi = MonitorFromWindow(h, 2);
        if (grand || petit) m.Ajouter("Restaurer", "restaurer", () => ShowWindowAsync(h, 9)); else m.Ajouter("Agrandir", "carre", () => ShowWindowAsync(h, 3), null, (s & 0x10000) != 0); m.Ajouter("Réduire", "moins", () => Apps.Reduire(h), null, (s & 0x20000) != 0); m.Ligne();
        bool dv = Devant(h); m.Ajouter("Toujours devant", dv ? "coche" : "epingle", () => Devant(h, !dv), null, true, dv ? Theme.Accent : null); bool vo = Voile.Sur == h; m.Ajouter("Estomper le reste", vo ? "coche" : "lune", () => { if (vo) Voile.Lever(); else Voile.Poser_(h); }, null, true, vo ? Theme.Accent : null); m.Ajouter("Miniature flottante", "volet", () => Miniature.De(h), null, !petit);
        int op = Opacite(h); m.Sous("Opacité", "oeil", null, x => { foreach (int v in new[] { 100, 90, 80, 65, 50, 35 }) x.Ajouter($"{v} %", v == op ? "coche" : null, () => Opacite(h, v)); return Task.CompletedTask; }, !Classe(h).StartsWith("HwndWrapper")); m.Ligne();
        if (ec.Count > 1) m.Sous("Envoyer vers", "filaire", null, x => { int n = 0; foreach (var e in ec.OrderBy(e => e.Zone.L)) { n++; if (e.H != moi) { var c = e; x.Ajouter($"Écran {n}" + (e.Principal ? " (principal)" : ""), "bureau", () => Envoyer(h, c)); } } return Task.CompletedTask; });
        Grappe.Menu(m, h); m.Ajouter("Centrer", "capture", () => Centrer(h, 0, 0), null, !grand); m.Sous("Taille", "grand", null, x => { foreach (var (w, ht) in new[] { (1920, 1080), (1600, 900), (1280, 720), (1080, 1080), (608, 1080) }) x.Ajouter($"{w} × {ht}", null, () => Centrer(h, w, ht)); return Task.CompletedTask; }, taille);
        m.Ligne(); if (exe != null) m.Ajouter("Emplacement de l'app", "dossier", () => { if (Remplace.Actif) Fichiers.Ouvrir(Path.GetDirectoryName(exe)); else MenusSys.Lancer("explorer.exe", $"/select,\"{exe}\""); }); m.Ajouter("Fermer", "croix", () => Apps.Fermer(h), "Alt F4"); m.Ouvrir(p);
    }
    static RECT Libre(IntPtr mon) { var i = new MONITORINFO { cb = Marshal.SizeOf<MONITORINFO>() }; GetMonitorInfo(mon, ref i); return i.Travail; }
    static void Centrer(IntPtr h, int w, int ht)
    {
        if (IsZoomed(h)) ShowWindow(h, 9); GetWindowRect(h, out var r); var c = Contour(h); var z = Libre(MonitorFromWindow(h, 2)); int bx = r.W - c.W, by = r.H - c.H; if (w > 0) { w = Math.Min(w, z.W) + bx; ht = Math.Min(ht, z.H) + by; } else (w, ht) = (r.W, r.H);
        SetWindowPos(h, IntPtr.Zero, z.L + (z.W - w) / 2, z.T + (z.H - ht + by / 2) / 2, w, ht, 0x4014);
    }
    static void Envoyer(IntPtr h, Ecran e)
    {
        bool g = IsZoomed(h); if (g) ShowWindow(h, 9); GetWindowRect(h, out var r); var a = Libre(MonitorFromWindow(h, 2)); var b = Libre(e.H); int w = Math.Min(r.W, b.W), ht = Math.Min(r.H, b.H); double kx = a.W > r.W ? Math.Clamp((double)(r.L - a.L) / (a.W - r.W), 0, 1) : .5, ky = a.H > r.H ? Math.Clamp((double)(r.T - a.T) / (a.H - r.H), 0, 1) : .5;
        SetWindowPos(h, IntPtr.Zero, b.L + (int)((b.W - w) * kx), b.T + (int)((b.H - ht) * ky), w, ht, 0x14); if (g) ShowWindowAsync(h, 3); Apps.Activer(h);
    }
}

/// <summary>Assombrit tout sauf une fenêtre, jusqu'à ce qu'on passe à une autre.</summary>
class Voile : Couche
{
    static readonly List<Voile> _l = []; static DispatcherTimer _t; public static IntPtr Sur { get; private set; }
    Voile(Ecran e) : base(false)
    {
        Topmost = false; var f = new Grid { Background = Theme.B(190, 6, 5, 6), Opacity = 0 }; Content = f; MouseDown += (_, _) => Lever(); Show(); SetWindowPos(H, Sur, e.Zone.L, e.Zone.T, e.Zone.W, e.Zone.H, 0x10); Theme.Anime(f, OpacityProperty, 1, 220);
    }
    public static void Poser_(IntPtr h)
    {
        Lever(); Sur = h; Apps.Activer(h); foreach (var e in Ecran.Tous()) _l.Add(new Voile(e)); int n = 0; _t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _t.Tick += (_, _) => { n++; var d = GetForegroundWindow(); GetWindowThreadProcessId(d, out var a); GetWindowThreadProcessId(Sur, out var b); if (!IsWindow(Sur) || IsIconic(Sur) || n > 4 && a != b && a != Environment.ProcessId && d != IntPtr.Zero) { Lever(); return; } var av = Sur; foreach (var v in _l) { SetWindowPos(v.H, av, 0, 0, 0, 0, 0x13); av = v.H; } }; _t.Start();
    }
    public static void Lever() { _t?.Stop(); _t = null; Sur = IntPtr.Zero; foreach (var v in _l) { var x = v; Theme.Anime((UIElement)x.Content, OpacityProperty, 0, 150); Task.Delay(170).ContinueWith(_ => x.Dispatcher.BeginInvoke(x.Close)); } _l.Clear(); }
}

/// <summary>Copie vivante d'une fenêtre, toujours devant, que l'on pose où l'on veut.</summary>
class Miniature : Couche
{
    public static readonly List<Miniature> Toutes = []; readonly IntPtr _src; IntPtr _v; readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromMilliseconds(400) }; RECT _r, _d0; POINT _d; bool _tire, _bouge; double _l = 400, _ra = 1.6; readonly double _s; const double Pied = 32, Bord = 5;
    Miniature(IntPtr h) : base(false)
    {
        _src = h; var e = Flottant.Fige ?? Ecran.Tous().First(x => x.H == MonitorFromWindow(h, 2)); _s = e.Echelle; if (DwmRegisterThumbnail(H, h, out _v) == 0 && DwmQueryThumbnailSourceSize(_v, out var t) == 0 && t.H > 0) _ra = Math.Clamp((double)t.W / t.H, .3, 4); if (_ra < 1) _l = 400 * _ra;
        var x = Theme.Icone("croix", 12); x.HorizontalAlignment = HorizontalAlignment.Center; var c = new Touche(new Grid { Children = { x } }, 8) { Width = 28, Height = 24, Margin = new Thickness(6, 0, 4, 0) }; c.Clic += Fermer; DockPanel.SetDock(c, Dock.Right); var n = Theme.Texte(Titre(h), 12.5, Theme.Doux); n.Margin = new Thickness(10, 0, 0, 1);
        var p = new DockPanel { Height = Pied, VerticalAlignment = VerticalAlignment.Bottom, Children = { c, n } }; Content = new Border { CornerRadius = new CornerRadius(14), Background = Theme.B(255, 22, 19, 19), BorderBrush = Theme.B(70, 255, 255, 255), BorderThickness = new Thickness(1), Child = new Grid { Children = { p } } };
        MouseLeftButtonDown += (_, ev) => { if (ev.ClickCount == 2) { Apps.Activer(_src); return; } GetCursorPos(out _d); _d0 = _r; _tire = true; _bouge = false; CaptureMouse(); }; MouseMove += (_, _) => { if (!_tire) return; GetCursorPos(out var q); int dx = q.X - _d.X, dy = q.Y - _d.Y; if (!_bouge && Math.Abs(dx) + Math.Abs(dy) < 5) return; _bouge = true; _r = new RECT { L = _d0.L + dx, T = _d0.T + dy, R = _d0.R + dx, B = _d0.B + dy }; Poser(_r); }; MouseLeftButtonUp += (_, _) => { _tire = false; ReleaseMouseCapture(); };
        MouseWheel += (_, ev) => { _l = Math.Clamp(_l * (ev.Delta > 0 ? 1.1 : 1 / 1.1), 160, 1400); Tailler(); ev.Handled = true; }; MouseRightButtonUp += (_, ev) => { var m = new MenuF(); m.Ajouter("Aller à la fenêtre", "fenetre", () => Apps.Activer(_src)); m.Ajouter("Fermer la miniature", "croix", Fermer); m.Ouvrir(PointToScreen(ev.GetPosition(this))); };
        var z = e.Zone; (int w, int ht) = Mesure(); int k = Toutes.Count * 26; _r = new RECT { L = z.R - w - (int)(28 * _s) - k, T = z.T + (int)(70 * _s) + k }; _r.R = _r.L + w; _r.B = _r.T + ht;
        _t.Tick += (_, _) => { if (!IsWindow(_src)) { Fermer(); return; } if (DwmQueryThumbnailSourceSize(_v, out var q) == 0 && q.H > 60 && !IsIconic(_src) && Math.Abs((double)q.W / q.H - _ra) > .02) { _ra = Math.Clamp((double)q.W / q.H, .3, 4); Tailler(); } }; Toutes.Add(this); Show(); Poser(_r); Vignette(); _t.Start();
    }
    (int, int) Mesure() => ((int)((_l + 2 * Bord) * _s), (int)((_l / _ra + Bord + Pied) * _s));
    void Tailler() { var (w, h) = Mesure(); int cx = (_r.L + _r.R) / 2, cy = (_r.T + _r.B) / 2; _r = new RECT { L = cx - w / 2, T = cy - h / 2, R = cx - w / 2 + w, B = cy - h / 2 + h }; Poser(_r); Vignette(); }
    void Vignette() { if (_v == IntPtr.Zero) return; int b = (int)(Bord * _s); var d = new THUMB { Flags = 1 | 4 | 8 | 16, Opacity = 255, Visible = 1, ClientOnly = 0, Dest = new RECT { L = b, T = b, R = b + (int)(_l * _s), B = b + (int)(_l / _ra * _s) } }; DwmUpdateThumbnailProperties(_v, ref d); }
    public void Fermer() { _t.Stop(); if (_v != IntPtr.Zero) DwmUnregisterThumbnail(_v); _v = IntPtr.Zero; Toutes.Remove(this); Close(); }
    public static void De(IntPtr h) { if (Toutes.FirstOrDefault(m => m._src == h) is { } d) { d.Fermer(); return; } _ = new Miniature(h); }
}
