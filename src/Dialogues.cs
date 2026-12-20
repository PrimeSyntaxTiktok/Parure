using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Barre.Natif;

namespace Barre;

/// <summary>Redessine les boîtes de message de toutes les apps. L'originale reste là, invisible, et reçoit la réponse ; au moindre doute on ne touche à rien.</summary>
static class Dialogues
{
    public record Bouton(IntPtr H, int Id, string Texte, bool Defaut);
    public record Boite(IntPtr H, string Titre, string Texte, string Icone, List<Bouton> Boutons);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, StringBuilder l, uint f, uint ms, out IntPtr r);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
    [DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr h);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, EnumProc p, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr LoadIcon(IntPtr h, IntPtr n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string n, IntPtr v);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h, string n);
    const string Marque = "Parure.Dialogue";

    static IntPtr _h; static EventProc _p; static readonly Dictionary<IntPtr, Message1> _l = [];
    public static void Regler(bool v)
    {
        if (v == (_h != IntPtr.Zero)) return; if (!v) { UnhookWinEvent(_h); _h = IntPtr.Zero; foreach (var m in _l.Values.ToList()) m.Fermer(); _l.Clear(); Rendre(); return; }
        Rendre(); _p = (k, ev, h, obj, ch, t, tm) => { if (obj == 0 && ch == 0) Voir(h); }; _h = SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, _p, 0, 0, 0);
    }
    /// <summary>Rend visibles les boîtes cachées ; sert aussi au gardien.</summary>
    public static void Rendre() => EnumWindows((h, _) => { if (GetProp(h, Marque) != IntPtr.Zero) Montrer(h); return true; }, IntPtr.Zero);
    internal static void Montrer(IntPtr h) { RemoveProp(h, Marque); SetLayeredWindowAttributes(h, 0, 255, 2); SetLong(h, -20, new IntPtr(GetLong(h, -20).ToInt64() & ~0x80000L)); }
    internal static bool Cacher(IntPtr h)
    {
        long ex = GetLong(h, -20).ToInt64(); if ((ex & 0x80000) != 0) return false; SetLong(h, -20, new IntPtr(ex | 0x80000)); if ((GetLong(h, -20).ToInt64() & 0x80000) == 0) return false; // app en administrateur : Windows garde la main
        SetProp(h, Marque, 1); if (SetLayeredWindowAttributes(h, 0, 0, 2)) return true; Montrer(h); return false;
    }
    internal static string Lire(IntPtr h) { var s = new StringBuilder(8192); return SendMessageTimeout(h, 0x0D, new IntPtr(8192), s, 2, 250, out _) == IntPtr.Zero ? null : s.ToString(); }
    static readonly Dictionary<IntPtr, string> _ic = new() { [LoadIcon(0, 32513)] = "erreur", [LoadIcon(0, 32514)] = "question", [LoadIcon(0, 32515)] = "attention", [LoadIcon(0, 32516)] = "info" };
    /// <summary>Contenu d'une vraie boîte de message (texte, icône et boutons standards) ; null pour toute autre fenêtre.</summary>
    public static Boite Analyser(IntPtr h)
    {
        if (Classe(h) != "#32770") return null; var enfants = new List<IntPtr>(); EnumChildWindows(h, (c, _) => { enfants.Add(c); return enfants.Count < 12; }, IntPtr.Zero); if (enfants.Count is 0 or > 8) return null;
        string texte = null, icone = null; var bt = new List<Bouton>();
        foreach (var c in enfants)
        {
            int id = GetDlgCtrlID(c) & 0xFFFF; long s = GetLong(c, -16).ToInt64(); bool vu = (s & 0x10000000) != 0;
            switch (Classe(c))
            {
                case "Static" when id == 0xFFFF: if (texte != null) return null; texte = Lire(c); if (texte == null) return null; break;
                case "Static" when id == 20: if (vu) { SendMessageTimeout(c, 0x171, IntPtr.Zero, IntPtr.Zero, 2, 150, out var ic); icone = _ic.GetValueOrDefault(ic) ?? ""; } break;
                case "Button" when id is >= 1 and <= 11: if (!vu) break; if ((s & 0xF) > 1 || !IsWindowEnabled(c)) return null; var t = Lire(c); if (string.IsNullOrEmpty(t)) return null; bt.Add(new Bouton(c, id, t.Replace("&&", "\u0001").Replace("&", "").Replace("\u0001", "&"), (s & 0xF) == 1)); break;
                default: return null; // autre chose qu'une boîte de message
            }
        }
        return string.IsNullOrWhiteSpace(texte) || bt.Count is 0 or > 4 ? null : new Boite(h, Titre(h), texte, icone, bt);
    }
    static void Voir(IntPtr h)
    {
        if (_l.ContainsKey(h) || Classe(h) != "#32770") return;
        try { var b = Analyser(h); if (b == null || !IsWindowVisible(h) || !Cacher(h)) return; var m = new Message1(b); _l[h] = m; m.Parti += () => _l.Remove(h); m.Montrer(); } catch (Exception e) { Dossier.Journal("boite de message : " + e.Message); if (GetProp(h, Marque) != IntPtr.Zero) Montrer(h); _l.Remove(h); }
    }
    /// <summary>Appuie sur le bouton de l'originale.</summary>
    public static void Repondre(Boite b, Bouton x) { if (x == null) PostMessage(b.H, 0x10, IntPtr.Zero, IntPtr.Zero); else PostMessage(b.H, 0x111, new IntPtr(x.Id), x.H); }
}

/// <summary>Notre version d'une boîte de message.</summary>
class Message1 : Flottant
{
    readonly Dialogues.Boite _b; readonly List<Touche> _t = []; int _sel; readonly DispatcherTimer _suivi = new() { Interval = TimeSpan.FromMilliseconds(120) }; int _tours; public event Action Parti; bool _repondu;
    public Message1(Dialogues.Boite b) : base(true, 22, .96)
    {
        _b = b; if (Fige == null) E = Ecran.Tous().FirstOrDefault(e => e.H == MonitorFromWindow(b.H, 2)) ?? E; var (ic, co) = b.Icone switch { "erreur" => ("croix", Theme.B(255, 0xFF, 0x5D, 0x73)), "attention" => ("eclair", Theme.B(255, 0xF2, 0xC1, 0x4E)), "question" => ("info", (Brush)Theme.Accent), _ => ("info", Theme.Accent) };
        var tete = new DockPanel(); if (b.Icone != null) { var i = Theme.Icone(ic, 20); i.Stroke = Theme.Nuit; i.HorizontalAlignment = HorizontalAlignment.Center; var r = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(13), Background = co, Child = i, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top }; tete.Children.Add(r); }
        var ti = Theme.Texte(string.IsNullOrWhiteSpace(b.Titre) ? "Message" : b.Titre, 16.5, null, true); ti.TextWrapping = TextWrapping.Wrap; tete.Children.Add(ti); var tx = new TextBox { Text = b.Texte, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Theme.Doux, SelectionBrush = Theme.Accent, FontSize = 14, ContextMenu = null, IsTabStop = false, Padding = new Thickness(0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 360, Margin = new Thickness(0, 13, 0, 0) }; tx.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), Theme.Defile);
        double lt = b.Boutons.Count * (b.Boutons.Max(x => x.Texte.Length) * 8.6 + 40), la = Math.Max(b.Texte.Length > 260 ? 560 : 440, Math.Min(lt, 780)); bool bas = lt > 780; var g = new System.Windows.Controls.Primitives.UniformGrid { Rows = bas ? 0 : 1, Columns = bas ? 1 : 0, Margin = new Thickness(-4, 20, -4, 0) }; _sel = Math.Max(0, b.Boutons.FindIndex(x => x.Defaut));
        for (int i = 0; i < b.Boutons.Count; i++) { int n = i; bool fort = i == _sel; var t = Theme.Texte(b.Boutons[i].Texte, 14.5, fort ? Theme.Nuit : Theme.Encre, fort); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(12, 0, 12, 1); var k = new Touche(t, 13) { Height = 42, Repos = fort ? Theme.Accent : Theme.Plein, Margin = new Thickness(4, 0, 4, bas ? 6 : 0), BorderThickness = new Thickness(1.5) }; k.Peindre(); k.Clic += () => Choisir(n); _t.Add(k); g.Children.Add(k); }
        V.Contenu.Children.Add(new StackPanel { Width = la, Margin = new Thickness(22), Children = { tete, tx, g } }); PreviewKeyDown += (_, e) => Clavier0(e); Marquer(false);
        _suivi.Tick += (_, _) => { _tours++; if (!IsWindow(b.H) || !IsWindowVisible(b.H)) Fermer(); else if (_repondu && _tours > 12) { _repondu = false; V.IsEnabled = true; } };
    }
    void Marquer(bool clavier) { for (int i = 0; i < _t.Count; i++) _t[i].BorderBrush = clavier && i == _sel ? Theme.Encre : Brushes.Transparent; }
    void Clavier0(KeyEventArgs e)
    {
        var k = e.Key == Key.System ? e.SystemKey : e.Key; if (k == Key.C && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; try { Clipboard.SetText(_b.Titre + "\r\n\r\n" + _b.Texte); } catch { } return; } e.Handled = true;
        if (k == Key.Escape) { var a = _b.Boutons.FindIndex(x => x.Id == 2); if (a >= 0) Choisir(a); else if (_b.Boutons.Count == 1) Choisir(0); } else if (k is Key.Enter or Key.Space) Choisir(_sel); else if (k is Key.Right or Key.Tab && Keyboard.Modifiers == 0) { _sel = (_sel + 1) % _t.Count; Marquer(true); } else if (k is Key.Left or Key.Tab) { _sel = (_sel + _t.Count - 1) % _t.Count; Marquer(true); }
        else if (k is >= Key.A and <= Key.Z) { var l = k.ToString(); int n = _b.Boutons.FindIndex(x => x.Texte.StartsWith(l, StringComparison.CurrentCultureIgnoreCase)); if (n >= 0) Choisir(n); }
    }
    void Choisir(int i) { if (_repondu) return; _repondu = true; _tours = 0; V.IsEnabled = false; Dialogues.Repondre(_b, _b.Boutons[i]); }
    public void Montrer()
    {
        GetWindowRect(_b.H, out var r); Placer((w, h, z, s) => (Math.Clamp((r.L + r.R - w) / 2, z.L + 8, Math.Max(z.L + 8, z.R - w - 8)), Math.Clamp((r.T + r.B - h) / 2, z.T + 8, Math.Max(z.T + 8, z.B - h - 8)))); _suivi.Start(); if (Fige != null) return; Activate(); PremierPlan(H); Focus();
    }
    public override void Fermer() { if (Ferme) return; _suivi.Stop(); Parti?.Invoke(); base.Fermer(); }
}
