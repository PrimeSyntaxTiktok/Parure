using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Barre.Natif;

namespace Barre;

/// <summary>Dossiers d'applis dans la barre : une épingle qui en contient d'autres.</summary>
static class DossiersBarre
{
    public const string Debut = "groupe:";
    static Epingle Parent(Config c, Epingle e) => c.Epingles.FirstOrDefault(d => d.Dans?.Contains(e) == true);
    static bool Meme(Epingle a, Epingle b) => string.Equals(a.Id, b.Id, StringComparison.OrdinalIgnoreCase);
    public static bool Epinglee(Config c, string id) => c.Epingles.Any(e => e.Id == id || e.Dans?.Any(x => x.Id == id) == true);
    public static void Retirer(Config c, string id) { c.Epingles.RemoveAll(e => e.Id == id); foreach (var d in c.Epingles) d.Dans?.RemoveAll(e => e.Id == id); Ranger(c); }
    /// <summary>Un dossier d'une seule app redevient l'app, un dossier vide disparaît.</summary>
    static void Ranger(Config c) { for (int i = c.Epingles.Count - 1; i >= 0; i--) if (c.Epingles[i].Dans is { Count: < 2 } d) { if (d.Count == 1) c.Epingles[i] = d[0]; else c.Epingles.RemoveAt(i); } }

    /// <summary>Pose une app sur une autre, ou sur un dossier.</summary>
    public static Epingle Reunir(Config c, Epingle e, Epingle cible)
    {
        if (e == cible || e.Dans != null || !c.Epingles.Contains(e)) return null; int i = c.Epingles.IndexOf(cible); if (i < 0) return null;
        var d = cible; if (cible.Dans == null) c.Epingles[i] = d = new Epingle { Id = Debut + Guid.NewGuid().ToString("N")[..8], Dans = [cible] };
        c.Epingles.Remove(e); if (!d.Dans.Any(x => Meme(x, e))) d.Dans.Add(e); d.Nom ??= c.Jeux != null && d.Dans.All(x => c.Jeux.Contains(x.Id)) ? "Jeux" : "Dossier"; return d;
    }
    /// <summary>Sort une app, à côté de son dossier ou à la place demandée.</summary>
    public static void Sortir(Config c, Epingle e, int place = -1)
    {
        if (Parent(c, e) is not { } d) return; d.Dans.Remove(e); c.Epingles.Insert(place < 0 ? c.Epingles.IndexOf(d) + 1 : Math.Min(place, c.Epingles.Count), e); Ranger(c);
    }
    public static void Separer(Config c, Epingle d) { int i = c.Epingles.IndexOf(d); if (i < 0 || d.Dans == null) return; c.Epingles.RemoveAt(i); c.Epingles.InsertRange(i, d.Dans); }

    static readonly Dictionary<string, ImageSource> _ic = []; public static void Oublier() => _ic.Clear();
    /// <summary>Les quatre premières icônes sur une tuile.</summary>
    public static ImageSource Icone(List<App1> l)
    {
        var q = l.Take(4).ToList(); var k = string.Join("|", q.Select(a => a.Id)); if (_ic.TryGetValue(k, out var i)) return i;
        var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
        using (var dc = v.RenderOpen())
        {
            dc.DrawRoundedRectangle(Theme.B(46, 255, 255, 255), new Pen(Theme.B(56, 255, 255, 255), 1.5), new Rect(1, 1, 94, 94), 24, 24);
            for (int n = 0; n < q.Count; n++) if (q[n].Icone != null) dc.DrawImage(q[n].Icone, new Rect(13 + n % 2 * 37, 13 + n / 2 * 37, 33, 33));
        }
        var b = new RenderTargetBitmap(96, 96, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return _ic[k] = b;
    }
}

/// <summary>Contenu d'un dossier de la barre : un clic lance ou ramène l'app, on glisse pour ranger ou sortir.</summary>
class DossierPanneau : Panneau
{
    readonly Epingle _d; readonly TextBox _nom; readonly WrapPanel _p = new(); (Touche t, App1 a)? _prise; Point _bas; bool _glisse; RECT _r; bool _fini;
    public DossierPanneau(Noyau n, BarreEcran b, App1 a) : base(n, b, true, 24)
    {
        _d = a.Epingle; int c = a.Membres.Count; _p.Width = (c <= 4 ? 2 : c <= 9 ? 3 : 4) * 104;
        _nom = new TextBox { Text = _d.Nom, ContextMenu = null, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Theme.Encre, CaretBrush = Theme.Accent, SelectionBrush = Theme.Accent, FontSize = 17, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center, Margin = new Thickness(6, 2, 6, 10), MaxLength = 40 };
        foreach (var m in a.Membres) _p.Children.Add(Case(m));
        V.Contenu.Children.Add(new StackPanel { Margin = new Thickness(14, 16, 14, 12), Children = { _nom, new ScrollViewer { Content = _p, MaxHeight = 5 * 108, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false } } });
        PreviewKeyDown += (_, e) => { if (e.Key != Key.Enter || !_nom.IsKeyboardFocused) return; e.Handled = true; Nommer(); Keyboard.ClearFocus(); };
        MouseLeftButtonDown += (_, _) => { if (_nom.IsKeyboardFocused) { Nommer(); Keyboard.ClearFocus(); } };
        PreviewMouseMove += (_, e) => Bouger(e); PreviewMouseLeftButtonUp += (_, e) => Lacher(e); LostMouseCapture += (_, _) => Reposer();
    }
    protected override void Ouvert(RECT r) => _r = r;
    void Nommer() { var t = _nom.Text.Trim(); if (_fini || t.Length == 0 || t == _d.Nom) return; _d.Nom = t; N.Garder(); }
    public override void Fermer() { Nommer(); _fini = true; base.Fermer(); }

    Touche Case(App1 m)
    {
        var t = Theme.Texte(m.Nom, 12); t.TextAlignment = TextAlignment.Center; t.TextWrapping = TextWrapping.Wrap; t.MaxHeight = 33; t.Margin = new Thickness(3, 6, 3, 0); t.HorizontalAlignment = HorizontalAlignment.Center;
        var point = new Border { Height = 3, Width = m.Fenetres.Count == 0 ? 0 : m.Fenetres.Count > 1 ? 13 : 7, CornerRadius = new CornerRadius(1.5), Background = Theme.Accent, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
        var im = new Image { Source = m.Icone, Width = 46, Height = 46 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality);
        var b = new Touche(new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 9, 0, 0), Children = { im, point, t } }, 18) { Width = 100, Height = 104, Margin = new Thickness(2), Tag = m };
        b.Clic += () => { if (_glisse) return; N.FermerPanneaux(); N.Aller(m); }; b.ClicMilieu += () => { N.FermerPanneaux(); m.Lancer(); };
        b.ClicDroit += () => Menu(m); b.PreviewMouseLeftButtonDown += (_, e) => { _prise = (b, m); _bas = e.GetPosition(this); _glisse = false; }; return b;
    }
    void Menu(App1 m)
    {
        var x = new Menu1(N, B); x.Ajouter(m.Nom, m.Icone, () => { N.FermerPanneaux(); m.Lancer(); });
        foreach (var f in m.Fenetres.Take(6)) x.Ajouter(f.Titre, "fenetre", () => { N.FermerPanneaux(); Apps.Activer(f.H); });
        x.Ajouter("Sortir du dossier", "grille", () => { N.FermerPanneaux(); DossiersBarre.Sortir(N.C, m.Epingle); N.Garder(); });
        x.Ajouter("Désépingler", "epingle", () => { N.FermerPanneaux(); DossiersBarre.Retirer(N.C, m.Epingle.Id); N.Garder(); });
        if (m.Fenetres.Count > 0) x.Ajouter(m.Fenetres.Count > 1 ? "Fermer les fenêtres" : "Fermer", "croix", () => { N.FermerPanneaux(); m.Fenetres.ForEach(f => Apps.Fermer(f.H)); });
        Attacher(x); GetCursorPos(out var c); x.OuvrirA(c.X, c.Y);
    }

    /* glisser */
    void Bouger(MouseEventArgs e)
    {
        if (_prise is not { } p || e.LeftButton != MouseButtonState.Pressed) return; var d = e.GetPosition(this) - _bas;
        if (!_glisse) { if (d.Length < 8) return; _glisse = true; p.t.Annuler(); Mouse.Capture(this, CaptureMode.SubTree); Panel.SetZIndex(p.t, 1); p.t.IsHitTestVisible = false; }
        if (p.t.Child.RenderTransform is not TranslateTransform t || t.IsFrozen) p.t.Child.RenderTransform = t = new TranslateTransform(); t.X = d.X; t.Y = d.Y; p.t.Opacity = Dehors() ? .35 : .85;
    }
    bool Dehors() { GetCursorPos(out var c); return c.X < _r.L || c.X > _r.R || c.Y < _r.T || c.Y > _r.B; }
    void Reposer() { if (_prise is not { } p) return; _prise = null; p.t.Child.RenderTransform = Transform.Identity; p.t.Opacity = 1; p.t.IsHitTestVisible = true; Panel.SetZIndex(p.t, 0); Dispatcher.BeginInvoke(() => _glisse = false); }
    void Lacher(MouseButtonEventArgs e)
    {
        if (_prise is not { } p) return; if (!_glisse) { _prise = null; return; } e.Handled = true; var ou = e.GetPosition(_p); bool dehors = Dehors(); Reposer(); Mouse.Capture(null);
        if (dehors) { GetCursorPos(out var c); var z = B.Zone; int place = B.E.Principal && c.X >= z.L && c.X < z.R && c.Y >= z.T && c.Y < z.B ? B.IndexPour(c.X) : -1; N.FermerPanneaux(); DossiersBarre.Sortir(N.C, p.a.Epingle, place); N.Garder(); return; }
        foreach (Touche t in _p.Children) if (t != p.t && new Rect(t.TranslatePoint(default, _p), t.RenderSize).Contains(ou)) { Ranger(p.t, t); return; }
    }
    public void Ranger(Touche de, Touche vers)
    {
        int i = _p.Children.IndexOf(vers); _p.Children.Remove(de); _p.Children.Insert(i, de); var l = _p.Children.Cast<Touche>().Select(x => ((App1)x.Tag).Epingle).ToList(); if (l.Any(x => !_d.Dans.Contains(x))) return; _d.Dans.Clear(); _d.Dans.AddRange(l); N.Garder();
    }
}
