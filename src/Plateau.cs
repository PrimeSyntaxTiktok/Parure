using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Barre.Natif;

namespace Barre;

/// <summary>
/// Icônes de la zone de notification (Steam, Discord...). Les apps les envoient à la première fenêtre « Shell_TrayWnd » :
/// la barre en place une, invisible, devant celle de Windows, note chaque icône et transmet tout à Windows.
/// Tourne sur son propre fil : une barre occupée ne doit jamais bloquer les autres apps.
/// </summary>
static class Plateau
{
    public const string Titre = "Barre.Plateau";
    public class Icone { public IntPtr H; public uint Id, Msg, Version; public Guid G; public string Texte = ""; public bool Cachee; public ImageSource Image; internal long Dernier; }

    delegate IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct WC { public uint style; public Proc proc; public int a, b; public IntPtr inst, icon, cur, back; public string menu, nom; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct CDS { public IntPtr type; public int taille; public IntPtr p; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassW(ref WC c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowExW(uint ex, string c, string t, uint s, int x, int y, int w, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetMessageW(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessageW(ref MSG m);
    [DllImport("user32.dll")] static extern void PostQuitMessage(int c);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, IntPtr p);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
    [DllImport("user32.dll")] static extern bool SendNotifyMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string s);

    static readonly List<Icone> _l = []; static IntPtr _h, _vraie; static Proc _proc; static Thread _fil;
    public static event Action Change;

    public static void Demarrer()
    {
        var z = Ecran.Tous().First(e => e.Principal).Zone; var pret = new ManualResetEventSlim();
        _fil = new Thread(() =>
        {
            try
            {
                _proc = Fenetre; var c = new WC { proc = _proc, nom = "Shell_TrayWnd", inst = GetModuleHandleW(null) }; RegisterClassW(ref c);
                _h = CreateWindowExW(0x88, "Shell_TrayWnd", Titre, 0x86000000, z.L, z.B - 48, z.W, 48, IntPtr.Zero, IntPtr.Zero, c.inst, IntPtr.Zero);
                if (_h == IntPtr.Zero) { Dossier.Journal("plateau : fenetre refusee"); pret.Set(); return; }
                Devant(); SetTimer(_h, 1, 100, IntPtr.Zero);
            }
            finally { pret.Set(); }
            // demande a toutes les apps de redonner leur icone
            SendNotifyMessageW(new IntPtr(0xFFFF), RegisterWindowMessage("TaskbarCreated"), IntPtr.Zero, IntPtr.Zero);
            while (GetMessageW(out var m, IntPtr.Zero, 0, 0) > 0) DispatchMessageW(ref m);
        }) { IsBackground = true, Name = "plateau" };
        _fil.SetApartmentState(ApartmentState.STA); _fil.Start(); pret.Wait(3000);
    }
    public static void Arreter() { if (_h == IntPtr.Zero) return; PostMessage(_h, 0x10, IntPtr.Zero, IntPtr.Zero); _fil.Join(2000); }

    /// <summary>
    /// Demande de place à Windows. Dans un même processus, Windows passe un simple pointeur que l'explorateur ne peut pas lire :
    /// la fenêtre s'efface donc le temps de l'appel pour que la demande aille droit à l'explorateur.
    /// </summary>
    public static IntPtr Demander(uint m, ref APPBARDATA d)
    {
        var h = _h; if (h == IntPtr.Zero) return SHAppBarMessage(m, ref d);
        _efface = true;
        try { SetWindowPos(h, new IntPtr(1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); return SHAppBarMessage(m, ref d); }
        finally { _efface = false; SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }
    }
    static volatile bool _efface;
    static void Devant() { if (!_efface && FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null) != _h) SetWindowPos(_h, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }
    static IntPtr Transmettre(uint m, IntPtr w, IntPtr l)
    {
        if (!IsWindow(_vraie)) _vraie = BarreWindows.Vraie();
        if (_vraie == IntPtr.Zero) return IntPtr.Zero;
        SendMessageTimeoutW(_vraie, m, w, l, 2, 3000, out var r); return r;
    }
    static IntPtr Fenetre(IntPtr h, uint m, IntPtr w, IntPtr l)
    {
        switch (m)
        {
            case 0x113: Devant(); return IntPtr.Zero;
            case 0x10: _h = IntPtr.Zero; DestroyWindow(h); return IntPtr.Zero;
            case 0x02: PostQuitMessage(0); return IntPtr.Zero;
            case 0x4A:
                bool ok = false;
                try { var c = Marshal.PtrToStructure<CDS>(l); if (c.type == 1 && c.taille >= 8 + 24) ok = Noter(c.p, c.taille); }
                catch (Exception e) { Dossier.Journal("plateau : " + e.Message); }
                var r = Transmettre(m, w, l); return ok ? 1 : r;
        }
        return m is 0x111 or 0x1C or (>= 0x400 and < 0xC000) ? Transmettre(m, w, l) : DefWindowProcW(h, m, w, l);
    }

    /* contenu envoye par Shell_NotifyIcon : signature, action, puis la structure NOTIFYICONDATA en 32 bits */
    static bool Noter(IntPtr p, int taille)
    {
        uint action = (uint)Marshal.ReadInt32(p, 4); p += 8; taille -= 8;
        uint U(int o) => o + 4 <= taille ? (uint)Marshal.ReadInt32(p, o) : 0;
        var h = new IntPtr((int)U(4)); uint id = U(8), f = U(12);
        var g = (f & 0x20) != 0 && taille >= 952 ? Marshal.PtrToStructure<Guid>(p + 936) : Guid.Empty;
        lock (_l)
        {
            var i = _l.FirstOrDefault(x => g != Guid.Empty ? x.G == g : x.H == h && x.Id == id);
            if (action == 2) { if (i != null) _l.Remove(i); }
            else if (action == 4) { if (i != null) i.Version = U(800); }
            else if (action is 0 or 1)
            {
                if (i == null) { if ((f & 3) == 0 || !IsWindow(h)) return false; _l.Add(i = new Icone { G = g }); }
                i.H = h; i.Id = id; if ((f & 1) != 0) i.Msg = U(16);
                if ((f & 2) != 0 && U(20) is var ic && ic != 0)
                    try { var b = Imaging.CreateBitmapSourceFromHIcon(new IntPtr((int)ic), Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); b.Freeze(); i.Image = b; } catch { }
                if ((f & 4) != 0 && taille >= 280) { var t = Marshal.PtrToStringUni(p + 24, 128); int z = t.IndexOf('\0'); i.Texte = z >= 0 ? t[..z] : t; }
                if ((f & 8) != 0 && (U(284) & 1) != 0) i.Cachee = (U(280) & 1) != 0;
            }
            else return false;
        }
        Change?.Invoke(); return true;
    }

    /// <summary>Icônes à montrer ; son, réseau et batterie de Windows sont déjà dans la barre.</summary>
    public static List<Icone> Toutes() { lock (_l) { _l.RemoveAll(i => !IsWindow(i.H)); return _l.Where(i => !i.Cachee && i.Image != null && !(i.G.ToString() is var s && s.StartsWith("7820ae7") && s[7] is '3' or '4' or '5')).ToList(); } }

    static void Envoyer(Icone i, params uint[] ms)
    {
        GetCursorPos(out var c); GetWindowThreadProcessId(i.H, out var pid); AllowSetForegroundWindow(pid);
        foreach (var m in ms)
            if (i.Version >= 4) PostMessage(i.H, i.Msg, new IntPtr((c.Y << 16) | (c.X & 0xFFFF)), new IntPtr((int)(i.Id << 16 | m)));
            else PostMessage(i.H, i.Msg, new IntPtr((int)i.Id), new IntPtr((int)m));
    }
    public static void Gauche(Icone i)
    {
        long t = Environment.TickCount64; bool d = t - i.Dernier < 450; i.Dernier = d ? 0 : t;
        if (d) Envoyer(i, 0x203, 0x202); else if (i.Version >= 3) Envoyer(i, 0x201, 0x202, 0x400); else Envoyer(i, 0x201, 0x202);
    }
    public static void Droite(Icone i) { if (i.Version >= 3) Envoyer(i, 0x204, 0x205, 0x7B); else Envoyer(i, 0x204, 0x205); }
    public static void Milieu(Icone i) => Envoyer(i, 0x207, 0x208);
}

/// <summary>Panneau des icônes masquées.</summary>
class Icones : Panneau
{
    static readonly Style Bulle = (Style)XamlReader.Parse("""
        <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="ToolTip">
          <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ToolTip">
            <Border CornerRadius="9" Background="#F4161313" BorderBrush="#24FFFFFF" BorderThickness="1" Padding="11,6,11,7"><ContentPresenter/></Border>
          </ControlTemplate></Setter.Value></Setter>
        </Style>
        """);
    readonly UniformGrid _g = new() { Margin = new Thickness(10) }; bool _attend;
    public Icones(Noyau n, BarreEcran b) : base(n, b, true, 20)
    {
        V.Contenu.Children.Add(_g); Remplir();
        Plateau.Change += Maj; Closed += (_, _) => Plateau.Change -= Maj;
    }
    void Maj() { if (_attend) return; _attend = true; Dispatcher.BeginInvoke(async () => { await Task.Delay(250); _attend = false; if (Ferme) return; Remplir(); Recaler(); }); }
    void Remplir()
    {
        var l = Plateau.Toutes(); _g.Children.Clear(); _g.Columns = Math.Clamp(l.Count, 1, 5);
        foreach (var i in l)
        {
            // taille d'origine quand elle est petite : agrandir une icone de 16 px la rend floue
            double t = i.Image is BitmapSource s && s.PixelWidth / B.E.Echelle < 20 ? s.PixelWidth / B.E.Echelle : 20;
            var m = new Image { Source = i.Image, Width = t, Height = t, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var c = new Touche(m, 11) { Width = 44, Height = 44 }; c.Clic += () => Plateau.Gauche(i); c.ClicDroit += () => Plateau.Droite(i); c.ClicMilieu += () => Plateau.Milieu(i);
            if (i.Texte.Length > 0) { var x = Theme.Texte(i.Texte, 13); x.FontFamily = Theme.Police; c.ToolTip = new ToolTip { Style = Bulle, Content = x }; ToolTipService.SetInitialShowDelay(c, 250); }
            _g.Children.Add(c);
        }
        if (l.Count == 0) { var v = Theme.Icone("haut"); v.Stroke = Theme.Doux; _g.Children.Add(new Border { Width = 44, Height = 44, Child = v }); }
    }
}
