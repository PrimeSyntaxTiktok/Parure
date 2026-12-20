using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using static Barre.Natif;

namespace Barre;

/// <summary>Range les fenêtres : glisser contre un bord, palette en haut de l'écran, Windows + flèches.</summary>
static class Ancrage
{
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool Spi(uint a, uint b, IntPtr c, uint f);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    static bool _actif; static IntPtr _hook; static EventProc _p; static readonly DispatcherTimer _t = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(15) };
    static readonly Dictionary<IntPtr, (Rect z, RECT avant)> _rangees = []; static IntPtr _h; static RECT _debut; static Rect? _but; static DateTime _depuis; static Rect? _vu; static Ecran _e; static Apercu0 _ap; static Palette _pal; static bool _bouge;
    public static readonly Rect[][] Modeles = [[new(0, 0, .5, 1), new(.5, 0, .5, 1)], [new(0, 0, 2 / 3.0, 1), new(2 / 3.0, 0, 1 / 3.0, 1)], [new(0, 0, 1 / 3.0, 1), new(1 / 3.0, 0, 1 / 3.0, 1), new(2 / 3.0, 0, 1 / 3.0, 1)], [new(0, 0, .5, 1), new(.5, 0, .5, .5), new(.5, .5, .5, .5)], [new(0, 0, .5, .5), new(.5, 0, .5, .5), new(0, .5, .5, .5), new(.5, .5, .5, .5)], [new(0, 0, .25, 1), new(.25, 0, .5, 1), new(.75, 0, .25, 1)]];

    public static void Regler(bool v)
    {
        if (v == _actif) return; _actif = v; if (!v) { UnhookWinEvent(_hook); Finir(); _rangees.Clear(); Rendre(); return; }
        if (!Atelier.Isole) Spi(0x91, 0, IntPtr.Zero, 0); _t.Tick -= Suivre; _t.Tick += Suivre;
        _p = (k, ev, h, obj, ch, t, tm) => { if (obj != 0) return; if (ev == 0xA) Debut(h); else if (ev == 0xB) Fin(h); }; _hook = SetWinEventHook(0xA, 0xB, IntPtr.Zero, _p, 0, 0, 0);
    }
    /// <summary>Rend le glisser contre les bords à Windows ; sert aussi au gardien.</summary>
    public static void Rendre() { if (!Atelier.Isole && Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "DockMoving", "1") as string != "0") Spi(0x91, 1, IntPtr.Zero, 0); }

    static bool Reglable(IntPtr h) => h != IntPtr.Zero && (GetLong(h, -16).ToInt64() & 0x40000) != 0 && Classe(h) is not ("Progman" or "WorkerW" or "Shell_TrayWnd");
    static RECT Libre(Ecran e) { var i = new MONITORINFO { cb = Marshal.SizeOf<MONITORINFO>() }; return GetMonitorInfo(e.H, ref i) ? i.Travail : e.Zone; }
    static Ecran De(IntPtr h) { var m = MonitorFromWindow(h, 2); var l = Ecran.Tous(); return l.FirstOrDefault(x => x.H == m) ?? l[0]; }
    static Ecran Sous(POINT p) => Ecran.Tous().FirstOrDefault(x => p.X >= x.Zone.L && p.X < x.Zone.R && p.Y >= x.Zone.T && p.Y < x.Zone.B);
    public static RECT Calculer(Ecran e, Rect z)
    {
        var l = Libre(e); if (z.Width >= 1 && z.Height >= 1) return l; double w = l.R - l.L, h = l.B - l.T; int g = (int)Math.Round(8 * e.Echelle), m = g / 2;
        int x1 = l.L + (int)Math.Round(z.X * w), x2 = l.L + (int)Math.Round(z.Right * w), y1 = l.T + (int)Math.Round(z.Y * h), y2 = l.T + (int)Math.Round(z.Bottom * h);
        return new RECT { L = x1 + (z.X < .01 ? g : m), R = x2 - (z.Right > .99 ? g : m), T = y1 + (z.Y < .01 ? g : m), B = y2 - (z.Bottom > .99 ? g : m) };
    }
    static void Mettre(IntPtr h, RECT r)
    {
        if (IsZoomed(h) || IsIconic(h)) ShowWindow(h, 9); GetWindowRect(h, out var w); var c = Contour(h); // l'ombre fait partie de la fenetre
        SetWindowPos(h, IntPtr.Zero, r.L - (c.L - w.L), r.T - (c.T - w.T), r.R - r.L + (c.L - w.L) + (w.R - c.R), r.B - r.T + (c.T - w.T) + (w.B - c.B), 0x4 | 0x10 | 0x4000);
    }
    public static void Ranger(IntPtr h, Ecran e, Rect z)
    {
        if (!_rangees.TryGetValue(h, out var a)) { if (_rangees.Count > 80) foreach (var k in _rangees.Keys.Where(k => !IsWindow(k)).ToList()) _rangees.Remove(k); var avant = _debut; if (_h != h) { if (IsZoomed(h)) ShowWindow(h, 9); GetWindowRect(h, out avant); } a = (z, avant); }
        if (z.Width >= 1 && z.Height >= 1) { _rangees.Remove(h); if (h == _h) { var c = Contour(h); if (Sous(new POINT { X = (c.L + c.R) / 2, Y = (c.T + c.B) / 2 })?.H != e.H) SetWindowPos(h, IntPtr.Zero, e.Zone.L + 60, e.Zone.T + 60, 0, 0, 0x1 | 0x4 | 0x10); } ShowWindow(h, 3); return; }
        _rangees[h] = (z, a.avant); Mettre(h, Calculer(e, z));
    }
    static void Defaire(IntPtr h) { if (!_rangees.Remove(h, out var a)) { ShowWindow(h, 9); return; } SetWindowPos(h, IntPtr.Zero, a.avant.L, a.avant.T, a.avant.R - a.avant.L, a.avant.B - a.avant.T, 0x4 | 0x10 | 0x4000); }
    static bool Encore(IntPtr h, Ecran e, out Rect z) { z = default; if (IsZoomed(h) || !_rangees.TryGetValue(h, out var a)) return false; z = a.z; var r = Calculer(e, z); var c = Contour(h); return Math.Abs(r.L - c.L) < 14 && Math.Abs(r.T - c.T) < 14; }

    public static void Touche(uint k)
    {
        var h = GetForegroundWindow(); if (!Reglable(h)) return; var e = De(h); bool r = Encore(h, e, out var z); if (!r) _rangees.Remove(h); bool haut = r && z.Height < .9 && z.Y < .1, bas = r && z.Height < .9 && z.Y > .1;
        switch (k)
        {
            case 0x25 or 0x27: // moitie, tiers, deux tiers
                bool g = k == 0x25; bool deja = r && (g ? z.X < .01 : z.Right > .99); double w = !deja ? .5 : z.Width is > .45 and < .55 ? 1 / 3.0 : z.Width < .4 ? 2 / 3.0 : .5; Ranger(h, e, new Rect(g ? 0 : 1 - w, r ? z.Y : 0, w, r ? z.Height : 1)); break;
            case 0x26: if (bas) Ranger(h, e, new Rect(z.X, 0, z.Width, 1)); else if (r && !haut) Ranger(h, e, new Rect(z.X, 0, z.Width, .5)); else Ranger(h, e, new Rect(0, 0, 1, 1)); break;
            case 0x28: if (IsZoomed(h)) ShowWindow(h, 9); else if (haut) Ranger(h, e, new Rect(z.X, 0, z.Width, 1)); else if (bas) Defaire(h); else if (r) Ranger(h, e, new Rect(z.X, .5, z.Width, .5)); else ShowWindow(h, 6); break;
        }
    }

    /* a la souris */
    static void Debut(IntPtr h) { if (GetAsyncKeyState(1) >= 0 || !Reglable(h)) return; _h = h; _bouge = false; _but = _vu = null; GetWindowRect(h, out _debut); if (_rangees.TryGetValue(h, out var a) && !Encore(h, De(h), out _)) _rangees.Remove(h); _t.Start(); }
    static Rect? Viser(POINT p, Ecran e)
    {
        var z = e.Zone; int b = (int)(10 * e.Echelle), coin = (z.B - z.T) / 6; bool g = p.X - z.L < b, d = z.R - 1 - p.X < b, h = p.Y - z.T < (int)(4 * e.Echelle), s = z.B - 1 - p.Y < b;
        if (g || d) { double x = g ? 0 : .5; return p.Y - z.T < coin ? new Rect(x, 0, .5, .5) : z.B - p.Y < coin ? new Rect(x, .5, .5, .5) : new Rect(x, 0, .5, 1); }
        return h ? new Rect(0, 0, 1, 1) : null;
    }
    static void Suivre(object o, EventArgs a)
    {
        if (_h == IntPtr.Zero || !IsWindow(_h) || GetAsyncKeyState(1) >= 0) { if (!_bouge || !IsWindow(_h)) Finir(); return; }
        GetWindowRect(_h, out var r); if (!_bouge) { if (r.R - r.L != _debut.R - _debut.L || r.B - r.T != _debut.B - _debut.T) { if (r.L == _debut.L || r.R == _debut.R || r.T == _debut.T || r.B == _debut.B) { Finir(); return; } } if (Math.Abs(r.L - _debut.L) + Math.Abs(r.T - _debut.T) < 12) return; _bouge = true; }
        GetCursorPos(out var p); var e = Sous(p); if (e == null) return; if (_e?.H != e.H) { _pal?.Fermer(); _pal = null; } _e = e;
        int cx = (e.Zone.L + e.Zone.R) / 2, larg = (int)((_pal != null ? 380 : 300) * e.Echelle); bool pal = p.Y - e.Zone.T < (_pal != null ? 170 : 70) * e.Echelle && Math.Abs(p.X - cx) < larg; if (pal && _pal == null) { _pal = new Palette(e); } else if (!pal && _pal != null) { _pal.Fermer(); _pal = null; }
        var v = _pal?.Sur(p) ?? Viser(p, e); if (v != _vu) { _vu = v; _depuis = DateTime.Now; } if (v == _but || (DateTime.Now - _depuis).TotalMilliseconds < 70) return; _but = v;
        if (v == null) _ap?.Cacher(); else (_ap ??= new Apercu0()).Montrer(e, Calculer(e, v.Value)); _pal?.Dessus();
    }
    static async void Fin(IntPtr h)
    {
        if (h != _h) return; _t.Stop(); var but = _but; var e = _e; var m = _bouge; bool av = _rangees.TryGetValue(h, out var a); Finir(false); if (!m) { _h = IntPtr.Zero; return; } await Task.Delay(15); // laisse l'app finir son propre deplacement
        if (but != null && e != null) Ranger(h, e, but.Value);
        else if (av && !IsZoomed(h)) { _rangees.Remove(h); GetCursorPos(out var p); GetWindowRect(h, out var r); int w = a.avant.R - a.avant.L, hh = a.avant.B - a.avant.T; double k = Math.Clamp((p.X - r.L) / (double)Math.Max(1, r.R - r.L), .1, .9); SetWindowPos(h, IntPtr.Zero, p.X - (int)(w * k), r.T, w, hh, 0x4 | 0x10 | 0x4000); }
        _h = IntPtr.Zero;
    }
    static void Finir(bool oublier = true) { _t.Stop(); _ap?.Close(); _ap = null; _pal?.Fermer(); _pal = null; _but = _vu = null; if (oublier) _h = IntPtr.Zero; }
}

class Apercu0 : Couche
{
    readonly System.Windows.Controls.Border _b = new() { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(2), BorderBrush = Theme.Accent, Background = Theme.B(70, Theme.Ton.R, Theme.Ton.G, Theme.Ton.B), Opacity = 0 };
    public Apercu0() : base(false) { Content = _b; SetLong(H, -20, new IntPtr(GetLong(H, -20).ToInt64() | 0x20)); }
    public void Montrer(Ecran e, RECT r) { if (!IsVisible) Show(); Poser(r); _b.BeginAnimation(OpacityProperty, null); _b.Opacity = .3; Theme.Anime(_b, OpacityProperty, 1, 120); }
    public void Cacher() => Theme.Anime(_b, OpacityProperty, 0, 90);
}

/// <summary>Modèles de rangement, en haut de l'écran pendant qu'on déplace une fenêtre.</summary>
class Palette : Flottant
{
    class Vue : FrameworkElement
    {
        public Rect? Sel; public int M = -1; const double W = 96, H = 58, G = 14;
        protected override Size MeasureOverride(Size s) => new(Ancrage.Modeles.Length * (W + G) - G, H);
        public (int, Rect)? Sur(Point p) { for (int i = 0; i < Ancrage.Modeles.Length; i++) foreach (var z in Ancrage.Modeles[i]) if (new Rect(i * (W + G) + z.X * W, z.Y * H, z.Width * W, z.Height * H).Contains(p)) return (i, z); return null; }
        protected override void OnRender(DrawingContext dc) { for (int i = 0; i < Ancrage.Modeles.Length; i++) foreach (var z in Ancrage.Modeles[i]) dc.DrawRoundedRectangle(i == M && Sel == z ? Theme.Accent : Theme.Survol, null, new Rect(i * (W + G) + z.X * W + 2, z.Y * H + 2, z.Width * W - 4, z.Height * H - 4), 6, 6); }
    }
    readonly Vue _v = new() { Margin = new Thickness(16) };
    public Palette(Ecran e) : base(false, 20, .94) { E = e; V.Contenu.Children.Add(_v); SetLong(H, -20, new IntPtr(GetLong(H, -20).ToInt64() | 0x20)); Placer((w, h, z, s) => ((z.L + z.R - w) / 2, z.T + (int)(16 * s)), 0, -14); }
    public Rect? Sur(POINT p) { double s = E.Echelle; var r = _v.Sur(new Point((p.X - Zone.L) / s - 17, (p.Y - Zone.T) / s - 17)); if (r?.Item1 != _v.M || r?.Item2 != _v.Sel) { _v.M = r?.Item1 ?? -1; _v.Sel = r?.Item2; _v.InvalidateVisual(); } return r?.Item2; }
    public void Dessus() => SetWindowPos(H, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
}
