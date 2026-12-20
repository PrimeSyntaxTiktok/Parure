using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Path = System.IO.Path;

namespace Barre;

/// <summary>Fonds d'écran fixes : thèmes dessinés par Parure et images de l'utilisateur.</summary>
static class Papiers
{
    /// <summary>Suit = le thème prend la couleur choisie dans Parure.</summary>
    public static readonly (string id, string nom, bool suit)[] Themes =
    [
        ("rubans", "Rubans", true), ("soie", "Soie", true), ("relief", "Relief", true), ("ecailles", "Écailles", true),
        ("cretes", "Crêtes", false), ("boreale", "Boréale", false), ("dunes", "Dunes", false), ("foret", "Forêt", false),
        ("horizon", "Horizon", false), ("lune", "Lune", false), ("planete", "Planète", false), ("nebuleuse", "Nébuleuse", false),
        ("neon", "Néon", false), ("ville", "Ville", false), ("facettes", "Facettes", false), ("minuit", "Minuit", false),
    ];
    public const string Fixe = "fixe"; // valeur de Config.Vivant quand rien ne bouge
    public static string Perso => Directory.CreateDirectory(Dossier.Fichier("fonds")).FullName;
    public static List<string> Images() => new DirectoryInfo(Perso).GetFiles().Where(f => Ext.Contains(f.Extension.ToLowerInvariant())).OrderByDescending(f => f.CreationTimeUtc).Select(f => f.Name).ToList();
    public static readonly HashSet<string> Ext = [".jpg", ".jpeg", ".png", ".bmp", ".webp", ".gif", ".tif", ".tiff", ".heic", ".jfif", ".avif"];
    /// <summary>Fond choisi : identifiant d'un thème ou nom d'une image de l'utilisateur.</summary>
    public static string Choisi => Valide(Config.Charger().Papier) ?? "rubans";
    static string Valide(string p) => p != null && (Themes.Any(t => t.id == p) || EstImage(p) && File.Exists(Path.Combine(Perso, p))) ? p : null;
    /// <summary>Choix commun à tous les écrans : "a:" fond animé, "t:" thème, "i:" image.</summary>
    public static string Commun(Config c) { var p = Valide(c.Papier) ?? "rubans"; return Atelier.Est("vivant") && c.Vivant != Fixe ? "a:" + c.Vivant : (EstImage(p) ? "i:" : "t:") + p; }
    /// <summary>Choix d'un écran (clé de Fond.Moniteurs), ou le choix commun.</summary>
    public static string Pour(string ecran, Config c = null) { c ??= Config.Charger(); return ecran != null && c.FondEcrans.TryGetValue(ecran, out var v) && Possible(v, c) ? v : Commun(c); }
    static bool Possible(string v, Config c) => v.Length > 2 && v[1] == ':' && v[0] switch { 'a' => Atelier.Est("vivant") && (v != "a:video" || File.Exists(c.VivantVideo)), 't' or 'i' => Valide(v[2..]) != null, _ => false };
    /// <summary>Pose un choix sur un écran, ou sur tous (ecran = null, les choix propres sont oubliés).</summary>
    public static async Task Choisir(string choix, string ecran)
    {
        var c = Config.Charger(); if (ecran == null) { c.FondEcrans.Clear(); if (choix[0] == 'a') c.Vivant = choix[2..]; else { c.Papier = choix[2..]; c.Vivant = Fixe; } } else c.FondEcrans[ecran] = choix; c.Enregistrer();
        if (Fond.Moniteurs().Any(m => Pour(m.cle, c)[0] != 'a')) { if (Atelier.Est("fond")) await Coquille.Sta(() => { Apparence.Poser("fond").GetAwaiter().GetResult(); return 0; }); else await Atelier.Installer("fond"); }
        Atelier.Prevenir();
    }
    static bool EstImage(string p) => p.Contains('.') && Path.GetFileName(p) == p;

    /// <summary>Garde une copie de l'image, pour que le fond reste même si l'original est déplacé.</summary>
    public static string Ajouter(string f)
    {
        var n = Path.GetFileNameWithoutExtension(f); var x = Path.GetExtension(f).ToLowerInvariant(); bool telle = x is ".jpg" or ".jpeg" or ".png" or ".bmp"; var d = Path.Combine(Perso, n + (telle ? x : ".png"));
        if (File.Exists(d)) { if (telle && new FileInfo(d).Length == new FileInfo(f).Length) return Path.GetFileName(d); d = Coquille.Libre(Perso, n, telle ? x : ".png"); }
        var s = Convertir.Lire(f); if (telle) { File.Copy(f, d); File.SetAttributes(d, FileAttributes.Normal); File.SetCreationTimeUtc(d, DateTime.UtcNow); } else { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(s)); using var o = File.Create(d); e.Save(o); } return Path.GetFileName(d);
    }
    /// <summary>Pose un fond fixe sur tous les écrans ; le fond animé s'arrête.</summary>
    public static Task Mettre(string p) => Choisir((EstImage(p) ? "i:" : "t:") + p, null);
    public static async void Image(string f) { try { await Mettre(await Coquille.Sta(() => Ajouter(f))); } catch (Exception e) { Dossier.Journal("fond d'ecran : " + e.Message); } }

    /// <summary>Fichier à donner à Windows, dessiné à la taille du plus grand écran.</summary>
    public static string Fichier(string dossier, int W, int H, string p = null)
    {
        p = Valide(p) ?? Choisi; if (EstImage(p)) return Path.Combine(Perso, p); var t = Theme.Ton; var suit = Themes.First(x => x.id == p).suit;
        // Windows garde en memoire un fichier deja charge : chaque couleur a le sien
        var f = Path.Combine(dossier, $"bureau-{p}-{W}x{H}{(suit ? $"-{t.R:x2}{t.G:x2}{t.B:x2}" : "")}.png"); if (File.Exists(f)) return f;
        var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(Dessiner(p, W, H))); using (var o = File.Create(f + ".tmp")) e.Save(o); File.Move(f + ".tmp", f, true); return f;
    }
    /// <summary>Petite version du fond actuel, pour les aperçus.</summary>
    public static BitmapSource Apercu(int w, int h) { var p = Choisi; try { return EstImage(p) ? Vue(Path.Combine(Perso, p), w, h) : Dessiner(p, w, h); } catch (Exception e) { Dossier.Journal("apercu du fond : " + e.Message); return Dessiner("rubans", w, h); } }
    /// <summary>Image réduite et recadrée au centre, dans le bon sens.</summary>
    public static BitmapSource Vue(string f, int w, int h)
    {
        var s = Convertir.Lire(f); double k = Math.Max((double)w / s.PixelWidth, (double)h / s.PixelHeight), l = s.PixelWidth * k, m = s.PixelHeight * k; var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.Fant); using (var dc = v.RenderOpen()) dc.DrawImage(s, new Rect((w - l) / 2, (h - m) / 2, l, m)); var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(v); r.Freeze(); return r;
    }

    /* outils de dessin */
    static Color C(uint c) => Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c);
    static Color Al(Color c, double a) => Color.FromArgb((byte)(255 * Math.Clamp(a, 0, 1)), c.R, c.G, c.B);
    static Color M(Color a, Color b, double t) { t = Math.Clamp(t, 0, 1); return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }
    static LinearGradientBrush Bas(params (Color c, double o)[] s) { var g = new GradientStopCollection(); foreach (var (c, o) in s) g.Add(new GradientStop(c, o)); var b = new LinearGradientBrush(g, 90); b.Freeze(); return b; }
    static uint Hache(int x, int y, int g) { uint h = (uint)(x * 374761393 + y * 668265263 + g * 1274126177); h = (h ^ h >> 13) * 1274126177; return h ^ h >> 16; }
    static double Alea(int x, int y, int g) => Hache(x, y, g) / (double)uint.MaxValue;
    static double Bruit(double x, double y, int g) { int i = (int)Math.Floor(x), j = (int)Math.Floor(y); double u = x - i, v = y - j; u = u * u * u * (u * (u * 6 - 15) + 10); v = v * v * v * (v * (v * 6 - 15) + 10); double a = Alea(i, j, g), b = Alea(i + 1, j, g), c = Alea(i, j + 1, g), d = Alea(i + 1, j + 1, g); return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v; }
    static double Fbm(double x, double y, int n, int g) { double s = 0, a = .5, t = 0; for (int i = 0; i < n; i++) { s += a * Bruit(x, y, g + i * 17); t += a; a *= .5; x = x * 2.03 + 5.1; y = y * 2.03 + 1.7; } return s / t; }
    static double Doux(double a, double b, double x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    static Color Rampe(double t, params (double o, Color c)[] s) { if (t <= s[0].o) return s[0].c; for (int i = 1; i < s.Length; i++) if (t <= s[i].o) return M(s[i - 1].c, s[i].c, (t - s[i - 1].o) / (s[i].o - s[i - 1].o)); return s[^1].c; }
    /// <summary>Image calculée point par point ; x en hauteurs d'écran, y de 0 à 1.</summary>
    static BitmapSource Points(int W, int H, Func<double, double, Color> f)
    {
        var px = new byte[W * H * 4]; Parallel.For(0, H, y => { for (int x = 0, o = y * W * 4; x < W; x++, o += 4) { var c = f((x + .5) / H, (y + .5) / H); px[o] = c.B; px[o + 1] = c.G; px[o + 2] = c.R; px[o + 3] = 255; } });
        var b = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgr32, null, px, W * 4); b.Freeze(); return b;
    }
    /// <summary>Forme pleine sous une ligne donnée par hauteur(x).</summary>
    static Geometry Sous(double W, double H, double pas, Func<double, double> y, bool ferme = true) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(-4, y(-4)), ferme, ferme); for (double x = -4 + pas; x < W + 4 + pas; x += pas) c.LineTo(new Point(x, y(x)), true, true); if (ferme) { c.LineTo(new Point(W + 4 + pas, H + 4), false, false); c.LineTo(new Point(-4, H + 4), false, false); } } g.Freeze(); return g; }
    static void Halo(DrawingContext d, double x, double y, double r, Color c, double a) { var b = new RadialGradientBrush(new GradientStopCollection { new(Al(c, a), 0), new(Al(c, a * .38), .45), new(Al(c, 0), 1) }); d.DrawEllipse(b, null, new Point(x, y), r, r); }
    static void Etoiles(DrawingContext d, double W, double H, int n, int g, double bas, double k) { for (int i = 0; i < n * W / H / 1.78; i++) { double x = Alea(i, 1, g) * W, y = Math.Pow(Alea(i, 2, g), 1.15) * H * bas, v = Alea(i, 3, g), r = (.45 + 1.15 * v * v * v) * k, a = (.25 + .75 * v) * (1 - .75 * y / (H * bas)); d.DrawEllipse(new SolidColorBrush(Al(M(C(0xCFDCFF), C(0xFFE9D2), Alea(i, 4, g)), a)), null, new Point(x, y), r, r); if (v > .985) Halo(d, x, y, 9 * k, Colors.White, .28); } }

    /* thèmes */
    public static BitmapSource Dessiner(string id, int W, int H)
    {
        if (id is null or "rubans") return Apparence.Paysage(W, H, false);
        double k = H / 1080.0, l = (double)W / H; var t = Theme.Ton; BitmapSource fond = null;
        switch (id)
        {
            case "soie":
            {
                var nuit = M(C(0x0E0C12), t, .05); var froid = M(t, C(0x2B3A9C), .7); var chaud = M(t, C(0xFF7A59), .35);
                fond = Points(W, H, (x, y) => { double a = Fbm(x * .55 + 3, y * .8, 2, 11), b = Fbm(x * .5 + 1.6 * a + 7, y * .7 + 1.1 * a, 2, 23), u = x * .55 - y * 1.35 + 2.3 * (a - .5) + 1.7 * (b - .5), p = .5 + .5 * Math.Sin(u * 7.2 + 1.1), f = .5 + .5 * Math.Sin(u * 21 + 5 * b), q = .80 * Math.Pow(p, 1.8) + .20 * f * p; var c = M(nuit, M(froid, M(t, chaud, Doux(.45, .8, b)), Doux(.25, .72, x / l * .55 + a * .45)), .07 + .78 * q * (.45 + .55 * Doux(.1, .9, x / l + .2 * (a - .5)))); return M(c, Colors.White, .13 * Math.Pow(p, 18)); }); break;
            }
            case "relief":
            {
                var bas = M(C(0x131015), t, .03); var haut = M(C(0x1D1820), t, .13); double Z(double x, double y) => Fbm(x * 1.05 + 1.4, y * 1.05 + 8, 3, 31) * 38; double e = 1.0 / H;
                fond = Points(W, H, (x, y) => { double z = Z(x, y), gx = Z(x + e, y) - z, gy = Z(x, y + e) - z, g = Math.Sqrt(gx * gx + gy * gy) + 1e-6; int n = (int)Math.Floor(z + .5); double d = Math.Abs(z - n) / g / k; bool fort = n % 5 == 0; double li = 1 - Doux(fort ? .5 : .25, fort ? 1.5 : 1.15, d); double v = Doux(11, 28, z); return M(M(bas, haut, v), t, li * (fort ? .62 : .24) * (.45 + .55 * v)); }); break;
            }
            case "lune":
            {
                double mx = l * .66, my = .40, r = .235; var ciel = C(0x0A0E1C);
                fond = Points(W, H, (x, y) =>
                {
                    double dx = x - mx, dy = y - my, d = Math.Sqrt(dx * dx + dy * dy); var c = M(ciel, C(0x1C2745), Doux(.1, 1.1, y)); c = M(c, C(0x8FA7DA), .34 * Math.Exp(-Math.Max(0, d - r) * 5.5));
                    double nu = Fbm(x * 1.7 + 9, y * 5.2, 5, 61), vo = Doux(.50, .78, nu) * Doux(.95, .35, Math.Abs(y - .55));
                    if (d < r + .002) { double nx = dx / r, ny = dy / r, nz = Math.Sqrt(Math.Max(0, 1 - nx * nx - ny * ny)), m = Fbm(nx * 1.7 + 4, ny * 1.7 + 2, 5, 71), f = Fbm(nx * 8, ny * 8, 3, 77), lum = .55 + .45 * Doux(-.9, .9, -nx * .6 - ny * .35 + nz); var s = M(C(0xF4EFE2), C(0x9DA0AC), Doux(.44, .66, m) * .8 + (f - .5) * .28); s = M(C(0x0E1222), s, lum * (.72 + .28 * nz)); c = M(c, s, Doux(r + .0012, r - .0012, d)); }
                    return M(c, M(C(0x222C4A), C(0x9DB0DA), .42 * Math.Exp(-d * 3)), vo * (d < r ? .55 : .86));
                }); break;
            }
            case "nebuleuse":
                fond = Points(W, H, (x, y) => { double qx = Fbm(x * 1.5, y * 1.5, 4, 41), qy = Fbm(x * 1.5 + 5, y * 1.5 + 1, 4, 43), n = Fbm(x * 1.5 + 2.4 * qx, y * 1.5 + 2.4 * qy, 6, 47), f = Doux(.36, .80, n) * Doux(1.15, .1, Math.Abs(y - .5 - .30 * (x / l - .5)) * 1.9), o = Fbm(x * 3 + 3 * qy, y * 3, 5, 53); var c = M(C(0x07070F), C(0x141634), n); c = M(c, M(C(0x3A2C9E), C(0xC2417F), Doux(.35, .65, qx)), f * .86); c = M(c, C(0xFFB48A), Math.Pow(f, 3) * .95 * Doux(.35, .7, qy)); return M(c, C(0x05050B), Doux(.52, .78, o) * .75); }); break;
            case "boreale":
                fond = Points(W, H, (x, y) =>
                {
                    var c = Rampe(y, (0, C(0x050A18)), (.55, C(0x0B1F33)), (.8, C(0x12404A))); double r = c.R, g = c.G, b = c.B;
                    for (int i = 0; i < 3; i++) { double u = x * (.75 + i * .12) + i * 3.7, o = .60 - i * .12 + .30 * (Fbm(u * .9, i, 3, 81 + i) - .5) + .05 * Math.Sin(u * 3.1), h = o - y, ra = .35 + .65 * Math.Pow(Bruit(x * 26 + 3 * Bruit(x * 5, 0, 9), y * .6, 90 + i), 1.4), v = h < 0 ? Math.Exp(h * 42) : Math.Exp(-h * (4.2 + 2 * i)); v *= ra * (.95 - i * .25) * (.35 + .9 * Bruit(x * 1.1, i * 9, 95)); double m = Math.Clamp(h * 2.6, 0, 1); r += v * (30 + 150 * m); g += v * (225 - 150 * m); b += v * (130 + 70 * m); }
                    return Color.FromRgb((byte)Math.Min(255, r), (byte)Math.Min(255, g), (byte)Math.Min(255, b));
                }); break;
            case "planete":
            {
                double cx = l * .62, cy = 1.62, r = 1.06;
                fond = Points(W, H, (x, y) => { double dx = x - cx, dy = y - cy, d = Math.Sqrt(dx * dx + dy * dy), an = Math.Atan2(dx, -dy), lu = Doux(-.95, .55, an); var c = M(C(0x05060D), C(0x0D1026), Doux(1.2, 0, y) * Fbm(x * 1.5, y * 1.5, 4, 101)); if (d > r) return M(c, M(C(0x3D6BFF), C(0xBFE0FF), Math.Exp(-(d - r) * 60)), lu * (.95 * Math.Exp(-(d - r) * 48) + .30 * Math.Exp(-(d - r) * 8))); double p = (r - d) / r, n = Fbm(x * 2.2 + 1.3 * Fbm(x * 3, y * 6, 3, 107), y * 5, 5, 103); var s = M(C(0x0B1B44), C(0x1F5FA8), n); s = M(s, C(0xE8F1FF), Doux(.52, .78, n) * .7); return M(C(0x04050B), M(s, C(0x8EC4FF), Math.Exp(-p * 26) * .9), lu * (.12 + .88 * Math.Exp(-p * 2.7))); }); break;
            }
            case "horizon":
                fond = Points(W, H, (x, y) =>
                {
                    double h = .62, sx = l * .5, sy = .565, r = .085; if (y < h) { var c = Rampe(y / h, (0, C(0x1B1B44)), (.35, C(0x57346F)), (.65, C(0xB9506F)), (.86, C(0xF08A5D)), (1, C(0xFFC98A))); double dx = x - sx, dy = y - sy, d = Math.Sqrt(dx * dx + dy * dy), n = Fbm(x * 1.3, y * 9, 5, 121); c = M(c, C(0xFFE2B0), .55 * Math.Exp(-d * 3.6)); c = M(c, M(C(0x43305F), C(0xE8788A), y / h), Doux(.52, .74, n) * .62 * Doux(h, .28, y)); return M(c, C(0xFFF3D8), Doux(r + .0012, r - .0012, d)); }
                    else { double p = (y - h) / (1 - h), z = 1 / (p + .035); var c = Rampe(p, (0, C(0xD97D68)), (.16, C(0x8E4A6B)), (.5, C(0x3D2C5C)), (1, C(0x17173A))); double v = Bruit(x * 7 * z * .16 + 40, z * 5.5, 131) * .6 + Bruit(x * 22 * z * .16, z * 13, 133) * .4, la = .055 + p * .30, re = Math.Exp(-Math.Pow((x - sx) / la, 2)); c = M(c, C(0xFFD9A0), re * Doux(.42, .72, v) * (1 - p * .55)); return M(c, C(0xF2A58A), Doux(.60, .86, v) * .22 * (1 - p)); }
                }); break;
            case "minuit":
            {
                var a = C(0x0B0B10); fond = Points(W, H, (x, y) => { double d = Math.Sqrt(Math.Pow((x - l * .5) / l, 2) * 1.1 + Math.Pow(y - 1.05, 2)); return M(a, C(0x2A3350), .85 * Math.Pow(Math.Max(0, 1 - d * 1.05), 2)); }); break;
            }
        }
        var v = new DrawingVisual(); using (var d = v.RenderOpen())
        {
            if (fond != null) d.DrawImage(fond, new Rect(0, 0, W, H)); var plein = new Rect(0, 0, W, H);
            switch (id)
            {
                case "minuit": Etoiles(d, W, H, 70, 5, .9, k * .8); break;
                case "nebuleuse": Etoiles(d, W, H, 620, 7, 2.2, k); break;
                case "lune": Etoiles(d, W, H, 0, 8, 1, k); break;
                case "planete": Etoiles(d, W, H, 420, 9, .62, k); break;
                case "ecailles":
                {
                    d.DrawRectangle(new SolidColorBrush(M(C(0x121016), t, .05)), null, plein); double r = 62 * k; int n = 0;
                    for (double y = -r; y < H + r * 2; y += r * .5, n++) for (double x = n % 2 * r - r; x < W + r * 2; x += r * 2)
                        {
                            double f = Math.Pow(Math.Clamp(Fbm(x / H * 1.2, y / H * 1.2, 3, 141) * 1.5 - .28, 0, 1), 1.5); var c = M(M(C(0x17141B), t, .05), t, f * .75); var p = new Point(x, y + r); d.DrawEllipse(new SolidColorBrush(c), new Pen(new SolidColorBrush(M(c, C(0x0B090D), .75)), 2.2 * k), p, r, r);
                            for (int i = 1; i < 4; i++) d.DrawEllipse(null, new Pen(new SolidColorBrush(Al(M(t, Colors.White, .25), .05 + .22 * f)), 1.5 * k), p, r * (1 - i * .23), r * (1 - i * .23));
                        } break;
                }
                case "cretes":
                {
                    d.DrawRectangle(Bas((C(0x1D2B4D), 0), (C(0x56618F), .24), (C(0xD08F94), .42), (C(0xF8CDA8), .56)), null, plein); Halo(d, W * .70, H * .33, H * .50, C(0xFFE3C2), .6); d.DrawEllipse(new SolidColorBrush(Al(C(0xFFF6E6), .96)), null, new Point(W * .70, H * .33), H * .046, H * .046);
                    for (int i = 0; i < 7; i++) { double q = i / 6.0, y0 = H * (.55 + .078 * i), a = H * (.20 + .04 * q); int g = 150 + i * 3; double Y(double x) { double u = x / H * (1.5 + q * .9) + i * 7.3; return y0 - a * (Math.Pow(Fbm(u, i, 2, g), 1.3) * 1.5 - .42) - a * .22 * (1 - Math.Abs(2 * Bruit(u * 4.2, 1, g) - 1)) - a * .07 * Fbm(u * 18, 2, 3, g); } var c = M(C(0xBE8C9B), C(0x10182E), Math.Pow(q, .72)); d.DrawGeometry(Bas((c, 0), (M(c, C(0xE9B7A8), .42 * (1 - q)), .75), (M(c, C(0xE9B7A8), .55 * (1 - q)), 1)), null, Sous(W, H, 2 * k, Y)); } break;
                }
                case "boreale":
                {
                    Etoiles(d, W, H, 330, 12, .72, k * .9); for (int i = 0; i < 2; i++) { int g = 170 + i * 4; double y0 = H * (.80 + i * .10), a = H * (.17 - i * .05); double Y(double x) { double u = x / H * 2.1 + i * 5; return y0 - a * (Fbm(u, 0, 2, g) * 1.7 - .5) - a * .25 * (1 - Math.Abs(2 * Bruit(u * 4, 1, g) - 1)) - a * .07 * Fbm(u * 20, 2, 3, g); } d.DrawGeometry(Bas((i == 0 ? C(0x10303A) : C(0x061219), 0), (i == 0 ? C(0x0B222B) : C(0x03080D), 1)), null, Sous(W, H, 2 * k, Y)); } break;
                }
                case "dunes":
                {
                    d.DrawRectangle(Bas((C(0x2A2246), 0), (C(0x8C4A63), .33), (C(0xF0A070), .62)), null, plein); Halo(d, W * .28, H * .40, H * .55, C(0xFFD7A0), .7); d.DrawEllipse(new SolidColorBrush(Al(C(0xFFF0D0), .95)), null, new Point(W * .28, H * .40), H * .05, H * .05);
                    for (int i = 0; i < 6; i++)
                    {
                        double q = i / 5.0, y0 = H * (.56 + .085 * i), a = H * (.045 + .055 * q); int g = 190 + i * 5; double Y(double x) { double u = x / H * (1.25 - q * .55) + i * 2.9, b = Bruit(u, 0, g); return y0 - a * (2 * (1 - Math.Abs(2 * b - 1)) - 1) - a * .5 * Math.Sin(u * 2.2 + i); }
                        var ha = M(C(0xF2A673), C(0x8A3B3C), q); var so = M(C(0xC06A5C), C(0x2A1530), q); var f = Sous(W, H, 3 * k, Y); d.DrawGeometry(Bas((ha, 0), (M(ha, so, .55), .35), (so, 1)), null, f); // versant a l'ombre
                        d.PushClip(f); d.DrawGeometry(Bas((Al(so, .80), 0), (Al(so, .25), .5), (Al(so, 0), 1)), null, Sous(W, H, 3 * k, x => Y(x) + a * (.10 + 1.5 * Doux(.35, .75, Bruit(x / H * 1.6 + i * 3, 4, g))))); for (int j = 1; j < 9; j++) { int jj = j; d.DrawGeometry(null, new Pen(new SolidColorBrush(Al(M(ha, Colors.White, .3), .05)), 1.3 * k), Sous(W, H, 5 * k, x => Y(x) + jj * jj * 1.7 * k + 10 * k * Math.Sin(x / H * 9 + jj * .7), false)); } d.Pop();
                        d.DrawGeometry(null, new Pen(new SolidColorBrush(Al(C(0xFFE0B8), .55 - .3 * q)), 1.6 * k), Sous(W, H, 3 * k, Y, false));
                    } break;
                }
                case "foret":
                {
                    d.DrawRectangle(Bas((C(0x7FA39A), 0), (C(0xB9CDBF), .36), (C(0x7C9C92), .8)), null, plein); Halo(d, W * .42, H * .26, H * .7, C(0xF6F3DC), .6);
                    for (int i = 0; i < 6; i++)
                    {
                        double q = i / 5.0; int g = 210 + i * 3; var c = M(C(0x8FB0A6), C(0x0B1F1E), Math.Pow(q, .8)); double y0 = H * (.43 + .115 * i), ta = H * (.085 + .20 * q * q + .05 * q); double Y(double x) => y0 + H * .10 * (Fbm(x / H * 1.1 + i * 4, 0, 3, g) - .5); var s = new StreamGeometry { FillRule = FillRule.Nonzero };
                        using (var o = s.Open())
                        {
                            o.BeginFigure(new Point(-9, H + 9), true, true); for (double x = -9; x < W + 12 * k; x += 10 * k) o.LineTo(new Point(x, Y(x)), false, false); o.LineTo(new Point(W + 30, H + 9), false, false); int n = 0;
                            for (double x = -ta * .2; x < W + ta * .2; x += ta * (.10 + .24 * Alea(n, 1, g)), n++)
                            {
                                double h = ta * (.55 + .55 * Alea(n, 2, g)), w = h * (.17 + .05 * Alea(n, 3, g)), b = Y(x) + h * .12, so = b - h; int et = 9; o.BeginFigure(new Point(x, so), true, true); for (int e = 1; e <= et; e++) { double p = e / (double)et, yy = so + h * p * .96, la = w * Math.Pow(p, .85) * (.85 + .3 * Alea(n * 31 + e, 5, g)); o.LineTo(new Point(x + la, yy), false, false); o.LineTo(new Point(x + la * .52, yy - h * .022), false, false); } o.LineTo(new Point(x + w * .1, b + 8 * k), false, false); o.LineTo(new Point(x - w * .1, b + 8 * k), false, false);
                                for (int e = et; e >= 1; e--) { double p = e / (double)et, yy = so + h * p * .96, la = w * Math.Pow(p, .85) * (.85 + .3 * Alea(n * 31 + e, 6, g)); o.LineTo(new Point(x - la * .52, yy - h * .022), false, false); o.LineTo(new Point(x - la, yy), false, false); }
                            }
                        }
                        s.Freeze(); d.DrawGeometry(new SolidColorBrush(c), null, s); if (i < 5) d.DrawRectangle(Bas((Al(C(0xB7CCC0), 0), 0), (Al(M(C(0xB7CCC0), C(0x4E716B), q), .62 - .25 * q), 1)), null, new Rect(0, y0 - H * .02, W, H * .20)); if (i < 5) d.DrawRectangle(new SolidColorBrush(Al(M(C(0xB7CCC0), C(0x4E716B), q), .62 - .25 * q)), null, new Rect(0, y0 + H * .18, W, H));
                    } break;
                }
                case "neon":
                {
                    double h = H * .60; d.DrawRectangle(Bas((C(0x0D0722), 0), (C(0x2A0E4F), .45), (C(0x7A1C74), .74), (C(0xE0407F), .93), (C(0xFF7A8F), 1)), null, new Rect(0, 0, W, h + 1)); Etoiles(d, W, H, 220, 14, .46, k); double r = H * .235, sx = W * .5, sy = h - r * .52; Halo(d, sx, sy, r * 2.5, C(0xFF4F9A), .5);
                    var so = Geometry.Combine(new EllipseGeometry(new Point(sx, sy), r, r), new RectangleGeometry(new Rect(0, 0, W, h)), GeometryCombineMode.Intersect, null, .02, ToleranceType.Absolute); for (int i = 0; i < 6; i++) { double y = sy - r * .10 + i * r * .118; so = Geometry.Combine(so, new RectangleGeometry(new Rect(0, y, W, r * (.018 + .011 * i))), GeometryCombineMode.Exclude, null, .02, ToleranceType.Absolute); }
                    d.DrawGeometry(new LinearGradientBrush(new GradientStopCollection { new(C(0xFFE27A), 0), new(C(0xFF8B5E), .45), new(C(0xFF3D8B), 1) }, new Point(sx, sy - r), new Point(sx, h)) { MappingMode = BrushMappingMode.Absolute }, null, so);
                    for (int i = 0; i < 2; i++) { int g = 230 + i * 7; double a = H * (.16 - .05 * i); double Y(double x) { double e = Math.Abs(x - sx) / W * 2, u = x / H * (3 + i) + i * 9; return h - a * Doux(.22, .75, e) * (.35 + .9 * (1 - Math.Abs(2 * Bruit(u, 0, g) - 1)) + .25 * Bruit(u * 4, 1, g)); } d.DrawGeometry(new SolidColorBrush(i == 0 ? C(0x3A1260) : C(0x1C0A3A)), new Pen(new SolidColorBrush(Al(i == 0 ? C(0xC04BD0) : C(0x53D8FF), i == 0 ? .5 : .75)), 1.6 * k), Sous(W, h / 1 - 4 + 2, H * .028, Y)); }
                    d.DrawRectangle(Bas((C(0x2A0B4A), 0), (C(0x0B0620), 1)), null, new Rect(0, h, W, H - h)); d.PushClip(new RectangleGeometry(new Rect(0, h, W, H - h))); foreach (var (ep, a) in new[] { (7.0, .13), (1.7, .85) }) { var p = new Pen(new LinearGradientBrush(new GradientStopCollection { new(Al(C(0xFF6BD6), a), 0), new(Al(C(0x4FD2FF), a), 1) }, new Point(0, h), new Point(0, H)) { MappingMode = BrushMappingMode.Absolute }, ep * k); for (int i = -44; i <= 44; i++) d.DrawLine(p, new Point(sx + i * 22 * k, h), new Point(sx + i * 235 * k, H + 10)); for (int i = 0; i < 26; i++) { double y = h + (H - h) * Math.Pow(i / 25.0, 2.5); d.DrawLine(p, new Point(0, y), new Point(W, y)); } } d.Pop();
                    d.DrawRectangle(Bas((Al(C(0xFF7BC0), 0), 0), (Al(C(0xFFB0DC), .8), .5), (Al(C(0xFF7BC0), 0), 1)), null, new Rect(0, h - 9 * k, W, 18 * k)); break;
                }
                case "ville":
                {
                    d.DrawRectangle(Bas((C(0x0B1026), 0), (C(0x27315E), .45), (C(0x8A5577), .74), (C(0xE88F72), .90)), null, plein); Etoiles(d, W, H, 190, 16, .5, k); Halo(d, W * .5, H * .92, H * .8, C(0xFFA67A), .35);
                    for (int i = 0; i < 4; i++)
                    {
                        double q = i / 3.0; int g = 250 + i * 9, n = 0; var c = M(C(0x6B4B74), C(0x0B0E1F), Math.Pow(q, .7)); double ba = H * (.64 + .105 * i);
                        for (double x = -60 * k; x < W; n++)
                        {
                            double w = (46 + 74 * Alea(n, 1, g)) * k * (.75 + .5 * q), h = H * (.07 + .25 * Math.Pow(Alea(n, 2, g), 2.1)) * (1.1 - .2 * q) * (.65 + .6 * Bruit(x / H * 1.8, i, g)), y = ba - h; var r = new Rect(x, y, w + 1, H - y + 2); var cc = M(c, Colors.Black, .12 * Alea(n, 3, g)); d.DrawRectangle(Bas((cc, 0), (M(cc, C(0xC77B78), .30 * (1 - q)), 1)), null, r); double al = Alea(n, 4, g);
                            if (al > .80) d.DrawRectangle(new SolidColorBrush(cc), null, new Rect(x + w * .46, y - h * .22, Math.Max(1, 2.4 * k), h * .22)); else if (al > .55) d.DrawRectangle(new SolidColorBrush(cc), null, new Rect(x + w * .22, y - 11 * k, w * .5, 12 * k));
                            double pw = (3.2 + 1.8 * q) * k, ph = (4.6 + 2.6 * q) * k, gx = pw * 2.3, gy = ph * 2.05; int m = 0; for (double yy = y + 10 * k; yy < Math.Min(H, ba + H * .16); yy += gy) for (double xx = x + gx * .7; xx < x + w - gx; xx += gx, m++) { double z = Alea(m, n, g + 1); if (z > .70) d.DrawRectangle(new SolidColorBrush(Al(M(C(0xFFD590), C(0xBFE3FF), z > .965 ? 1 : 0), (.20 + .65 * Alea(m, n, g + 2)) * (.45 + .55 * q))), null, new Rect(xx, yy, pw, ph)); } x += w;
                        }
                        if (i < 3) d.DrawRectangle(Bas((Al(C(0xD98A84), 0), 0), (Al(M(C(0xD98A84), C(0x5A3F6B), q), .42), 1)), null, new Rect(0, ba - H * .12, W, H * .22));
                    } break;
                }
                case "facettes":
                {
                    double p = 118 * k; int nx = (int)(W / p) + 3, ny = (int)(H / p) + 3; Point P(int i, int j) => new((i - 1 + (j % 2 == 0 ? 0 : .5) + .62 * (Alea(i, j, 271) - .5)) * p, (j - 1 + .62 * (Alea(i, j, 273) - .5)) * p);
                    void F(Point a, Point b, Point c, int s) { double x = (a.X + b.X + c.X) / 3 / W, y = (a.Y + b.Y + c.Y) / 3 / H, z = Alea(s, 7, 277); var co = M(Rampe(x * .55 + (1 - y) * .45 + .16 * (Fbm(x * 4, y * 3, 2, 279) - .5), (0, C(0x0D1330)), (.35, C(0x1E3F78)), (.62, C(0x2A8C93)), (.85, C(0x79CFA8)), (1, C(0xE9E7B5))), z > .5 ? Colors.White : Colors.Black, Math.Abs(z - .5) * .26); var g = new StreamGeometry(); using (var o = g.Open()) { o.BeginFigure(a, true, true); o.LineTo(b, true, true); o.LineTo(c, true, true); } var br = new SolidColorBrush(co); d.DrawGeometry(br, new Pen(br, .9) { LineJoin = PenLineJoin.Round }, g); }
                    for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) { Point a = P(i, j), b = P(i + 1, j), c = P(i, j + 1), e = P(i + 1, j + 1); int s = j * 997 + i * 2; if (j % 2 == 0) { F(a, b, c, s); F(b, e, c, s + 1); } else { F(a, e, c, s); F(a, b, e, s + 1); } } break;
                }
            }
        }
        var ren = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32); ren.Render(v); return Grain(ren, W, H);
    }
    /// <summary>Grain léger : pas de bandes dans les dégradés.</summary>
    static BitmapSource Grain(BitmapSource r, int W, int H)
    {
        var o = new FormatConvertedBitmap(r, PixelFormats.Bgr32, null, 0); var px = new byte[W * H * 4]; o.CopyPixels(px, W * 4, 0); var al = new Random(7); for (int i = 0; i < px.Length; i += 4) { int n = al.Next(-2, 3); for (int c = 0; c < 3; c++) px[i + c] = (byte)Math.Clamp(px[i + c] + n, 0, 255); } var f = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgr32, null, px, W * 4); f.Freeze(); return f;
    }
}

/// <summary>Choix du fond d'écran : images, thèmes et fonds animés.</summary>
class VueFonds : Appli
{
    const double L = 232, Ht = 131; readonly StackPanel _p = new() { Margin = new Thickness(24, 0, 12, 22) }; readonly Dictionary<string, Carreau> _c = []; WrapPanel _images, _animes; string _actif, _ecran; (string choix, string ecran)? _veut; bool _pose; StackPanel _ecr; static readonly Dictionary<string, BitmapSource> _vues = [];
    public VueFonds() : base("Fond d'écran", 1048, 800)
    {
        Titrer("Fond d'écran"); MinWidth = 560; MinHeight = 420; Corps.Margin = new Thickness(0); Corps.Children.Add(Defilant(_p)); AllowDrop = true; Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] l) Ajouter(l); };
        _images = Rangee("Mes images"); var th = Rangee("Thèmes"); foreach (var (id, nom, suit) in Papiers.Themes) { var i = id; var c = Poser(th, "t:" + i, nom, () => Mettre("t:" + i)); Peindre(c, i + (suit ? Theme.Ton.ToString() : ""), () => Papiers.Dessiner(i, 464, 262)); }
        if (Atelier.Est("vivant")) { _animes = Rangee("Animés"); Animes(); } Images(); Ecrans(); _actif = Actuel(); Marquer();
    }
    string Actuel() { var c = Config.Charger(); return (Atelier.Est("fond") || Atelier.Est("vivant") && c.Vivant != Papiers.Fixe) && (_ecran != null || c.FondEcrans.Count == 0) ? Papiers.Pour(_ecran, c) : null; }

    /// <summary>Les écrans, à leur place : le fond choisi s'applique à celui qui est sélectionné, ou à tous.</summary>
    void Ecrans()
    {
        var ms = Fond.Moniteurs().OrderBy(m => m.r.L).ThenBy(m => m.r.T).ToList(); if (ms.Count < 2) return; if (_ecr == null) { _ecr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 4, 0, 14) }; _p.Children.Insert(0, _ecr); }
        _ecr.Children.Clear(); int x0 = ms.Min(m => m.r.L), y0 = ms.Min(m => m.r.T), x1 = ms.Max(m => m.r.R), y1 = ms.Max(m => m.r.B); double k = 74.0 / ms.Max(m => m.r.H), g = 8; var cv = new Canvas { Width = (x1 - x0) * k + g * (ms.Count - 1), Height = (y1 - y0) * k + 26 }; var c = Config.Charger();
        string[] noms = ms.Count == 2 ? ["Gauche", "Droite"] : ms.Count == 3 ? ["Gauche", "Milieu", "Droite"] : [.. ms.Select((_, i) => "Écran " + (i + 1))];
        for (int i = 0; i < ms.Count; i++)
        {
            var (cle, r) = ms[i]; double w = r.W * k, h = r.H * k; bool on = _ecran == null || _ecran == cle; var b = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(8), Background = Theme.Plein, ClipToBounds = true, Clip = new RectangleGeometry(new Rect(0, 0, w, h), 8, 8) };
            var t = new Border { CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(2), Padding = new Thickness(2), BorderBrush = on ? Theme.Accent : Theme.Rien, Child = b, Cursor = Cursors.Hand, Background = Theme.Rien };
            Mini(b, Papiers.Pour(cle, c), w, h); var n = Theme.Texte(noms[i], 12.5, on ? Theme.Encre : Theme.Doux); n.Width = w + 8; n.TextAlignment = TextAlignment.Center;
            var p = new StackPanel { Children = { t, n } }; Canvas.SetLeft(p, (r.L - x0) * k + g * i - 4); Canvas.SetTop(p, (r.T - y0) * k); cv.Children.Add(p);
            t.MouseEnter += (_, _) => { if (!on) t.BorderBrush = Theme.Trait; }; t.MouseLeave += (_, _) => { if (!on) t.BorderBrush = Theme.Rien; }; t.MouseLeftButtonUp += (_, _) => Viser(_ecran == cle ? null : cle);
        }
        var tx = Theme.Texte("Tous les écrans", 13.5, _ecran == null ? Theme.Encre : Theme.Doux); tx.Margin = new Thickness(16, 0, 16, 1); var tous = new Touche(tx, 11) { Height = 36, Margin = new Thickness(22, 0, 0, 26), VerticalAlignment = VerticalAlignment.Center, Repos = _ecran == null ? Theme.Survol : Theme.Rien }; tous.Peindre(); tous.Clic += () => Viser(null);
        _ecr.Children.Add(cv); _ecr.Children.Add(tous);
    }
    void Viser(string e) { _ecran = e; _actif = Actuel(); Marquer(); Ecrans(); }
    static async void Mini(Border b, string v, double w, double h)
    {
        if (v[0] == 'a') { var d = new Vivant.Decor(1920, 1080, v[2..], v == "a:video" ? Config.Charger().VivantVideo : null, 7); d.Pause(true); b.Child = new Viewbox { Child = d, Stretch = Stretch.UniformToFill }; return; }
        var cle = "m" + v + (v[0] == 't' && Papiers.Themes.First(x => x.id == v[2..]).suit ? Theme.Ton.ToString() : "");
        if (!_vues.TryGetValue(cle, out var bm)) try { _vues[cle] = bm = await Coquille.Sta(() => v[0] == 't' ? Papiers.Dessiner(v[2..], 320, 180) : Papiers.Vue(Path.Combine(Papiers.Perso, v[2..]), 320, 180)); } catch (Exception e) { Dossier.Journal("fond : " + e.Message); return; }
        b.Background = new ImageBrush(bm) { Stretch = Stretch.UniformToFill };
    }
    WrapPanel Rangee(string titre) { var t = Theme.Texte(titre, 16, null, true); t.Margin = new Thickness(6, _p.Children.Count == 0 ? 4 : 22, 0, 10); var w = new WrapPanel(); _p.Children.Add(t); _p.Children.Add(w); return w; }
    Carreau Poser(WrapPanel w, string cle, string nom, Action a) { var c = new Carreau(nom, L, Ht); c.Clic += a; w.Children.Add(c); if (cle != null) _c[cle] = c; return c; }
    static async void Peindre(Carreau c, string cle, Func<BitmapSource> f) { if (!_vues.TryGetValue(cle, out var b)) try { _vues[cle] = b = await Coquille.Sta(f); } catch (Exception e) { Dossier.Journal("fond : " + e.Message); return; } c.Fond = b; }
    void Marquer() { foreach (var (k, c) in _c) c.Choisi = k == _actif; }

    void Images()
    {
        foreach (var k in _c.Keys.Where(k => k.StartsWith("i:")).ToList()) _c.Remove(k); _images.Children.Clear(); Plus(_images, "Ajouter", () => { var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Filter = "Images|" + string.Join(";", Papiers.Ext.Select(x => "*" + x)) }; if (d.ShowDialog(this) == true) Ajouter(d.FileNames); });
        foreach (var n in Papiers.Images()) { var f = Path.Combine(Papiers.Perso, n); var c = Poser(_images, "i:" + n, Path.GetFileNameWithoutExtension(n), () => Mettre("i:" + n)); Peindre(c, f + new FileInfo(f).Length, () => Papiers.Vue(f, 464, 262)); c.Retirer += () => Oter(n); }
    }
    void Plus(WrapPanel w, string nom, Action a) { var i = Theme.Icone("plus", 26); i.HorizontalAlignment = HorizontalAlignment.Center; i.VerticalAlignment = VerticalAlignment.Center; Poser(w, null, nom, a).Dessus(i); }
    async void Ajouter(string[] l)
    {
        string d = null; foreach (var f in l.Where(f => Papiers.Ext.Contains(Path.GetExtension(f).ToLowerInvariant())).Reverse()) try { d = await Coquille.Sta(() => Papiers.Ajouter(f)); } catch (Exception e) { Dossier.Journal($"image {f} : {e.Message}"); }
        if (d == null) return; Images(); Mettre("i:" + d);
    }
    void Oter(string n) { try { File.Delete(Path.Combine(Papiers.Perso, n)); } catch (Exception e) { Dossier.Journal("image : " + e.Message); return; } Images(); if (_actif == "i:" + n) Mettre("t:rubans"); else Marquer(); }

    void Animes()
    {
        _animes.Children.Clear(); _c.Remove("a:video"); foreach (var (id, nom) in Vivant.Styles) { var i = id; var c = Poser(_animes, "a:" + i, nom, () => Mettre("a:" + i)); var d = new Vivant.Decor(1920, 1080, i, null, 7); d.Pause(true); c.Dessus(new Viewbox { Child = d, Stretch = Stretch.UniformToFill }); c.MouseEnter += (_, _) => d.Pause(false); c.MouseLeave += (_, _) => d.Pause(true); }
        var v = Config.Charger().VivantVideo; if (File.Exists(v)) Peindre(Poser(_animes, "a:video", Path.GetFileNameWithoutExtension(v), () => Mettre("a:video")), v, () => Coquille.Image(v, 512, false));
        Plus(_animes, "Une vidéo", () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Vidéos|*.mp4;*.wmv;*.mov;*.mkv;*.avi;*.m4v;*.webm" }; if (d.ShowDialog(this) != true) return; var c = Config.Charger(); c.VivantVideo = d.FileName; c.Enregistrer(); Animes(); Mettre("a:video"); });
    }
    /// <summary>Le dernier choix gagne quand on clique plus vite que le dessin.</summary>
    async void Mettre(string cle)
    {
        _actif = cle; _veut = (cle, _ecran); Marquer(); if (_pose) return; _pose = true; try { while (_veut is { } v) { _veut = null; await Papiers.Choisir(v.choix, v.ecran); Ecrans(); } } catch (Exception e) { Dossier.Journal("fond d'ecran : " + e); } finally { _pose = false; }
    }

    /// <summary>Un fond à choisir.</summary>
    class Carreau : StackPanel
    {
        readonly Border _b, _t; readonly Grid _g = new(); bool _choisi, _bas; Touche _x; public event Action Clic; Action _retirer;
        public event Action Retirer { add { _retirer += value; if (_x != null) return; var i = Theme.Icone("croix", 12); i.HorizontalAlignment = HorizontalAlignment.Center; _x = new Touche(new Grid { Children = { i } }, 9) { Width = 28, Height = 28, Repos = Theme.B(200, 20, 17, 17), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 8, 8, 0), Visibility = Visibility.Hidden }; _x.Peindre(); _x.Clic += () => _retirer(); _g.Children.Add(_x); MouseEnter += (_, _) => _x.Visibility = Visibility.Visible; MouseLeave += (_, _) => _x.Visibility = Visibility.Hidden; } remove { _retirer -= value; } }
        public Carreau(string nom, double l, double h)
        {
            Width = l + 12; Margin = new Thickness(0, 0, 4, 12); Cursor = Cursors.Hand; Background = Theme.Rien; _b = new Border { CornerRadius = new CornerRadius(13), Background = Theme.Plein, Child = _g, Clip = new RectangleGeometry(new Rect(0, 0, l, h), 13, 13) }; _t = new Border { Width = l + 10, Height = h + 10, CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(2), Padding = new Thickness(3), BorderBrush = Theme.Rien, Child = _b };
            var n = Theme.Texte(nom, 13.5, Theme.Doux); n.HorizontalAlignment = HorizontalAlignment.Center; n.TextTrimming = TextTrimming.CharacterEllipsis; n.Margin = new Thickness(8, 5, 8, 0); Children.Add(_t); Children.Add(n); _n = n;
            MouseEnter += (_, _) => Trait(); MouseLeave += (_, _) => { _bas = false; Trait(); }; MouseLeftButtonDown += (_, _) => _bas = true; MouseLeftButtonUp += (_, _) => { if (_bas) Clic?.Invoke(); _bas = false; };
        }
        readonly TextBlock _n; public BitmapSource Fond { set => _b.Background = new ImageBrush(value) { Stretch = Stretch.UniformToFill }; } public void Dessus(UIElement e) => _g.Children.Insert(0, e);
        public bool Choisi { set { _choisi = value; Trait(); } } void Trait() { _t.BorderBrush = _choisi ? Theme.Accent : IsMouseOver ? Theme.Trait : Theme.Rien; _n.Foreground = _choisi ? Theme.Encre : Theme.Doux; }
    }
}
