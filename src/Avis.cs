using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace Barre;

/// <summary>Notifications reçues par Windows.</summary>
static class Avis
{
    public record Un(uint Id, string Aumid, string App, string Titre, string Texte, DateTime Quand);
    static UserNotificationListener _l; static HashSet<uint> _vus; static bool _refus;
    public static List<Un> Tous = []; public static int NonLus => _vus == null ? 0 : Tous.Count(a => !_vus.Contains(a.Id));

    public static async Task Lire()
    {
        if (_refus) return;
        try
        {
            if (_l == null)
            {
                var l = UserNotificationListener.Current; var a = await l.RequestAccessAsync();
                if (a != UserNotificationListenerAccessStatus.Allowed) { _refus = true; Dossier.Journal("notifications : acces " + a); return; }
                _l = l;
            }
            var r = new List<Un>(); var deja = Tous.ToDictionary(a => a.Id); // une notification déjà lue ne change plus
            foreach (var n in await _l.GetNotificationsAsync(NotificationKinds.Toast))
                try
                {
                    if (deja.TryGetValue(n.Id, out var connu) && connu.Quand == n.CreationTime.LocalDateTime) { r.Add(connu); continue; } string app = "", id = null; try { id = n.AppInfo.AppUserModelId; app = n.AppInfo.DisplayInfo.DisplayName; } catch { }
                    var t = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements().Select(x => x.Text?.Trim()).Where(x => !string.IsNullOrEmpty(x)).ToList() ?? [];
                    if (t.Count == 0 && app == "") continue;
                    r.Add(new Un(n.Id, id, app, t.FirstOrDefault() ?? app, string.Join("\n", t.Skip(1)), n.CreationTime.LocalDateTime));
                }
                catch { }
            Tous = r.OrderByDescending(a => a.Quand).ToList();
            _vus ??= Tous.Select(a => a.Id).ToHashSet();
        }
        catch (Exception e) { _refus = _l == null; Dossier.Journal("notifications : " + e.Message); }
    }
    public static void Vu() { foreach (var a in Tous) _vus?.Add(a.Id); }
    public static void Retirer(Un a) { Tous.Remove(a); try { _l?.RemoveNotification(a.Id); } catch (Exception e) { Dossier.Journal("notifications : " + e.Message); } }
    public static void Vider() { foreach (var a in Tous.ToList()) Retirer(a); }
}

/// <summary>Liste des notifications, au-dessus du calendrier. Absente quand il n'y en a pas.</summary>
class ListeAvis : StackPanel
{
    readonly StackPanel _c = new(); readonly Action _taille, _fermer; string _cle;
    public ListeAvis(Action taille, Action fermer)
    {
        _taille = taille; _fermer = fermer;
        var x = Theme.Texte("Tout effacer", 13.5, Theme.Doux); x.Margin = new Thickness(12, 0, 12, 1);
        var b = new Touche(x, 9) { Height = 30, Margin = new Thickness(0, 0, -10, 0) }; b.Clic += () => { Avis.Vider(); Maj(); };
        var d = new DockPanel { Height = 34, Margin = new Thickness(0, -6, 0, 8) }; DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); d.Children.Add(Theme.Texte("Notifications", 15, null, true));
        Children.Add(d);
        var s = new ScrollViewer { MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = _c, Focusable = false, Margin = new Thickness(0, 0, -14, 0) };
        _c.Width = 316; _c.HorizontalAlignment = HorizontalAlignment.Left; s.Resources.Add(typeof(ScrollBar), Theme.Defile); Children.Add(s);
        Children.Add(new Border { Height = 1, Background = Theme.Trait, Margin = new Thickness(0, 12, 0, 10) });
        Maj();
    }
    /// <summary>Relit les notifications et redessine si la liste a changé.</summary>
    public async Task Relire() { await Avis.Lire(); Maj(); }
    void Maj()
    {
        Avis.Vu(); var l = Avis.Tous.Take(30).ToList(); var cle = DateTime.Now.ToString("HHmm") + string.Join(",", l.Select(a => a.Id)); if (cle == _cle) return; _cle = cle;
        _c.Children.Clear(); Visibility = l.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var a in l) _c.Children.Add(Carte(a));
        if (_c.Children.Count > 0) ((FrameworkElement)_c.Children[^1]).Margin = new Thickness(0);
        _taille();
    }
    static string Quand(DateTime d) { var e = DateTime.Now - d; return e.TotalMinutes < 1 ? "à l'instant" : e.TotalMinutes < 60 ? $"{(int)e.TotalMinutes} min" : d.Date == DateTime.Today ? d.ToString("HH:mm") : d.Date == DateTime.Today.AddDays(-1) ? "hier" : d.ToString("dd/MM"); }
    Touche Carte(Avis.Un a)
    {
        var tete = new DockPanel { Height = 24, Margin = new Thickness(0, 0, 0, 5) };
        var im = new Image { Width = 18, Height = 18, Margin = new Thickness(0, 0, 9, 0) }; 
        var cl = Theme.Icone("cloche", 17); cl.Stroke = Theme.Doux; cl.Margin = new Thickness(0, 0, 9, 0); cl.Visibility = Visibility.Collapsed; DockPanel.SetDock(cl, Dock.Left);
        void Cloche() { im.Visibility = Visibility.Collapsed; cl.Visibility = Visibility.Visible; }
        if (a.Aumid != null) Catalogue.Icone(a.Aumid, im, Cloche); else Cloche();
        var cr = Theme.Icone("croix", 12); cr.Stroke = Theme.Doux; cr.HorizontalAlignment = HorizontalAlignment.Center;
        var x = new Touche(cr, 8) { Width = 24, Height = 24, Margin = new Thickness(4, 0, -5, 0) }; x.Clic += () => { Avis.Retirer(a); Maj(); };
        var q = Theme.Texte(Quand(a.Quand), 12.5, Theme.Doux); DockPanel.SetDock(x, Dock.Right); DockPanel.SetDock(q, Dock.Right); DockPanel.SetDock(im, Dock.Left);
        tete.Children.Add(x); tete.Children.Add(q); tete.Children.Add(im); tete.Children.Add(cl); tete.Children.Add(Theme.Texte(a.App, 12.5, Theme.Doux));
        var p = new StackPanel { Margin = new Thickness(14, 10, 14, 12), Children = { tete, Long(a.Titre, 14.5, null, true, 40) } };
        if (a.Texte.Length > 0) p.Children.Add(Long(a.Texte, 13.5, Theme.Doux, false, 56));
        var c = new Touche(p, 15) { Repos = Theme.Plein, Margin = new Thickness(0, 0, 0, 8) }; c.Peindre();
        c.Clic += () => { Avis.Retirer(a); _fermer(); if (a.Aumid != null) new App1 { Id = a.Aumid }.Lancer(); };
        return c;
        static TextBlock Long(string t, double s, Brush b, bool g, double max) { var r = Theme.Texte(t, s, b, g); r.TextWrapping = TextWrapping.Wrap; r.MaxHeight = max; r.VerticalAlignment = VerticalAlignment.Top; return r; }
    }
}
