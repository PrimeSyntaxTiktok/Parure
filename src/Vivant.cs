using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Barre.Natif;
using Path = System.Windows.Shapes.Path;

namespace Barre;

/// <summary>Fond d'écran animé, posé derrière les icônes du bureau. En pause dès qu'une fenêtre couvre l'écran ou qu'un jeu tourne.</summary>
static class Vivant
{
    public static readonly (string id, string nom)[] Styles = [("vagues", "Vagues"), ("aurore", "Aurore"), ("etoiles", "Étoiles"), ("bulles", "Bulles")];
    static readonly List<Toile> _l = []; static DispatcherTimer _t; static string _cle;
    public static bool Actif => _l.Count > 0;
    /// <summary>Suit le bureau de Parure : sans lui, ses icônes seraient cachées.</summary>
    static IEnumerable<Ecran> Lieux() => Flottant.Fige is { } f ? [f] : Ecran.Tous();
    /// <summary>Écrans qui ont un fond animé, et lequel.</summary>
    static List<(Ecran e, string style)> Animes() { var c = Config.Charger(); var l = new List<(Ecran, string)>(); foreach (var e in Lieux()) { var v = Papiers.Pour(Fond.Cle(e.Zone) ?? (Flottant.Fige != null ? "fige" : null), c); if (v[0] == 'a') l.Add((e, v[2..])); } return l; }
    public static void Regler() { bool v = Plan.Pret && Atelier.Est("vivant") && Animes().Count > 0; if (!v) { if (Actif) Arreter(); return; } if (Actif) { if (Cle() == _cle) return; Arreter(); } Demarrer(); }
    static string Cle() { var c = Config.Charger(); return $"{c.VivantVideo}|{Theme.Ton}|{string.Join(",", Animes().Select(a => a.e.Zone + a.style))}"; }
    static void Demarrer()
    {
        var c = Config.Charger(); _cle = Cle(); foreach (var (e, s) in Animes()) _l.Add(new Toile(e, s, c.VivantVideo)); _t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; _t.Tick += (_, _) => { foreach (var t in _l) t.Pause(Veille.Active || Apps.Couvert(t.E)); }; _t.Start();
    }
    public static void Arreter() { _t?.Stop(); foreach (var t in _l) t.Close(); _l.Clear(); }
    public static void Ranger() { foreach (var t in _l) t.Ranger(); }
    public static bool Mienne(IntPtr h) { foreach (var t in _l) if (t.H == h) return true; return false; }
    /// <summary>Fenêtre juste au-dessus des toiles, ou zéro.</summary>
    public static IntPtr Dessus(IntPtr sauf) { if (_l.Count == 0) return IntPtr.Zero; var h = _l[0].H; IntPtr p; while ((p = Natif.GetWindow(h, 3)) != IntPtr.Zero && Mienne(p)) h = p; return p == sauf ? IntPtr.Zero : p; }
    /// <summary>Vrai si cette fenêtre est déjà à sa place, entre les toiles et les fenêtres des autres apps.</summary>
    public static bool Posee(IntPtr f) { if (_l.Count == 0) return false; var h = _l[0].H; while ((h = Natif.GetWindow(h, 3)) != IntPtr.Zero && Plan.Mienne(h)) if (h == f) return true; return false; }
    /// <summary>Vrai s'il n'y a que des toiles entre celle-ci et le bureau.</summary>
    public static bool AuFond(IntPtr h) { while ((h = Natif.GetWindow(h, 2)) != IntPtr.Zero) if (!Mienne(h)) return !IsWindowVisible(h) || Classe(h) is "Progman" or "WorkerW"; return true; }
    public static void Choisir(string style, string video = null) { var c = Config.Charger(); c.Vivant = style; c.FondEcrans.Clear(); if (video != null) c.VivantVideo = video; c.Enregistrer(); Atelier.Prevenir(); }

    public class Toile : Collee
    {
        readonly Decor _d;
        public Toile(Ecran e, string style, string video) : base(e, false) { Background = Brushes.Black; Content = _d = new Decor(e.Zone.W / e.Echelle, e.Zone.H / e.Echelle, style, video, 7 + e.Zone.L); Show(); Poser(e.Zone); Ranger(); }
        public void Pause(bool v) => _d.Pause(v);
    }
    /// <summary>Dessin animé, posé sur le bureau ou montré en petit dans le choix du fond.</summary>
    public class Decor : Canvas
    {
        readonly List<ClockController> _c = []; MediaElement _v; bool _pause; readonly Random _r; readonly double L, Ht;
        public Decor(double l, double h, string style, string video, int graine)
        {
            _r = new Random(graine); Width = L = l; Height = Ht = h; ClipToBounds = true; IsHitTestVisible = false; var g = this; var t = Theme.Ton; Color M(Color c, double k) => Color.FromRgb((byte)(c.R * k), (byte)(c.G * k), (byte)(c.B * k));
            g.Background = new LinearGradientBrush(new GradientStopCollection { new(Color.FromRgb(15, 12, 14), 0), new(M(t, .16), .62), new(M(t, .30), 1) }, 90);
            if (style == "video" && File.Exists(video)) { _v = new MediaElement { Source = new Uri(video), LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close, IsMuted = true, Volume = 0, Stretch = Stretch.UniformToFill, Width = L, Height = Ht }; _v.MediaEnded += (_, _) => { _v.Position = TimeSpan.Zero; _v.Play(); }; _v.MediaFailed += (_, x) => Dossier.Journal("fond anime : " + x.ErrorException?.Message); g.Children.Add(_v); _v.Play(); }
            else if (style == "aurore") Aurore(g); else if (style == "etoiles") Etoiles(g); else if (style == "bulles") Bulles_(g); else Vagues(g);
        }
        void Boucle(Animatable o, DependencyProperty p, double a, double b, double s, bool retour, double decalage = 0)
        {
            var d = new DoubleAnimation(a, b, TimeSpan.FromSeconds(s)) { RepeatBehavior = RepeatBehavior.Forever, AutoReverse = retour }; if (retour) d.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }; Timeline.SetDesiredFrameRate(d, 30); var k = d.CreateClock(); o.ApplyAnimationClock(p, k); k.Controller.Seek(TimeSpan.FromSeconds(s * decalage), TimeSeekOrigin.BeginTime); _c.Add(k.Controller);
        }
        static Color Clair(Color c, double k) => Color.FromRgb((byte)(c.R + (255 - c.R) * k), (byte)(c.G + (255 - c.G) * k), (byte)(c.B + (255 - c.B) * k));
        void Halo(Canvas g, double x, double y, double r, Color c, byte a) { var e = new Ellipse { Width = 2 * r, Height = 2 * r, Fill = new RadialGradientBrush(new GradientStopCollection { new(Color.FromArgb(a, c.R, c.G, c.B), 0), new(Color.FromArgb((byte)(a / 3), c.R, c.G, c.B), .5), new(Color.FromArgb(0, c.R, c.G, c.B), 1) }) }; Canvas.SetLeft(e, x - r); Canvas.SetTop(e, y - r); g.Children.Add(e); }
        void Vagues(Canvas g)
        {
            var t = Theme.Ton; Halo(g, L * .72, Ht * .34, Ht * .55, t, 70); Halo(g, L * .72, Ht * .34, Ht * .12, Clair(t, .55), 210);
            for (int i = 0; i < 6; i++)
            {
                double pas = L / (1 + i % 3 * .5), y = Ht * (.50 + i * .085), amp = Ht * (.050 - i * .004), ph = i * 1.3; var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(new Point(0, Ht + 10), true, true); for (double x = 0; x <= L + pas + 12; x += 12) c.LineTo(new Point(x, y + amp * Math.Sin(x / pas * 2 * Math.PI + ph) + amp * .42 * Math.Sin(x / pas * 4 * Math.PI + ph * 2)), false, false); c.LineTo(new Point(L + pas + 12, Ht + 10), false, false); } s.Freeze();
                double k = .62 - i * .095; var haut = Color.FromRgb((byte)(t.R * k + 8), (byte)(t.G * k * .78 + 6), (byte)(t.B * k + 14)); var bas = Color.FromRgb((byte)(haut.R * .45), (byte)(haut.G * .42), (byte)(haut.B * .5)); var tr = new TranslateTransform(); var tv = new TranslateTransform(); g.Children.Add(new Path { Data = s, Fill = new LinearGradientBrush(Color.FromArgb(215, haut.R, haut.G, haut.B), Color.FromArgb(245, bas.R, bas.G, bas.B), 90), RenderTransform = new TransformGroup { Children = { tr, tv } } });
                Boucle(tr, TranslateTransform.XProperty, i % 2 == 0 ? 0 : -pas, i % 2 == 0 ? -pas : 0, 70 - i * 7, false, _r.NextDouble()); Boucle(tv, TranslateTransform.YProperty, -Ht * .012, Ht * .012, 7 + i, true, _r.NextDouble());
            }
        }
        void Aurore(Canvas g)
        {
            var t = Theme.Ton; Color[] co = [t, Color.FromRgb((byte)(t.R * .55), (byte)(t.G * .3), (byte)Math.Min(255, t.B * .5 + 120)), Clair(t, .25), Color.FromRgb((byte)(t.R * .6), (byte)(t.G * .3), (byte)Math.Min(255, t.B + 90)), t];
            for (int i = 0; i < 5; i++) { double r = Ht * (.55 + _r.NextDouble() * .3); Halo(g, L * (.12 + i * .19), Ht * (.3 + _r.NextDouble() * .45), r, co[i], 120); var e = (Ellipse)g.Children[^1]; var m = new TranslateTransform(); e.RenderTransform = m; Boucle(m, TranslateTransform.XProperty, -L * .16, L * .16, 19 + i * 5, true, _r.NextDouble()); Boucle(m, TranslateTransform.YProperty, -Ht * .18, Ht * .18, 15 + i * 4, true, _r.NextDouble()); }
        }
        void Etoiles(Canvas g)
        {
            var t = Theme.Ton; Halo(g, L * .5, Ht * 1.12, Ht * .9, t, 95); for (int c = 0; c < 3; c++)
            {
                var d = new GeometryGroup(); for (int i = 0; i < 90 - c * 22; i++) { double x = _r.NextDouble() * L, y = _r.NextDouble() * Ht * .92, r = .6 + c * .55 + _r.NextDouble() * .7; d.Children.Add(new EllipseGeometry(new Point(x, y), r, r)); d.Children.Add(new EllipseGeometry(new Point(x + L, y), r, r)); } d.Freeze();
                var p = new Path { Data = d, Fill = c == 2 ? new SolidColorBrush(Clair(t, .6)) : Brushes.White, Opacity = .35 + c * .22, CacheMode = new BitmapCache() }; var m = new TranslateTransform(); p.RenderTransform = m; g.Children.Add(p); Boucle(m, TranslateTransform.XProperty, 0, -L, 420 - c * 130, false, _r.NextDouble());
            }
            for (int i = 0; i < 2; i++) { var f = new Path { Data = Geometry.Parse("M0,0 L150,-62"), StrokeThickness = 1.8, Stroke = new LinearGradientBrush(Color.FromArgb(230, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 0), StrokeStartLineCap = PenLineCap.Round }; var m = new TranslateTransform(); f.RenderTransform = m; Canvas.SetTop(f, Ht * (.16 + i * .2)); g.Children.Add(f); double s = 13 + i * 8; void Kf(DependencyProperty p, double a, double b) { var k = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(s), RepeatBehavior = RepeatBehavior.Forever, KeyFrames = { new DiscreteDoubleKeyFrame(a, KeyTime.FromPercent(0)), new LinearDoubleKeyFrame(b, KeyTime.FromPercent(.11)) } }; Timeline.SetDesiredFrameRate(k, 40); var h = k.CreateClock(); m.ApplyAnimationClock(p, h); h.Controller.Seek(TimeSpan.FromSeconds(s * (.3 + i * .25)), TimeSeekOrigin.BeginTime); _c.Add(h.Controller); } Kf(TranslateTransform.XProperty, L + 60, -260); Kf(TranslateTransform.YProperty, 0, Ht * .42); }
        }
        void Bulles_(Canvas g)
        {
            var t = Theme.Ton; Halo(g, L * .5, Ht * 1.05, Ht * .8, t, 80); for (int i = 0; i < 26; i++) { double r = 14 + _r.NextDouble() * 74; var c = i % 3 == 0 ? Clair(t, .45) : t; var e = new Ellipse { Width = 2 * r, Height = 2 * r, Fill = new RadialGradientBrush(Color.FromArgb(10, c.R, c.G, c.B), Color.FromArgb(70, c.R, c.G, c.B)), Stroke = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), StrokeThickness = .8, CacheMode = new BitmapCache() }; Canvas.SetLeft(e, _r.NextDouble() * L - r); g.Children.Add(e); var m = new TranslateTransform(); e.RenderTransform = m; Boucle(m, TranslateTransform.YProperty, Ht + 20, -2 * r - 20, 22 + _r.NextDouble() * 34, false, _r.NextDouble()); Boucle(m, TranslateTransform.XProperty, -26, 26, 5 + _r.NextDouble() * 5, true, _r.NextDouble()); }
        }
        public void Pause(bool v) { if (v == _pause) return; _pause = v; foreach (var c in _c) if (v) c.Pause(); else c.Resume(); if (_v != null) { if (v) _v.Pause(); else _v.Play(); } }
    }
}
