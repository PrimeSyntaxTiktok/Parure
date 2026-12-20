using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Barre.Natif;
using Path = System.IO.Path;

namespace Barre;

class Groupe { public string Id { get; set; } public string Nom { get; set; } /* icône dont le dossier occupe la case */ public string Chef { get; set; } public List<string> Cles { get; set; } = []; }

/// <summary>Applis du bureau rangées ensemble, comme sur un téléphone. Rien n'est déplacé sur le disque : Windows garde chaque icône à sa place, seul notre bureau les réunit.</summary>
static class Groupes
{
    public const string Debut = "groupe:"; static List<Groupe> _l;
    static string F => Dossier.Fichier("groupes.json");
    public static List<Groupe> Tous { get { if (_l == null) try { _l = JsonSerializer.Deserialize<List<Groupe>>(File.ReadAllText(F)) ?? []; } catch { _l = []; } return _l; } }
    static void Enregistrer() { Tous.RemoveAll(g => g.Cles.Count < 2); try { File.WriteAllText(F, JsonSerializer.Serialize(Tous, new JsonSerializerOptions { WriteIndented = true })); } catch (Exception e) { Dossier.Journal("groupes : " + e.Message); } }
    public static bool Est(string cle) => cle.StartsWith(Debut);
    public static Groupe De(string cle) => Tous.FirstOrDefault(g => Debut + g.Id == cle);
    public static bool Meme(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    static List<string> Detail(IEnumerable<string> l) => l.SelectMany(c => Est(c) ? De(c)?.Cles ?? [] : [c]).ToList();

    /// <summary>Pose des icônes sur une autre : elles forment un dossier, ou rejoignent celui qui s'y trouve.</summary>
    public static void Reunir(string cible, IEnumerable<string> l)
    {
        var d = Detail(l); var g = De(cible); if (g == null) { g = new Groupe { Id = Guid.NewGuid().ToString("N")[..8], Chef = cible, Cles = [cible] }; foreach (var a in Tous) a.Cles.RemoveAll(c => Meme(c, cible)); }
        foreach (var a in Tous) if (a != g) a.Cles.RemoveAll(c => d.Any(x => Meme(x, c))); foreach (var c in d) if (!g.Cles.Any(x => Meme(x, c))) g.Cles.Add(c);
        g.Nom ??= NomPour(g.Cles); if (!Tous.Contains(g)) Tous.Add(g); Enregistrer(); Plan.Reafficher();
    }
    static string NomPour(List<string> l)
    {
        static bool Jeu(string c) { try { return c.EndsWith(".url", StringComparison.OrdinalIgnoreCase) && File.ReadAllText(c) is var t && (t.Contains("com.epicgames.launcher") || t.Contains("steam://")); } catch { return false; } }
        return l.All(Jeu) ? "Jeux" : "Dossier";
    }
    public static void Nommer(Groupe g, string nom) { nom = nom.Trim(); if (nom.Length == 0 || nom == g.Nom) return; g.Nom = nom; Enregistrer(); Plan.Reafficher(); }
    public static void Separer(string cle) { if (De(cle) is not { } g) return; Tous.Remove(g); Enregistrer(); Plan.Reafficher(); }
    public static void Retirer(Groupe g, string cle) { g.Cles.RemoveAll(c => Meme(c, cle)); Enregistrer(); Plan.Reafficher(); }
    public static void Ranger(Groupe g, string cle, string avant) { if (Meme(cle, avant)) return; int de = g.Cles.FindIndex(c => Meme(c, cle)), a = g.Cles.FindIndex(c => Meme(c, avant)); if (de < 0 || a < 0) return; g.Cles.RemoveAt(de); g.Cles.Insert(a, cle); Enregistrer(); }
    public static void Renomme(string ancien, string neuf) { bool v = false; foreach (var g in Tous) for (int i = 0; i < g.Cles.Count; i++) if (Meme(g.Cles[i], ancien)) { g.Cles[i] = neuf; v = true; if (Meme(g.Chef, ancien)) g.Chef = neuf; } if (v) Enregistrer(); }
    public static void Menu(Point pt, IconePlan i)
    {
        var m = new MenuF(); m.Ajouter("Ouvrir", "dossier", () => GroupeVue.Montrer(i)); m.Ajouter("Renommer", "crayon", () => Renommer(i)); m.Ligne(); m.Ajouter("Séparer les icônes", "grille", () => Separer(i.Cle)); m.Ouvrir(pt);
    }
    public static void Renommer(IconePlan i) { if (De(i.Cle) is { } g) Saisie.Demander("Renommer", g.Nom, new Point(i.X - 20, i.Y + 92), n => { Nommer(g, n); return Task.CompletedTask; }); }
}

/// <summary>Icône seule, sans nom.</summary>
class IconeSeule : FrameworkElement
{
    readonly string _c; readonly Elem _e; public IconeSeule(string c, Elem e, double t) { _c = c; _e = e; Width = Height = t; IsHitTestVisible = false; }
    protected override void OnRender(DrawingContext dc) { if (_e is { Image: null }) Vignettes.Demander(_e, () => Dispatcher.BeginInvoke(InvalidateVisual)); IconePlan.Dessiner(dc, _c, _e, new Rect(0, 0, ActualWidth, ActualHeight)); }
}

/// <summary>Contenu d'un dossier du bureau : un clic lance, on glisse dehors pour sortir une icône.</summary>
class GroupeVue : Flottant
{
    public static GroupeVue Actuelle; public static (Groupe g, string cle)? Prise; // icone en train d'etre glissee hors du dossier
    readonly Groupe _g; readonly string _cle; readonly TextBox _nom; readonly WrapPanel _p = new(); bool _tire, _loin; readonly DateTime _ne = DateTime.Now; Point? _bas;
    public static void Montrer(IconePlan i)
    {
        if (Actuelle is { Ferme: false } a) { if (a._cle == i.Cle) return; a.Fermer(); } if (Groupes.De(i.Cle) is not { } g) return;
        var v = Actuelle = new GroupeVue(g, i); if (Fige == null) v.E = Ecran.Tous().FirstOrDefault(x => i.X >= x.Zone.L && i.X < x.Zone.R && i.Y >= x.Zone.T && i.Y < x.Zone.B) ?? v.E;
        v.Placer((w, h, z, e) => ((int)Math.Clamp(i.X + 24 * e - w / 2.0, z.L + 10, Math.Max(z.L + 10, z.R - w - 10)), (int)Math.Clamp(i.Y + 28 * e - h / 2.0, z.T + 10, Math.Max(z.T + 10, z.B - h - 10)))); if (Fige != null) return;
        v.Activate(); PremierPlan(v.H);
    }
    GroupeVue(Groupe g, IconePlan i) : base(true, 26, .94)
    {
        _g = g; _cle = i.Cle; int n = i.Membres.Count, col = n <= 4 ? 2 : n <= 9 ? 3 : 4; _p.Width = col * 104; AllowDrop = true;
        _nom = new TextBox { Text = g.Nom, ContextMenu = null, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Theme.Encre, CaretBrush = Theme.Accent, SelectionBrush = Theme.Accent, FontSize = 17, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center, Margin = new Thickness(6, 2, 6, 10), MaxLength = 40 };
        _nom.LostKeyboardFocus += (_, _) => Groupes.Nommer(_g, _nom.Text); Closed += (_, _) => { if (Actuelle == this) Actuelle = null; };
        foreach (var m in i.Membres) _p.Children.Add(Case(m, i));
        V.Contenu.Children.Add(new StackPanel { Margin = new Thickness(14, 16, 14, 12), Children = { _nom, new ScrollViewer { Content = _p, MaxHeight = 5 * 108, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false } } });
        Deactivated += (_, _) => { if (!_tire) Finir(); }; PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Finir(); } else if (e.Key == Key.Enter) { e.Handled = true; if (_nom.IsKeyboardFocused) { Groupes.Nommer(_g, _nom.Text); Keyboard.ClearFocus(); } } };
        DragOver += (_, e) => { e.Effects = Prise != null ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; }; Drop += (_, e) => { e.Handled = true; e.Effects = DragDropEffects.None; Lache(e.GetPosition(_p)); };
        MouseLeftButtonDown += (_, _) => { if (_nom.IsKeyboardFocused) { Groupes.Nommer(_g, _nom.Text); Keyboard.ClearFocus(); } };
    }
    void Finir() { Groupes.Nommer(_g, _nom.Text); Fermer(); }
    UIElement Case(IconePlan m, IconePlan i)
    {
        var t = Theme.Texte(m.Nom, 12); t.TextAlignment = TextAlignment.Center; t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.MaxHeight = 33; t.Margin = new Thickness(3, 7, 3, 0); t.HorizontalAlignment = HorizontalAlignment.Center;
        var b = new Touche(new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 11, 0, 0), Children = { new IconeSeule(m.Cle, m.E, 46), t } }, 18) { Width = 100, Height = 104, Margin = new Thickness(2), Tag = m.Cle };
        b.Clic += () => { if ((DateTime.Now - _ne).TotalMilliseconds < 450) return; Finir(); ClicBureau.Ouvrir(m.Cle); }; // le second clic d'un double-clic ne lance rien
        b.ClicDroit += () => { GetCursorPos(out var c); var l = new List<string> { m.Cle }; Finir(); ClicBureau.Element(new Point(c.X, c.Y), l, x => { x.Ajouter("Sortir du dossier", "grille", () => Plan.Sortir(_g, m.Cle, i.X, i.Y, E.Echelle)); x.Ligne(); }); };
        b.PreviewMouseLeftButtonDown += (_, e) => _bas = e.GetPosition(_p); b.PreviewMouseLeftButtonUp += (_, _) => _bas = null;
        b.PreviewMouseMove += (_, e) => { if (_bas is not { } d || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(_p) - d).Length < 7) return; _bas = null; Glisser(m.Cle, b); }; return b;
    }
    void Glisser(string cle, UIElement b)
    {
        var d = new DataObject(); d.SetData("Atelier.Bureau", "1"); if (Path.IsPathRooted(cle)) d.SetData(DataFormats.FileDrop, new[] { cle }); Prise = (_g, cle); _tire = true; b.Opacity = .35;
        QueryContinueDragEventHandler suivre = (_, _) => { if (_loin) return; GetCursorPos(out var p); int m = (int)(14 * E.Echelle); if (p.X < Zone.L - m || p.X > Zone.R + m || p.Y < Zone.T - m || p.Y > Zone.B + m) { _loin = true; SetWindowPos(H, IntPtr.Zero, -20000, -20000, 0, 0, 0x15); } }; // sorti : le dossier se retire pour montrer le bureau
        QueryContinueDrag += suivre;
        try { DragDrop.DoDragDrop(this, d, DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); } catch (Exception e) { Dossier.Journal("glisser : " + e.Message); }
        QueryContinueDrag -= suivre; Prise = null; _tire = false; b.Opacity = 1; Plan.Bientot(); if (_loin || !IsActive) Finir();
    }
    void Lache(Point p)
    {
        if (Prise is not { } x) return; foreach (Touche t in _p.Children) if (new Rect(t.TranslatePoint(default, _p), t.RenderSize).Contains(p) && (string)t.Tag != x.cle)
            { var de = _p.Children.OfType<Touche>().First(u => (string)u.Tag == x.cle); int a = _p.Children.IndexOf(t); _p.Children.Remove(de); _p.Children.Insert(a, de); Groupes.Ranger(_g, x.cle, (string)t.Tag); Plan.Reafficher(); return; }
    }
}
