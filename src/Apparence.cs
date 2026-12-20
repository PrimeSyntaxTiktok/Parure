using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static Barre.Natif;

namespace Barre;

/// <summary>Pointeurs, icônes, sons, fonds et couleurs, dessinés ici dans la couleur choisie.</summary>
static partial class Apparence
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfoW(uint a, uint b, string c, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, string l, uint f, uint ms, out IntPtr r);
    [DllImport("shell32.dll")] static extern void SHChangeNotify(int e, uint f, IntPtr a, IntPtr b);
    [DllImport("user32.dll")] static extern bool SetSysColors(int n, int[] i, int[] c);
    static string Ou(string d, string n) { var p = Path.Combine(Atelier.Maison, d); Directory.CreateDirectory(p); return Path.Combine(p, n); }
    static Color A => Theme.Ton;
    static Color Mele(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    // Windows garde en memoire un fichier deja charge : chaque couleur a ses propres fichiers
    public static bool FondANous() { if (Atelier.Isole) return true; try { var d = (IFond)new FondCom(); return Moniteurs(d).Any(m => d.GetWallpaper(m, out var i) == 0 && i != null && Path.GetFileName(i).StartsWith("bureau-") && i.Contains(@"\Programs\", StringComparison.OrdinalIgnoreCase)); } catch { return false; } }
    static string Marque0 => $"{A.R:x2}{A.G:x2}{A.B:x2}";

    public static async Task Poser(string id)
    {
        switch (id)
        {
            case "couleurs": Couleurs(); break;
            case "pointeurs": Pointeurs(); break;
            case "icones": Icones(); break;
            case "sons": Sons(); break;
            case "fond": FondEcran(); break;
            case "vivant": { var c = Config.Charger(); if (c.Vivant == Papiers.Fixe) { c.Vivant = "vagues"; c.Enregistrer(); } break; } // installer le fond animé, c'est vouloir le voir
            case "verrou": await Verrou(); break;
            default: Poser2(id); break;
        }
    }
    public static async Task Rendre(string id)
    {
        switch (id)
        {
            case "couleurs": Sauve.Rendre(id); if (!Atelier.Isole) { SystemesOrigine(); Diffuser(); } break;
            case "pointeurs": Sauve.Rendre(id); if (!Atelier.Isole) SystemParametersInfoW(0x57, 0, null, 0); break;
            case "icones": Sauve.Rendre(id); if (!Atelier.Isole) SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); break;
            case "sons": Sauve.Rendre(id); break;
            case "fond": FondOrigine(); break;
            case "verrou": await VerrouOrigine(); break;
            default: Rendre2(id); break;
        }
    }
    /// <summary>Redessine tout ce qui est installé après un changement de couleur.</summary>
    public static async Task Refaire() { foreach (var id in new[] { "couleurs", "pointeurs", "icones", "fond", "verrou", "terminal" }) if (Atelier.Est(id)) try { await Poser(id); } catch (Exception e) { Dossier.Journal($"couleur {id} : {e.Message}"); } }

    /* images */
    [ThreadStatic] static int _px;
    static BitmapSource Rendu(int px, double unite, Action<DrawingContext> f)
    {
        _px = px;         var v = new DrawingVisual(); using (var dc = v.RenderOpen()) { dc.PushTransform(new ScaleTransform(px / unite, px / unite)); f(dc); dc.Pop(); }
        var b = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); b.Render(v); return b;
    }
    static byte[] Png(BitmapSource b) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using var m = new MemoryStream(); e.Save(m); return m.ToArray(); }
    static byte[] Dib(BitmapSource s)
    {
        var b = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); int n = b.PixelWidth, pas = n * 4; var px = new byte[pas * n]; b.CopyPixels(px, pas, 0);
        using var m = new MemoryStream(); using var w = new BinaryWriter(m); w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32); w.Write(0); w.Write(0); w.Write(0L); w.Write(0L);
        for (int y = n - 1; y >= 0; y--) w.Write(px, y * pas, pas); w.Write(new byte[(n + 31) / 32 * 4 * n]); return m.ToArray();
    }
    /// <summary>Fichier .ico ou .cur à plusieurs tailles ; x,y = point actif du pointeur, en 32es.</summary>
    static byte[] Ico(int[] tailles, double unite, Action<DrawingContext> f, double x = -1, double y = -1)
    {
        var l = tailles.Select(t => (t, d: Rendu(t, unite, f))).Select(i => (i.t, d: i.t >= 256 ? Png(i.d) : Dib(i.d))).ToList(); using var m = new MemoryStream(); using var w = new BinaryWriter(m); bool cur = x >= 0;
        w.Write((short)0); w.Write((short)(cur ? 2 : 1)); w.Write((short)l.Count); int pos = 6 + 16 * l.Count;
        foreach (var (t, d) in l) { w.Write((byte)(t >= 256 ? 0 : t)); w.Write((byte)(t >= 256 ? 0 : t)); w.Write((short)0); w.Write((short)(cur ? Math.Round(x * t / 32) : 1)); w.Write((short)(cur ? Math.Round(y * t / 32) : 32)); w.Write(d.Length); w.Write(pos); pos += d.Length; }
        foreach (var (_, d) in l) w.Write(d); return m.ToArray();
    }
    static byte[] Ani(int n, int tics, Func<int, byte[]> image)
    {
        using var m = new MemoryStream(); using var w = new BinaryWriter(m); void T(string s) => w.Write(Encoding.ASCII.GetBytes(s)); var l = Enumerable.Range(0, n).Select(image).ToList(); int fr = 4 + l.Sum(i => 8 + i.Length + (i.Length & 1));
        T("RIFF"); w.Write(4 + 8 + 36 + 8 + fr); T("ACON"); T("anih"); w.Write(36); foreach (var v in new[] { 36, n, n, 0, 0, 0, 0, tics, 1 }) w.Write(v); T("LIST"); w.Write(fr); T("fram");
        foreach (var i in l) { T("icon"); w.Write(i.Length); w.Write(i); if ((i.Length & 1) == 1) w.Write((byte)0); } return m.ToArray();
    }

    /* pointeurs */
    static readonly Geometry Fleche = G("M6,4 L6,25.6 L12.2,20.3 L21.8,19.6 Z"), Main = G("M11.6,5.4 a2.3,2.3 0 0 1 4.6,0 V13.2 l5.8,1.3 a3.1,3.1 0 0 1 2.4,3.4 l-.9,6 a4,4 0 0 1 -4,3.4 h-5 a4,4 0 0 1 -3.3,-1.7 l-4.6,-6.6 a2.1,2.1 0 0 1 3.2,-2.7 l1.8,1.9 Z"),
        Double = G("M16,3.5 L22,10.2 H18.2 V21.8 H22 L16,28.5 L10,21.8 H13.8 V10.2 H10 Z"), Haut = G("M16,4 L23.5,12 H18.6 V27 H13.4 V12 H8.5 Z"), Crayon = G("M6,26 L7.6,20 L20.8,6.8 A3,3 0 0 1 25.2,11.2 L12,24.4 Z"),
        Quatre = Gele(Geometry.Combine(Double, Tourne(Double, 90), GeometryCombineMode.Union, null));
    static Geometry G(string d) { var g = Geometry.Parse(d); g.Freeze(); return g; }
    static Geometry Gele(Geometry g) { g.Freeze(); return g; }
    static Geometry Tourne(Geometry g, double a) { var c = g.Clone(); c.Transform = new RotateTransform(a, 16, 16); return Gele(c.GetFlattenedPathGeometry(.02, ToleranceType.Absolute)); }
    static Brush Degrade(Color c) => new LinearGradientBrush(Mele(c, Colors.White, .28), Mele(c, Colors.Black, .10), 65);
    static Pen Trait(Brush b, double e) => new(b, e) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
    static readonly Brush Ombre = Theme.B(70, 0, 0, 0);
    static void Plein(DrawingContext dc, Geometry g, Color? c = null)
    {
        dc.PushTransform(new TranslateTransform(.5, .9)); dc.DrawGeometry(Ombre, Trait(Ombre, 4), g); dc.Pop();
        dc.DrawGeometry(null, Trait(Brushes.White, 3.6), g); dc.DrawGeometry(Degrade(c ?? A), Trait(Degrade(c ?? A), .8), g);
    }
    static void Fil(DrawingContext dc, string d, double e = 1.7) { var g = G(d); dc.DrawGeometry(null, Trait(Theme.B(150, 0, 0, 0), e + 3.6), g); dc.DrawGeometry(null, Trait(Brushes.White, e + 2), g); dc.DrawGeometry(null, Trait(new SolidColorBrush(Mele(A, Colors.Black, .05)), e), g); }
    static void Badge(DrawingContext dc, Action a) { dc.DrawEllipse(Theme.B(255, 0x1E, 0x1A, 0x1A), new Pen(Brushes.White, 1.3), new Point(24, 24), 6, 6); a(); }
    static void Roue(DrawingContext dc, double x, double y, double r, double e, double tour, bool fond)
    {
        if (fond) { dc.DrawEllipse(null, new Pen(Theme.B(120, 0, 0, 0), e + 3), new Point(x, y), r, r); dc.DrawEllipse(null, new Pen(Theme.B(255, 255, 255, 255), e + 1.2), new Point(x, y), r, r); }
        Point P(double a) => new(x + r * Math.Cos(a), y + r * Math.Sin(a)); double d = tour * 2 * Math.PI, l = 1.9; var f = new PathFigure(P(d), [new ArcSegment(P(d + l), new Size(r, r), 0, false, SweepDirection.Clockwise, true)], false); dc.DrawGeometry(null, Trait(new SolidColorBrush(A), e), new PathGeometry([f]));
    }
    /// <summary>Dessin d'un pointeur dans un carré de 32.</summary>
    public static void Pointeur(DrawingContext dc, string n, double tour = 0)
    {
        switch (n)
        {
            case "Hand": Plein(dc, Main); break;
            case "SizeNS": Plein(dc, Double); break;
            case "SizeWE": Plein(dc, Tourne(Double, 90)); break;
            case "SizeNWSE": Plein(dc, Tourne(Double, -45)); break;
            case "SizeNESW": Plein(dc, Tourne(Double, 45)); break;
            case "SizeAll": Plein(dc, Quatre); break;
            case "UpArrow": Plein(dc, Haut); break;
            case "NWPen": Plein(dc, Crayon); break;
            case "IBeam": Fil(dc, "M16,6 V26 M12.5,5 C14.5,5 16,5.4 16,7 C16,5.4 17.5,5 19.5,5 M12.5,27 C14.5,27 16,26.6 16,25 C16,26.6 17.5,27 19.5,27", 1.5); break;
            case "Crosshair": Fil(dc, "M16,4 V12 M16,20 V28 M4,16 H12 M20,16 H28 M16,16 V16.01", 1.6); break;
            case "No": var r = Color.FromRgb(0xFF, 0x4A, 0x5E); dc.DrawEllipse(null, new Pen(Theme.B(90, 0, 0, 0), 7), new Point(16, 16.6), 9.5, 9.5); dc.DrawEllipse(null, new Pen(Brushes.White, 6), new Point(16, 16), 9.5, 9.5); dc.DrawLine(new Pen(Brushes.White, 6), new Point(9.3, 9.3), new Point(22.7, 22.7)); dc.DrawEllipse(null, new Pen(new SolidColorBrush(r), 3), new Point(16, 16), 9.5, 9.5); dc.DrawLine(new Pen(new SolidColorBrush(r), 3), new Point(9.3, 9.3), new Point(22.7, 22.7)); break;
            case "Wait": Roue(dc, 16, 16, 9.5, 3.4, tour, true); break;
            case "AppStarting": Plein(dc, Fleche); Roue(dc, 24, 24, 4.6, 2.2, tour, true); break;
            case "Help": Plein(dc, Fleche); Badge(dc, () => dc.DrawGeometry(null, Trait(Brushes.White, 1.4), G("M22.2,22.6 A1.9,1.9 0 1 1 24,24.4 V25 M24,26.9 V26.95"))); break;
            case "Pin": Plein(dc, Fleche); Badge(dc, () => dc.DrawGeometry(null, Trait(Brushes.White, 1.3), G("M24,27 C21.5,24.5 21.5,21 24,21 C26.5,21 26.5,24.5 24,27 Z"))); break;
            case "Person": Plein(dc, Fleche); Badge(dc, () => { dc.DrawEllipse(Brushes.White, null, new Point(24, 22.4), 1.5, 1.5); dc.DrawGeometry(null, Trait(Brushes.White, 1.4), G("M21.6,27 A2.5,2.5 0 0 1 26.4,27")); }); break;
            default: Plein(dc, Fleche); break;
        }
    }
    static readonly int[] TaillesCur = [32, 48, 64, 96];
    static void Pointeurs()
    {
        const string c = @"Control Panel\Cursors"; var noms = new (string n, double x, double y)[] { ("Arrow", 5, 3), ("Help", 5, 3), ("AppStarting", 5, 3), ("Wait", 16, 16), ("Crosshair", 16, 16), ("IBeam", 16, 16), ("NWPen", 5, 27), ("No", 16, 16), ("SizeNS", 16, 16), ("SizeWE", 16, 16), ("SizeNWSE", 16, 16), ("SizeNESW", 16, 16), ("SizeAll", 16, 16), ("UpArrow", 16, 3), ("Hand", 13.9, 2.8), ("Pin", 5, 3), ("Person", 5, 3) };
        foreach (var (n, x, y) in noms)
        {
            bool anime = n is "Wait" or "AppStarting"; var f = Ou("pointeurs", $"{n}-{Marque0}.{(anime ? "ani" : "cur")}");
            File.WriteAllBytes(f, anime ? Ani(24, 2, i => Ico([32, 48, 64], 32, dc => Pointeur(dc, n, i / 24.0), x, y)) : Ico(TaillesCur, 32, dc => Pointeur(dc, n), x, y)); Sauve.Poser("pointeurs", c, n, f, RegistryValueKind.ExpandString);
        }
        Sauve.Poser("pointeurs", c, "", Atelier.Nom); Sauve.Poser("pointeurs", c, "Scheme Source", 1); if (!Atelier.Isole) SystemParametersInfoW(0x57, 0, null, 0);
    }

    /* icones */
    static readonly int[] TaillesIco = [16, 20, 24, 32, 40, 48, 64, 96, 256];
    /// <summary>Icône carrée sombre avec un symbole dans la couleur choisie (carré de 48).</summary>
    public static void Tuile(DrawingContext dc, string trace, bool point = false)
    {
        var r = new Rect(3, 3, 42, 42); dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(0x46, 0x3E, 0x3C), Color.FromRgb(0x1F, 0x1B, 0x1A), 90), new Pen(Theme.B(60, 255, 255, 255), 1), r, 11, 11);
        dc.PushTransform(new MatrixTransform(1.35, 0, 0, 1.35, 10.5, 10.5)); dc.DrawGeometry(null, Trait(Degrade(A), 1.7), Geometry.Parse(Theme.Traces[trace])); dc.Pop(); if (point) dc.DrawEllipse(new SolidColorBrush(A), new Pen(Theme.B(255, 0x2A, 0x25, 0x24), 2), new Point(38, 10.5), 5, 5);
    }
    static void Icones()
    {
        string F(string n, Action<DrawingContext> d) { var f = Ou("icones", $"{n}-{Marque0}.ico"); File.WriteAllBytes(f, Ico(TaillesIco, 48, d)); return f; }
        void P(string cle, string nom, string f) => Sauve.Poser("icones", cle, nom, f);
        string dos = F("dossier", dc => Dessin.Dossier(dc, new Rect(1, 2, 46, 44))), pc = F("pc", dc => Tuile(dc, "bureau")), vide = F("corbeille", dc => Tuile(dc, "poubelle")), plein = F("corbeille-pleine", dc => Tuile(dc, "poubelle", true)), moi = F("perso", dc => Tuile(dc, "maison")), res = F("reseau", dc => Tuile(dc, "wifi")), dsk = F("disque", dc => Tuile(dc, "disque"));
        foreach (var c in new[] { "Directory", "Folder" }) P($@"Software\Classes\{c}\DefaultIcon", "", dos);
        const string e = @"Software\Microsoft\Windows\CurrentVersion\Explorer\"; foreach (var n in new[] { "3", "4" }) P(e + "Shell Icons", n, dos);
        P(e + @"CLSID\{20D04FE0-3AEA-1069-A2D8-08002B30309D}\DefaultIcon", "", pc); P(e + @"CLSID\{59031A47-3F72-44A7-89C5-5595FE6B30EE}\DefaultIcon", "", moi); P(e + @"CLSID\{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}\DefaultIcon", "", res);
        var k = e + @"CLSID\{645FF040-5081-101B-9F08-00AA002F954E}\DefaultIcon"; P(k, "Empty", vide); P(k, "Full", plein); P(k, "", CorbeillePleine() ? plein : vide);
        foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed)) P($@"Software\Classes\Applications\Explorer.exe\Drives\{d.Name[0]}\DefaultIcon", "", dsk);
        if (!Atelier.Isole) SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
    }
    [StructLayout(LayoutKind.Sequential)] struct RBI { public int cb; public long taille, n; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBinW(string r, ref RBI i);
    static bool CorbeillePleine() { var i = new RBI { cb = Marshal.SizeOf<RBI>() }; return SHQueryRecycleBinW(null, ref i) == 0 && i.n > 0; }

    /* sons */
    static byte[] Wav(params (double f, double t, double d, double v)[] notes)
    {
        const int S = 44100; int n = (int)((notes.Max(x => x.t + x.d) + .25) * S); var g = new double[n]; var dr = new double[n];
        foreach (var (f, t, d, v) in notes)
            for (int i = 0, o = (int)(t * S); i < d * S && o + i < n; i++)
            {
                double x = (double)i / S, env = Math.Min(1, x / .006) * Math.Exp(-x * 5.5 / d) * Math.Min(1, (d - x) / .03), s = Math.Sin(2 * Math.PI * f * x) + .28 * Math.Sin(4 * Math.PI * f * x) * Math.Exp(-x * 9) + .10 * Math.Sin(2 * Math.PI * f * 3.01 * x) * Math.Exp(-x * 16);
                g[o + i] += s * env * v; dr[o + i] += s * env * v;
            }
        foreach (var (b, r) in new[] { (g, 1789), (dr, 2213) }) for (int i = r; i < n; i++) b[i] += b[i - r] * .22; // legere piece autour du son
        using var m = new MemoryStream(); using var w = new BinaryWriter(m); w.Write("RIFF"u8); w.Write(36 + n * 4); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(S); w.Write(S * 4); w.Write((short)4); w.Write((short)16); w.Write("data"u8); w.Write(n * 4);
        for (int i = 0; i < n; i++) { w.Write((short)(Math.Tanh(g[i]) * 26000)); w.Write((short)(Math.Tanh(dr[i]) * 26000)); } return m.ToArray();
    }
    const double C5 = 523.25, D5 = 587.33, E5 = 659.25, G5 = 783.99, A5 = 880, C6 = 1046.5, E6 = 1318.5, G4 = 392, E4 = 329.63, C4 = 261.63;
    static readonly (string f, Func<byte[]> w, string[] ev)[] Banque =
    [
        ("notification", () => Wav((G5, 0, .5, .30), (C6, .11, .7, .30)), ["Notification.Default", "SystemNotification", "Notification.IM", "Notification.Mail", "MailBeep", "MessageNudge"]), ("rappel", () => Wav((E5, 0, .45, .28), (G5, .14, .45, .28), (C6, .28, .8, .28)), ["Notification.Reminder"]),
        ("info", () => Wav((C5, 0, .5, .30), (E5, .07, .6, .24)), [".Default", "SystemAsterisk", "SystemQuestion"]), ("attention", () => Wav((E5, 0, .35, .30), (D5, .13, .6, .30)), ["SystemExclamation", "WindowsUAC", "LowBatteryAlarm"]), ("erreur", () => Wav((E4, 0, .4, .36), (C4, .14, .7, .36)), ["SystemHand", "CriticalBatteryAlarm", "DeviceFail"]),
        ("branche", () => Wav((C5, 0, .35, .28), (G5, .10, .55, .28)), ["DeviceConnect"]), ("debranche", () => Wav((G5, 0, .35, .28), (C5, .10, .55, .28)), ["DeviceDisconnect"]), ("corbeille", () => Wav((A5, 0, .16, .16), (E5, .05, .18, .16), (G4, .10, .4, .20)), [@"Explorer\EmptyRecycleBin"]),
    ];
    /// <summary>Mélodie des alarmes et des minuteurs.</summary>
    public static string Reveil() { var f = Dossier.Fichier("reveil.wav"); if (!File.Exists(f)) File.WriteAllBytes(f, Wav((C5, 0, .5, .30), (E5, .16, .5, .30), (G5, .32, .6, .30), (C6, .48, .9, .32), (G5, .96, .5, .26), (C6, 1.12, 1.1, .32), (E6, 1.28, 1.2, .18), (C5, 2.6, .05, .001))); return f; }
    public static string Ecouter() { var f = Path.Combine(Path.GetTempPath(), "atelier-son.wav"); File.WriteAllBytes(f, Banque[0].w()); return f; }
    static void Sons()
    {
        const string s = @"AppEvents\Schemes"; foreach (var (n, w, ev) in Banque) { var f = Ou("sons", n + ".wav"); File.WriteAllBytes(f, w()); foreach (var e in ev) Sauve.Poser("sons", $@"{s}\Apps\{(e.Contains('\\') ? e : @".Default\" + e)}\.Current", "", f); }
        Sauve.Poser("sons", s, "", Atelier.Nom); Sauve.Poser("sons", s + @"\Names\" + Atelier.Nom, "", Atelier.Nom);
    }

    /* fonds */
    public static BitmapSource Paysage(int W, int H, bool verrou)
    {
        var v = new DrawingVisual(); double k = H / 1080.0;
        using (var dc = v.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(Mele(Color.FromRgb(0x12, 0x10, 0x14), A, .05), Color.FromRgb(0x0A, 0x09, 0x0C), 90), null, new Rect(0, 0, W, H));
            void Halo(double x, double y, double r, Color c, byte a) { var b = new RadialGradientBrush(Color.FromArgb(a, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B)); dc.DrawEllipse(b, null, new Point(x * W, y * H), r * k, r * k); }
            var froid = Mele(A, Color.FromRgb(0x3A, 0x2B, 0x8C), .75); Halo(verrou ? .5 : .80, verrou ? 1.05 : .95, 1150, A, 95); Halo(verrou ? .12 : .30, 1.1, 1000, froid, 120); Halo(.95, .1, 700, froid, 50);
            for (int i = 0; i < 7; i++) // rubans superposes, du fond vers l'avant
            {
                double t = i / 6.0, y = H * (.50 + .075 * i), a = 150 * k * (1 - t * .35), d = verrou ? .5 : .15 + .05 * i; var g = new StreamGeometry();
                using (var c = g.Open()) { c.BeginFigure(new Point(-10, y + a * .6), true, true); c.BezierTo(new Point(W * (.18 + d * .3), y - a * 1.4), new Point(W * (.38 + d * .3), y + a * 1.8), new Point(W * .62, y + a * .25), true, true); c.BezierTo(new Point(W * .76, y - a * .7), new Point(W * .90, y - a * 1.5), new Point(W + 10, y - a * (.4 + t)), true, true); c.LineTo(new Point(W + 10, H + 10), true, false); c.LineTo(new Point(-10, H + 10), true, false); }
                var clair = Mele(Mele(froid, A, t), Colors.Black, .30 + .10 * (1 - t)); var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, .55), GradientStops = { new GradientStop(Color.FromArgb(150, Mele(froid, Colors.Black, .45).R, Mele(froid, Colors.Black, .45).G, Mele(froid, Colors.Black, .45).B), 0), new GradientStop(Color.FromArgb(175, clair.R, clair.G, clair.B), .62), new GradientStop(Color.FromArgb(150, 12, 9, 12), 1) } };
                var bord = new LinearGradientBrush(Color.FromArgb(0, A.R, A.G, A.B), Color.FromArgb((byte)(60 + 70 * t), Mele(A, Colors.White, .25).R, Mele(A, Colors.White, .25).G, Mele(A, Colors.White, .25).B), 0); dc.DrawGeometry(b, new Pen(bord, 1.6 * k), g);
            }
            dc.DrawRectangle(new LinearGradientBrush(Color.FromArgb(0, 6, 5, 7), Color.FromArgb(150, 6, 5, 7), 90), null, new Rect(0, H * .62, W, H * .38));
        }
        var r = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32); r.Render(v); var o = new FormatConvertedBitmap(r, PixelFormats.Bgr32, null, 0); var px = new byte[W * H * 4]; o.CopyPixels(px, W * 4, 0); var al = new Random(7);
        for (int i = 0; i < px.Length; i += 4) { int n = al.Next(-3, 4); for (int c = 0; c < 3; c++) px[i + c] = (byte)Math.Clamp(px[i + c] + n, 0, 255); } // grain leger : pas de bandes dans les degrades
        var f = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgr32, null, px, W * 4); f.Freeze(); return f;
    }
    static string FaireFond(bool verrou)
    {
        var e = Ecran.Tous().OrderByDescending(x => x.Zone.W).First().Zone; var f = Ou("fonds", $"{(verrou ? "verrou" : "bureau")}-{Marque0}.png"); File.WriteAllBytes(f, Png(Paysage(Math.Max(1920, e.W), Math.Max(1080, e.H), verrou))); return f;
    }
    [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")] class FondCom { }
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFond
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string m, [MarshalAs(UnmanagedType.LPWStr)] string f); [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string m, [MarshalAs(UnmanagedType.LPWStr)] out string f);
        [PreserveSig] int GetMonitorDevicePathAt(uint i, [MarshalAs(UnmanagedType.LPWStr)] out string m); [PreserveSig] int GetMonitorDevicePathCount(out uint n); [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string m, out RECT r); void f(); void g(); void SetPosition(int p); void GetPosition(out int p);
    }
    class Fonds { public int Place { get; set; } public Dictionary<string, string> Images { get; set; } = new(); }
    static string SauveFond => Dossier.Fichier("origine-fond.json");
    static List<string> Moniteurs(IFond d) { d.GetMonitorDevicePathCount(out var n); var l = new List<string>(); for (uint i = 0; i < n; i++) if (d.GetMonitorDevicePathAt(i, out var m) == 0 && !string.IsNullOrEmpty(m)) l.Add(m); return l; }
    static void FondEcran()
    {
        var dir = Path.GetDirectoryName(Ou("fonds", "x")); var c = Config.Charger(); var poser = new List<(string m, string f)>();
        foreach (var (m, r) in Fond.Moniteurs()) { var v = Papiers.Pour(m, c); poser.Add((m, Papiers.Fichier(dir, Math.Max(1280, r.W), Math.Max(720, r.H), v[0] == 'a' ? null : v[2..]))); } // sous un fond anime : le fond fixe commun
        if (Atelier.Isole) return; var d = (IFond)new FondCom(); var l = Moniteurs(d);
        if (!File.Exists(SauveFond)) { var o = new Fonds(); d.GetPosition(out var p); o.Place = p; foreach (var m in l) if (d.GetWallpaper(m, out var i) == 0) o.Images[m] = i; File.WriteAllText(SauveFond, JsonSerializer.Serialize(o)); }
        d.SetPosition(4); foreach (var (m, f) in poser) if (l.Contains(m)) d.SetWallpaper(m, f); foreach (var v in Directory.GetFiles(dir, "bureau-*.png")) if (!poser.Any(p => p.f == v)) try { File.Delete(v); } catch { }
    }
    static void FondOrigine()
    {
        if (Atelier.Isole || !File.Exists(SauveFond)) return; var o = JsonSerializer.Deserialize<Fonds>(File.ReadAllText(SauveFond)); var d = (IFond)new FondCom(); var l = Moniteurs(d);
        try { d.SetPosition(o.Place); } catch { } foreach (var (m, i) in o.Images) if (l.Contains(m) && File.Exists(i)) d.SetWallpaper(m, i); File.Delete(SauveFond);
    }
    const string CleVerrou = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    static string ImageVerrou => Dossier.Fichier("origine-verrou.img");
    static async Task Verrou()
    {
        var f = FaireFond(true); if (Atelier.Isole) return;
        if (!File.Exists(ImageVerrou)) { try { using var s = Windows.System.UserProfile.LockScreen.GetImageStream().AsStreamForRead(); using var o = File.Create(ImageVerrou); await s.CopyToAsync(o); } catch (Exception e) { Dossier.Journal("verrouillage d'origine : " + e.Message); } }
        Sauve.Poser("verrou", CleVerrou, "RotatingLockScreenEnabled", 0); Sauve.Poser("verrou", CleVerrou, "RotatingLockScreenOverlayEnabled", 0); Sauve.Poser("verrou", CleVerrou, "SubscribedContent-338387Enabled", 0);
        await Windows.System.UserProfile.LockScreen.SetImageFileAsync(await Windows.Storage.StorageFile.GetFileFromPathAsync(f));
    }
    static async Task VerrouOrigine()
    {
        if (Atelier.Isole) return;
        if (File.Exists(ImageVerrou) && new FileInfo(ImageVerrou).Length > 0)
        {
            var b = new byte[4]; using (var s = File.OpenRead(ImageVerrou)) s.ReadExactly(b); var f = Ou("fonds", "verrou-origine" + (b[0] == 0x89 ? ".png" : b[0] == (byte)'B' ? ".bmp" : ".jpg")); File.Copy(ImageVerrou, f, true);
            await Windows.System.UserProfile.LockScreen.SetImageFileAsync(await Windows.Storage.StorageFile.GetFileFromPathAsync(f)); File.Delete(ImageVerrou);
        }
        Sauve.Rendre("verrou");
    }

    /* couleurs de Windows */
    static int Abgr(Color c, byte a = 255) => a << 24 | c.B << 16 | c.G << 8 | c.R; static int Argb(Color c, byte a) => a << 24 | c.R << 16 | c.G << 8 | c.B;
    static readonly int[] Sys = [13, 26, 29]; // selection, liens, survol des menus
    static void Couleurs()
    {
        const string id = "couleurs", dwm = @"Software\Microsoft\Windows\DWM", th = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", ac = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent", cc = @"Control Panel\Colors";
        Color n1 = Mele(A, Colors.Black, .18), n2 = Mele(A, Colors.Black, .38), n3 = Mele(A, Colors.Black, .58); var pal = new byte[32]; int i = 0;
        foreach (var c in new[] { Mele(A, Colors.White, .62), Mele(A, Colors.White, .42), Mele(A, Colors.White, .22), A, n1, n2, n3, Color.FromRgb(0x88, 0x17, 0x98) }) { pal[i++] = c.R; pal[i++] = c.G; pal[i++] = c.B; pal[i++] = (byte)(i < 29 ? 255 : 0); }
        Sauve.Poser(id, ac, "AccentPalette", pal); Sauve.Poser(id, ac, "AccentColorMenu", Abgr(A)); Sauve.Poser(id, ac, "StartColorMenu", Abgr(n1));
        Sauve.Poser(id, dwm, "AccentColor", Abgr(A)); Sauve.Poser(id, dwm, "ColorizationColor", Argb(A, 0xC4)); Sauve.Poser(id, dwm, "ColorizationAfterglow", Argb(A, 0xC4)); Sauve.Poser(id, dwm, "ColorPrevalence", 0);
        Sauve.Poser(id, th, "AppsUseLightTheme", 0); Sauve.Poser(id, th, "SystemUsesLightTheme", 0); Sauve.Poser(id, th, "ColorPrevalence", 0); Sauve.Poser(id, @"Control Panel\Desktop", "AutoColorization", 0);
        string T(Color c) => $"{c.R} {c.G} {c.B}"; Sauve.Poser(id, cc, "Hilight", T(n1)); Sauve.Poser(id, cc, "HotTrackingColor", T(n1)); Sauve.Poser(id, cc, "MenuHilight", T(n1));
        if (Atelier.Isole) return; SetSysColors(3, Sys, [Abgr(n1, 0), Abgr(n1, 0), Abgr(n1, 0)]); Diffuser();
    }
    static void SystemesOrigine()
    {
        using var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Colors"); int L(string n) { var p = ((k?.GetValue(n) as string) ?? "0 120 215").Split(' ').Select(int.Parse).ToArray(); return p[2] << 16 | p[1] << 8 | p[0]; } SetSysColors(3, Sys, [L("Hilight"), L("HotTrackingColor"), L("MenuHilight")]);
    }
    public static void Diffuser() { foreach (var t in new[] { "ImmersiveColorSet", "WindowsThemeElement" }) SendMessageTimeoutW(new IntPtr(0xFFFF), 0x1A, IntPtr.Zero, t, 2, 400, out _); SendMessageTimeoutW(new IntPtr(0xFFFF), 0x320, Argb(A, 0xC4), null, 2, 400, out _); }
}

/// <summary>Cadre, titre et coins de toutes les fenêtres, réglés de l'extérieur par Windows lui-même (rien n'est chargé dans les apps).</summary>
static class Cadres
{
    static IntPtr _a, _b; static EventProc _p; static IntPtr _avant; static bool _actif;
    public static void Regler(bool v)
    {
        if (v == _actif) { if (v) Toutes(); return; } _actif = v;
        if (v) { _p = (k, ev, h, obj, ch, t, tm) => { if (obj != 0 || ch != 0) return; if (ev == 3) { if (_avant != h) Peindre(_avant, false); Peindre(_avant = h, true); } else Peindre(h, h == GetForegroundWindow()); }; _a = SetWinEventHook(3, 3, IntPtr.Zero, _p, 0, 0, 0); _b = SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, _p, 0, 0, 0); }
        else { UnhookWinEvent(_a); UnhookWinEvent(_b); _a = _b = IntPtr.Zero; }
        Toutes();
    }
    static void Toutes() { var d = GetForegroundWindow(); EnumWindows((h, _) => { if (IsWindowVisible(h)) Peindre(h, h == d); return true; }, IntPtr.Zero); }
    static void Peindre(IntPtr h, bool devant)
    {
        if (h == IntPtr.Zero || !IsWindow(h)) return; long s = GetLong(h, -16).ToInt64(), ex = GetLong(h, -20).ToInt64(); if ((s & 0x40000000) != 0 || (s & 0xC00000) != 0xC00000 || (ex & 0x80) != 0) return; // seulement les vraies fenetres, jamais un jeu plein ecran
        const int rien = unchecked((int)0xFFFFFFFF); var a = Theme.Ton; int bord = !_actif ? rien : devant ? a.B << 16 | a.G << 8 | a.R : 0x00453A38, titre = _actif ? 0x00131316 : rien, texte = _actif ? 0x00F0F3F6 : rien, sombre = 1, coin = _actif ? 2 : 0;
        DwmSetWindowAttribute(h, 34, ref bord, 4); DwmSetWindowAttribute(h, 35, ref titre, 4); DwmSetWindowAttribute(h, 36, ref texte, 4); if (_actif) DwmSetWindowAttribute(h, 20, ref sombre, 4); DwmSetWindowAttribute(h, 33, ref coin, 4);
    }
}
