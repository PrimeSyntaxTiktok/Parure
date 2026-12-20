using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Barre.Natif;

namespace Barre;

public class Alarme { public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8]; public int H { get; set; } = 8; public int M { get; set; } public string Nom { get; set; } = ""; public List<int> Jours { get; set; } = []; /* 0 = dimanche ; vide = une seule fois */ public bool Active { get; set; } = true; public DateTime Sonnee { get; set; } }
public class Compte { public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8]; public double Duree { get; set; } public DateTime? Fin { get; set; } public double Reste { get; set; } public bool Sonne { get; set; } [System.Text.Json.Serialization.JsonIgnore] public double Reste0 => Fin is { } f ? Math.Max(0, (f - DateTime.UtcNow).TotalSeconds) : Reste; }
public class Chrono { public DateTime? Depart { get; set; } public double Cumul { get; set; } public List<double> Tours { get; set; } = []; [System.Text.Json.Serialization.JsonIgnore] public double Total => Cumul + (Depart is { } d ? (DateTime.UtcNow - d).TotalSeconds : 0); }
public class EtatHorloge { public List<Alarme> Alarmes { get; set; } = []; public List<Compte> Comptes { get; set; } = []; public Chrono Chrono { get; set; } = new(); }

/// <summary>Alarmes, minuteurs et chronomètre, partagés entre la fenêtre et le service qui sonne.</summary>
static class Horloge
{
    static string F => Dossier.Fichier("horloge.json"); static DateTime _lu; static EtatHorloge _e = new();
    public static EtatHorloge Etat
    {
        get { try { var t = File.GetLastWriteTimeUtc(F); if (t != _lu) { _e = File.Exists(F) ? JsonSerializer.Deserialize<EtatHorloge>(File.ReadAllText(F)) ?? new() : new(); _lu = t; } } catch { } return _e; }
    }
    public static void Changer(Action<EtatHorloge> a)
    {
        using var v = new Mutex(false, @"Local\PrimeSyntax.Barre.Horloge" + (Atelier.Isole ? ".Essai" : "")); bool ok = false; try { ok = v.WaitOne(1500); } catch (AbandonedMutexException) { ok = true; }
        try { _lu = default; var e = Etat; a(e); File.WriteAllText(F + ".tmp", JsonSerializer.Serialize(e)); File.Move(F + ".tmp", F, true); _lu = File.GetLastWriteTimeUtc(F); _e = e; } catch (Exception x) { Dossier.Journal("horloge : " + x.Message); } finally { if (ok) v.ReleaseMutex(); }
    }
    public static string Temps(double s, bool haut = false) { var t = TimeSpan.FromSeconds(haut ? Math.Ceiling(Math.Max(0, s)) : Math.Max(0, s)); return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}"; }
    public static void Lancer(double s) => Changer(e => e.Comptes.Add(new Compte { Duree = s, Reste = s, Fin = DateTime.UtcNow.AddSeconds(s) }));
    public static void Basculer(string id) => Changer(e => { if (e.Comptes.FirstOrDefault(c => c.Id == id) is not { } c) return; if (c.Fin != null) { c.Reste = c.Reste0; c.Fin = null; } else { if (c.Reste <= 0) { c.Reste = c.Duree; c.Sonne = false; } c.Fin = DateTime.UtcNow.AddSeconds(c.Reste); } });
    public static void Oter(string id) => Changer(e => e.Comptes.RemoveAll(c => c.Id == id));
    public static DateTime? Prochaine(Alarme a, DateTime de)
    {
        if (!a.Active) return null; for (int i = 0; i < 8; i++) { var t = de.Date.AddDays(i).AddHours(a.H).AddMinutes(a.M); if (t > de && (a.Jours.Count == 0 || a.Jours.Contains((int)t.DayOfWeek))) return t; } return null;
    }
    internal static bool Due(Alarme a, DateTime n) => a.Active && n.Hour == a.H && n.Minute == a.M && (a.Jours.Count == 0 || a.Jours.Contains((int)n.DayOfWeek)) && n - a.Sonnee > TimeSpan.FromMinutes(1.5);

    static DispatcherTimer _t;
    public static void Regler(bool v)
    {
        if (v == (_t != null)) return; if (!v) { _t.Stop(); _t = null; Sonnerie.ToutFermer(); return; }
        // une alarme ou un minuteur passe pendant que le PC etait eteint ne sonne pas apres coup
        if (Etat.Comptes.Any(c => c.Fin is { } f && DateTime.UtcNow - f > TimeSpan.FromMinutes(5))) Changer(e => e.Comptes.RemoveAll(c => c.Fin is { } f && DateTime.UtcNow - f > TimeSpan.FromMinutes(5)));
        _t = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(500) }; _t.Tick += (_, _) => Seconde(); _t.Start();
    }
    static void Seconde()
    {
        var e = Etat; var n = DateTime.Now;
        foreach (var c in e.Comptes.Where(c => c.Fin is { } f && f <= DateTime.UtcNow && !c.Sonne).ToList()) { Oter(c.Id); Sonnerie.Montrer("Minuteur terminé", Temps(c.Duree), () => Lancer(c.Duree), "Relancer"); }
        foreach (var a in e.Alarmes.Where(a => Due(a, n)).ToList()) { Changer(x => { if (x.Alarmes.FirstOrDefault(y => y.Id == a.Id) is { } y) { y.Sonnee = n; if (y.Jours.Count == 0) y.Active = false; } }); Sonnerie.Montrer(string.IsNullOrWhiteSpace(a.Nom) ? "Alarme" : a.Nom, $"{a.H:00}:{a.M:00}", () => Lancer(300), "Encore 5 min"); }
    }
}

/// <summary>Alarme ou minuteur qui sonne, en haut de l'écran.</summary>
class Sonnerie : Flottant
{
    static readonly List<Sonnerie> _l = []; static MediaPlayer _m; readonly DispatcherTimer _fin = new() { Interval = TimeSpan.FromSeconds(60) };
    public static void ToutFermer() { foreach (var s in _l.ToList()) s.Fermer(); }
    Sonnerie(string titre, string temps, Action autre, string texte) : base(false, 24, .95)
    {
        var i = Theme.Icone("cloche", 24); i.Stroke = Theme.Nuit; i.HorizontalAlignment = HorizontalAlignment.Center; var r = new Border { Width = 50, Height = 50, CornerRadius = new CornerRadius(17), Background = Theme.Accent, Child = i, Margin = new Thickness(0, 0, 16, 0) };
        var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MinWidth = 150, MaxWidth = 300, Margin = new Thickness(0, 0, 22, 0), Children = { Theme.Texte(temps, 24, null, true), Theme.Texte(titre, 14, Theme.Doux) } };
        Touche B(string x, bool fort, Action a) { var tx = Theme.Texte(x, 14.5, fort ? Theme.Nuit : Theme.Encre, fort); tx.Margin = new Thickness(18, 0, 18, 1); var b = new Touche(tx, 13) { Height = 42, Repos = fort ? Theme.Accent : Theme.Plein, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; b.Peindre(); b.Clic += () => { Fermer(); a?.Invoke(); }; return b; }
        V.Contenu.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 16, 18, 16), Children = { r, t, B(texte, false, autre), B("Arrêter", true, null) } }); _fin.Tick += (_, _) => Fermer();
    }
    public static void Montrer(string titre, string temps, Action autre, string texte)
    {
        var s = new Sonnerie(titre, temps, autre, texte); int n = _l.Count; _l.Add(s); s.Placer((w, h, z, e) => ((z.L + z.R - w) / 2, z.T + (int)(64 * e) + n * (h + (int)(10 * e))), 0, -20); s._fin.Start(); if (Fige != null) return;
        if (_m == null) { _m = new MediaPlayer { Volume = .8 }; _m.MediaEnded += (_, _) => { _m.Position = TimeSpan.Zero; _m.Play(); }; _m.Open(new Uri(Apparence.Reveil())); } _m.Play();
    }
    public override void Fermer() { if (Ferme) return; _fin.Stop(); _l.Remove(this); if (_l.Count == 0) { _m?.Close(); _m = null; } base.Fermer(); }
}

/// <summary>La fenêtre : minuteur, alarmes, chronomètre.</summary>
class Reveil : Appli
{
    readonly Grid[] _p = [new(), new(), new()]; readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromMilliseconds(50) }; string _vuA, _vuC; int _tours, _page;
    public Reveil(string page = null) : base("Horloge", 720, 660)
    {
        MinWidth = 520; MinHeight = 520; Tete.Children.Remove(Nom); var o = Onglets(["Minuteur", "Alarmes", "Chronomètre"], Aller); Tete.Children.Add(o); foreach (var p in _p) { p.Visibility = Visibility.Collapsed; Corps.Children.Add(p); } Minuteur(); Alarmes(); Chrono1(); Aller(0);
        _t.Tick += (_, _) => { _tours++; if (_page == 2) Chrono2(); if (_tours % 5 != 0) return; Comptes(); if (_tours % 20 == 0) Liste(); }; _t.Start(); Closed += (_, _) => _t.Stop(); if (page is "1" or "2") { int n = page[0] - '0'; for (int i = 0; i < 3; i++) { var b = (Touche)o.Children[i]; b.Actif = i == n; ((TextBlock)b.Child).Foreground = i == n ? Theme.Encre : Theme.Doux; } Aller(n); }
    }
    void Aller(int n) { _page = n; for (int i = 0; i < 3; i++) _p[i].Visibility = i == n ? Visibility.Visible : Visibility.Collapsed; }
    static Touche Bt(string t, bool fort, Action a, double l = 0) { var x = Theme.Texte(t, 15, fort ? Theme.Nuit : Theme.Encre, fort); x.HorizontalAlignment = HorizontalAlignment.Center; x.Margin = new Thickness(18, 0, 18, 1); var b = new Touche(x, 14) { Height = 46, MinWidth = l, Repos = fort ? Theme.Accent : Theme.Plein, Margin = new Thickness(5) }; b.Peindre(); b.Clic += a; return b; }
    static Touche Ic(string i, Action a, Brush b = null) { var x = Theme.Icone(i, 18); if (b != null) x.Stroke = b; x.HorizontalAlignment = HorizontalAlignment.Center; var t = new Touche(new Grid { Children = { x } }, 12) { Width = 42, Height = 42, VerticalAlignment = VerticalAlignment.Center }; t.Clic += a; return t; }
    /// <summary>Nombre que l'on règle à la molette, aux flèches ou au clavier.</summary>
    class Roue : Grid
    {
        public int V { get => _v; set { _v = (value % _n + _n) % _n; Ecrire(); Change?.Invoke(); } } int _v; readonly int _n; readonly TextBlock _a = Plein.Centre("", 20, Theme.B(70, 255, 255, 255), true), _b = Plein.Centre("", 58, null, true), _c = Plein.Centre("", 20, Theme.B(70, 255, 255, 255), true); public event Action Change; string _tape = ""; DateTime _q;
        public Roue(int n, int v) { _n = n; _v = v; Width = 108; Background = Theme.Rien; Focusable = true; FocusVisualStyle = null; Children.Add(new StackPanel { Children = { _a, _b, _c } }); foreach (var t in new[] { _a, _c }) { t.Height = 34; t.Cursor = Cursors.Hand; } _a.MouseLeftButtonUp += (_, _) => V--; _c.MouseLeftButtonUp += (_, _) => V++; Ecrire(); MouseWheel += (_, e) => { e.Handled = true; V += e.Delta > 0 ? -1 : 1; }; MouseLeftButtonDown += (_, _) => Focus(); GotKeyboardFocus += (_, _) => _b.Foreground = Theme.Accent; LostKeyboardFocus += (_, _) => _b.Foreground = Theme.Encre;
            KeyDown += (_, e) => { if (e.Key == Key.Up) V--; else if (e.Key == Key.Down) V++; else if (e.Key is >= Key.D0 and <= Key.D9 or >= Key.NumPad0 and <= Key.NumPad9) { int k = e.Key >= Key.NumPad0 ? e.Key - Key.NumPad0 : e.Key - Key.D0; var d = DateTime.Now; _tape = d - _q < TimeSpan.FromSeconds(1.2) ? _tape + k : k.ToString(); _q = d; V = Math.Min(_n - 1, int.Parse(_tape[^Math.Min(2, _tape.Length)..])); } else if (e.Key is Key.Left or Key.Right) MoveFocus(new TraversalRequest(e.Key == Key.Left ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next)); else return; e.Handled = true; }; }
        void Ecrire() { string T(int x) => ((x % _n + _n) % _n).ToString("00"); (_a.Text, _b.Text, _c.Text) = (T(_v - 1), T(_v), T(_v + 1)); }
    }
    static StackPanel Roues(params UIElement[] l) { var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; for (int i = 0; i < l.Length; i++) { if (i > 0) p.Children.Add(Theme.Texte(":", 46, Theme.Doux, true)); p.Children.Add(l[i]); } return p; }

    /* minuteur */
    readonly StackPanel _cs = new(); readonly List<(string id, TextBlock t, Border b, Touche p)> _cv = [];
    void Minuteur()
    {
        Roue h = new(100, 0), m = new(60, 5), s = new(60, 0); var ra = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 6) }; foreach (int n in new[] { 1, 3, 5, 10, 15, 30, 60 }) ra.Children.Add(Bt(n == 60 ? "1 h" : $"{n} min", false, () => { Horloge.Lancer(n * 60); Comptes(); }));
        var go = Bt("Démarrer", true, () => { int t = h.V * 3600 + m.V * 60 + s.V; if (t > 0) { Horloge.Lancer(t); Comptes(); } }, 200); go.HorizontalAlignment = HorizontalAlignment.Center; _cs.Margin = new Thickness(0, 14, 0, 0); _p[0].Children.Add(Defilant(new StackPanel { Margin = new Thickness(24, 6, 24, 20), Children = { Roues(h, m, s), ra, go, _cs } })); Comptes();
    }
    void Comptes()
    {
        var l = Horloge.Etat.Comptes; var cle = string.Join(",", l.Select(c => c.Id + (c.Fin != null)));
        if (cle != _vuC)
        {
            _vuC = cle; _cs.Children.Clear(); _cv.Clear(); foreach (var c in l)
            {
                var id = c.Id; var t = Theme.Texte("", 24, null, true); t.Width = 130; var b = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Theme.Accent, HorizontalAlignment = HorizontalAlignment.Left }; var j = Ic(c.Fin != null ? "pause" : "lecture", () => { Horloge.Basculer(id); Comptes(); }, Theme.Accent); var x = Ic("croix", () => { Horloge.Oter(id); Comptes(); }); DockPanel.SetDock(x, Dock.Right); DockPanel.SetDock(j, Dock.Right);
                _cs.Children.Add(new Border { Height = 66, CornerRadius = new CornerRadius(18), Background = Theme.Plein, Margin = new Thickness(0, 5, 0, 5), Padding = new Thickness(20, 0, 12, 0), Child = new DockPanel { Children = { x, j, t, new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0), Children = { new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Theme.Survol }, b } } } } }); _cv.Add((id, t, b, j));
            }
        }
        foreach (var (id, t, b, _) in _cv) if (l.FirstOrDefault(c => c.Id == id) is { } c) { t.Text = Horloge.Temps(c.Reste0, true); b.Width = Math.Max(0, ((Grid)b.Parent).ActualWidth * c.Reste0 / Math.Max(1, c.Duree)); }
    }

    /* alarmes */
    readonly StackPanel _al = new();
    void Alarmes()
    {
        var plus = Bt("Nouvelle alarme", true, () => Modifier(null), 200); plus.HorizontalAlignment = HorizontalAlignment.Center; plus.Margin = new Thickness(0, 12, 0, 0); _p[1].Children.Add(Defilant(new StackPanel { Margin = new Thickness(24, 6, 24, 20), Children = { _al, plus } })); Liste();
    }
    static readonly (int n, string t)[] _jours = [(1, "L"), (2, "M"), (3, "M"), (4, "J"), (5, "V"), (6, "S"), (0, "D")];
    static string Quand(Alarme a) => a.Jours.Count switch { 0 => "Une fois", 7 => "Tous les jours", 5 when !a.Jours.Contains(0) && !a.Jours.Contains(6) => "En semaine", 2 when a.Jours.Contains(0) && a.Jours.Contains(6) => "Le week-end", _ => string.Join(", ", _jours.Where(j => a.Jours.Contains(j.n)).Select(j => new[] { "dim", "lun", "mar", "mer", "jeu", "ven", "sam" }[j.n])) };
    void Liste(bool force = false)
    {
        var l = Horloge.Etat.Alarmes.OrderBy(a => a.H * 60 + a.M).ToList(); var cle = JsonSerializer.Serialize(l); if (cle == _vuA && !force) return; _vuA = cle; _al.Children.Clear();
        foreach (var a in l)
        {
            var id = a.Id; var i = new Inter(a.Active); i.Change += v => Horloge.Changer(e => { if (e.Alarmes.FirstOrDefault(x => x.Id == id) is { } x) { x.Active = v; x.Sonnee = default; } }); DockPanel.SetDock(i, Dock.Right); var h = Theme.Texte($"{a.H:00}:{a.M:00}", 32, a.Active ? Theme.Encre : Theme.Doux, true); h.Width = 126;
            var n = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; if (!string.IsNullOrWhiteSpace(a.Nom)) n.Children.Add(Theme.Texte(a.Nom, 15)); n.Children.Add(Theme.Texte(Quand(a), 13, Theme.Doux)); var t = new Touche(new DockPanel { Margin = new Thickness(20, 0, 20, 0), Children = { i, h, n } }, 18) { Height = 78, Repos = Theme.Plein, Margin = new Thickness(0, 5, 0, 5) }; t.Peindre(); t.Clic += () => Modifier(a); _al.Children.Add(t);
        }
    }
    void Modifier(Alarme a)
    {
        bool neuf = a == null; a ??= new Alarme { H = DateTime.Now.AddHours(1).Hour }; Roue h = new(24, a.H), m = new(60, a.M); var nom = new Champ("Nom", "crayon", 46) { Margin = new Thickness(0, 18, 0, 0) }; nom.Q.Text = a.Nom; var jours = new HashSet<int>(a.Jours); var js = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 22) };
        foreach (var (n, t) in _jours) { var x = Plein.Centre(t, 14.5, null, true); var b = new Touche(x, 20) { Width = 40, Height = 40, Margin = new Thickness(4, 0, 4, 0) }; void P() { b.Repos = jours.Contains(n) ? Theme.Accent : Theme.Plein; x.Foreground = jours.Contains(n) ? Theme.Nuit : Theme.Encre; b.Peindre(); } P(); b.Clic += () => { if (!jours.Remove(n)) jours.Add(n); P(); }; js.Children.Add(b); }
        var voile = new Grid { Background = Theme.B(170, 10, 8, 9) }; void Fin() { Corps.Children.Remove(voile); Liste(true); } var bas = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; if (!neuf) bas.Children.Add(Bt("Supprimer", false, () => { Horloge.Changer(e => e.Alarmes.RemoveAll(x => x.Id == a.Id)); Fin(); })); bas.Children.Add(Bt("Annuler", false, Fin));
        bas.Children.Add(Bt("Enregistrer", true, () => { Horloge.Changer(e => { e.Alarmes.RemoveAll(x => x.Id == a.Id); e.Alarmes.Add(new Alarme { Id = a.Id, H = h.V, M = m.V, Nom = nom.Q.Text.Trim(), Jours = [.. jours.Order()] }); }); Fin(); }));
        voile.Children.Add(new Border { Width = 440, CornerRadius = new CornerRadius(26), Background = Theme.B(255, 34, 30, 30), BorderBrush = Theme.Trait, BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(26, 20, 26, 20), Child = new StackPanel { Children = { Roues(h, m), nom, js, bas } } }); Corps.Children.Add(voile);
    }

    /* chronomètre */
    readonly TextBlock _ch = Plein.Centre("00:00", 84, null, true), _cc = Plein.Centre("", 30, Theme.Accent, true); readonly StackPanel _ct = new() { Width = 340, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0) }; readonly StackPanel _cb = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 20, 0, 0) }; string _vuT;
    void Chrono1() { _p[2].Children.Add(Defilant(new StackPanel { Margin = new Thickness(24, 20, 24, 20), Children = { _ch, _cc, _cb, _ct } })); Chrono2(); }
    void Chrono2()
    {
        var c = Horloge.Etat.Chrono; double t = c.Total; _ch.Text = Horloge.Temps(t); _cc.Text = ((int)(t * 100) % 100).ToString("00"); var cle = $"{c.Depart != null}{t > 0}{c.Tours.Count}"; if (cle == _vuT) return; _vuT = cle; bool m = c.Depart != null; _cb.Children.Clear();
        if (m) _cb.Children.Add(Bt("Tour", false, () => Horloge.Changer(e => e.Chrono.Tours.Insert(0, e.Chrono.Total)), 130)); else if (t > 0) _cb.Children.Add(Bt("Effacer", false, () => Horloge.Changer(e => e.Chrono = new()), 130));
        _cb.Children.Add(Bt(m ? "Pause" : t > 0 ? "Reprendre" : "Démarrer", true, () => Horloge.Changer(e => { var x = e.Chrono; if (x.Depart != null) { x.Cumul = x.Total; x.Depart = null; } else x.Depart = DateTime.UtcNow; }), 150));
        _ct.Children.Clear(); for (int i = 0; i < c.Tours.Count; i++) { double a = c.Tours[i], b = i + 1 < c.Tours.Count ? c.Tours[i + 1] : 0; string T(double x) => Horloge.Temps(x) + "," + ((int)(x * 100) % 100).ToString("00"); var d = Theme.Texte(T(a), 14, Theme.Doux); DockPanel.SetDock(d, Dock.Right); var n = Theme.Texte($"{c.Tours.Count - i}", 14, Theme.Doux); n.Width = 44; _ct.Children.Add(new DockPanel { Height = 38, Children = { d, n, Theme.Texte(T(a - b), 16, null, true) } }); }
    }
}
