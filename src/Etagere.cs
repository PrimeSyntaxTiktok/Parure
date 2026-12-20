using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Barre.Natif;

namespace Barre;

/// <summary>Étagère au bord droit de l'écran : on y pose des fichiers le temps de changer de dossier ou d'app, puis on les reprend. Rien n'est copié ni déplacé tant qu'ils y sont.</summary>
static class Etagere
{
    static string F => Dossier.Fichier("etagere.json"); public static List<string> L = []; static Bord _b; static Panneau_ _p; static DispatcherTimer _t;
    public static void Regler(bool v)
    {
        if (v == (_b != null)) return; if (!v) { _t.Stop(); _p?.Fermer(); _p = null; _b.Close(); _b = null; return; }
        try { if (File.Exists(F)) L = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(F)) ?? []; } catch { } L.RemoveAll(x => !File.Exists(x) && !Directory.Exists(x)); _b = new Bord(); _t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; _t.Tick += (_, _) => _b?.Verifier(); _t.Start();
    }
    static void Garder() { try { File.WriteAllText(F, JsonSerializer.Serialize(L)); } catch (Exception e) { Dossier.Journal("etagere : " + e.Message); } _b?.Peindre(); }
    public static void Replacer() => _b?.Place();
    public static void Ajouter(IEnumerable<string> l) { foreach (var f in l) if (!L.Contains(f)) L.Add(f); Garder(); _p?.Refaire(); }
    public static void Oter(IEnumerable<string> l) { foreach (var f in l.ToList()) L.Remove(f); Garder(); _p?.Refaire(); }
    public static void Ouvrir(bool tient) { if (_p is { Ferme: false }) return; _p = new Panneau_(tient); }
    public static void Basculer() { if (_p is { Ferme: false }) { _p.Fermer(); _p = null; } else Ouvrir(false); }

    /// <summary>Trait discret collé au bord.</summary>
    class Bord : Couche
    {
        readonly Border _t; Ecran _e; RECT _r; bool _cache;
        public Bord() : base(false)
        {
            _t = new Border { Width = 4, Height = 92, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 3, 0) }; var g = new Grid { Background = Theme.Rien, Children = { _t }, AllowDrop = true }; Content = g; Peindre(); Place(); Show(); Poser(_r);
            g.MouseEnter += (_, _) => Theme.Anime(_t, WidthProperty, 7, 120); g.MouseLeave += (_, _) => Theme.Anime(_t, WidthProperty, 4, 160); g.MouseLeftButtonUp += (_, _) => Basculer(); g.DragEnter += (_, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) Ouvrir(true); }; g.DragOver += (_, e) => { e.Effects = DragDropEffects.None; e.Handled = true; };
        }
        public void Place() { _e = Flottant.Principal(); double s = _e.Echelle; int h = (int)(190 * s), c = (_e.Zone.T + _e.Zone.B) / 2; _r = new RECT { L = _e.Zone.R - (int)(12 * s), R = _e.Zone.R, T = c - h / 2, B = c + h / 2 }; if (IsVisible) Poser(_r); }
        public void Peindre() { _t.Background = L.Count > 0 ? Theme.Accent : Theme.Point; _t.Opacity = L.Count > 0 ? 1 : .55; }
        public void Verifier() { bool p = Apps.PleinEcran(_e.Zone, _r); if (p == _cache) return; _cache = p; Visibility = p ? Visibility.Hidden : Visibility.Visible; if (p) { _p?.Fermer(); _p = null; } else Poser(_r); }
    }
    public static FrameworkElement Vue(string f, double t)
    {
        bool d = Directory.Exists(f); var im = new Image { Width = t, Height = t, Stretch = Stretch.Uniform }; if (d) im.Source = Dessin.ImageDossier(96); else { var x = Path.GetExtension(f).ToLowerInvariant(); im.Source = Dessin.ImagePage(f, 96); if (x is ".exe" or ".lnk" or ".url" || Outils.Images.Contains(x) || Outils.Medias.Contains(x)) _ = Coquille.Sta(() => Coquille.Image(f, 128, x is ".exe" or ".lnk" or ".url")).ContinueWith(r => { if (r.Status == TaskStatus.RanToCompletion && r.Result != null) im.Dispatcher.BeginInvoke(() => im.Source = r.Result); }); } return im;
    }

    internal class Panneau_ : Flottant
    {
        readonly StackPanel _l = new(); readonly TextBlock _n = Theme.Texte("", 13, Theme.Doux); readonly DockPanel _pied; readonly Border _vide; readonly DispatcherTimer _sort = new() { Interval = TimeSpan.FromMilliseconds(900) }; bool _tire;
        public Panneau_(bool tient) : base(false, 22, .95)
        {
            var t = Theme.Texte("Étagère", 16, null, true); _n.Margin = new Thickness(10, 2, 0, 0); var tete = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 2, 0, 12), Children = { t, _n } }; var i = Theme.Icone("telecharger", 30); i.Stroke = Theme.Doux; i.HorizontalAlignment = HorizontalAlignment.Center; _vide = new Border { Height = 150, CornerRadius = new CornerRadius(16), BorderBrush = Theme.Trait, BorderThickness = new Thickness(1.5), Background = Theme.Plein, Child = i };
            var tx = Theme.Texte("Tout prendre", 14, Theme.Nuit, true); tx.HorizontalAlignment = HorizontalAlignment.Center; var prendre = new Touche(tx, 12) { Height = 40, Repos = Theme.Accent, Cursor = Cursors.Hand }; prendre.Peindre(); Glisse(prendre, () => [.. L]); var ic = Theme.Icone("poubelle", 17); ic.HorizontalAlignment = HorizontalAlignment.Center; var vider = new Touche(new Grid { Children = { ic } }, 12) { Width = 44, Height = 40, Repos = Theme.Plein, Margin = new Thickness(8, 0, 0, 0) }; vider.Peindre(); vider.Clic += () => Oter(L); DockPanel.SetDock(vider, Dock.Right); _pied = new DockPanel { Margin = new Thickness(0, 10, 0, 0), Children = { vider, prendre } };
            var s = new ScrollViewer { Content = _l, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }; s.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), Theme.Defile); V.Contenu.Background = Theme.Rien; V.Contenu.AllowDrop = true; V.Contenu.Children.Add(new StackPanel { Width = 262, Margin = new Thickness(14), Children = { tete, _vide, s, _pied } });
            V.Contenu.DragOver += (_, e) => { bool ok = !_tire && e.Data.GetDataPresent(DataFormats.FileDrop); e.Effects = !ok ? DragDropEffects.None : e.AllowedEffects.HasFlag(DragDropEffects.Link) ? DragDropEffects.Link : DragDropEffects.Copy; e.Handled = true; _sort.Stop(); _vide.BorderBrush = ok ? Theme.Accent : Theme.Trait; }; V.Contenu.DragLeave += (_, _) => { _vide.BorderBrush = Theme.Trait; _sort.Stop(); _sort.Start(); }; V.Contenu.Drop += (_, e) => { e.Handled = true; _vide.BorderBrush = Theme.Trait; if (!_tire && e.Data.GetData(DataFormats.FileDrop) is string[] l) { e.Effects = e.AllowedEffects.HasFlag(DragDropEffects.Link) ? DragDropEffects.Link : DragDropEffects.Copy; Ajouter(l); } _sort.Stop(); _sort.Start(); };
            _sort.Tick += (_, _) => { if (_tire || IsMouseOver) return; _sort.Stop(); Fermer(); }; MouseEnter += (_, _) => _sort.Stop(); MouseLeave += (_, _) => { if (!_tire) { _sort.Stop(); _sort.Start(); } }; Refaire(); if (!tient && Fige == null) { _sort.Interval = TimeSpan.FromSeconds(1.2); _sort.Start(); }
        }
        public void Refaire()
        {
            _l.Children.Clear(); _n.Text = L.Count == 0 ? "" : L.Count.ToString(); _vide.Visibility = L.Count == 0 ? Visibility.Visible : Visibility.Collapsed; _pied.Visibility = L.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            foreach (var f in L)
            {
                var x = Theme.Icone("croix", 11); x.HorizontalAlignment = HorizontalAlignment.Center; var c = new Touche(new Grid { Children = { x } }, 8) { Width = 26, Height = 26, Visibility = Visibility.Hidden }; c.Clic += () => Oter([f]); DockPanel.SetDock(c, Dock.Right); var im = Vue(f, 38); im.Margin = new Thickness(0, 0, 11, 0); var n = Theme.Texte(Coquille.NomAffiche(f), 13.5); var t = new Touche(new DockPanel { Margin = new Thickness(8, 0, 6, 0), Children = { c, im, n } }, 12) { Height = 52 }; t.MouseEnter += (_, _) => c.Visibility = Visibility.Visible; t.MouseLeave += (_, _) => c.Visibility = Visibility.Hidden; Glisse(t, () => [f]);
                t.MouseRightButtonUp += (_, e) => { e.Handled = true; var m = new MenuF(); m.Ajouter("Ouvrir", "fenetre", () => { if (!Outils.Prendre(f)) MenusSys.Lancer(f); }); m.Ajouter("Copier", "copier", () => Coquille.Copier([f], false)); m.Ajouter("Retirer", "croix", () => Oter([f])); m.Ouvrir(t.PointToScreen(e.GetPosition(t))); }; _l.Children.Add(t);
            }
            Placer((w, h, z, s) => (E.Zone.R - w - (int)(18 * s), (E.Zone.T + E.Zone.B - h) / 2), 26, 0, !IsVisible);
        }
        void Glisse(Touche t, Func<string[]> quoi)
        {
            Point? d = null; t.PreviewMouseLeftButtonDown += (_, e) => d = e.GetPosition(this); t.PreviewMouseLeftButtonUp += (_, _) => d = null;
            t.PreviewMouseMove += (_, e) =>
            {
                if (d is not { } a || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(this) - a).Length < 6) return; d = null; t.Annuler(); var l = quoi().Where(f => File.Exists(f) || Directory.Exists(f)).ToArray(); if (l.Length == 0) return; _tire = true; _sort.Stop();
                try { if (DragDrop.DoDragDrop(t, new DataObject(DataFormats.FileDrop, l), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link) != DragDropEffects.None) Oter(l); } catch (Exception x) { Dossier.Journal("etagere : " + x.Message); } finally { _tire = false; _sort.Start(); }
            };
        }
        public override void Fermer() { _sort.Stop(); base.Fermer(); }
    }
}
