using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Barre;

/// <summary>Une ligne du menu complet de Windows, lue pour être redessinée.</summary>
class LigneMenu { public string Texte = "", Cle, Verbe; public bool Trait, Defaut, Gris, Coche; public BitmapSource Image; public int Id, Place; public IntPtr Sous; }

/// <summary>Menu complet d'un élément (« Plus d'options ») : Windows et les logiciels le remplissent, on le dessine.</summary>
static partial class Coquille
{
    [ComImport, Guid("bcfce0a0-ec17-11d0-8d10-00a0c90f2719"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IContextMenu3 { void a(); void b(); void c(); [PreserveSig] int HandleMenuMsg(uint m, IntPtr w, IntPtr l); [PreserveSig] int HandleMenuMsg2(uint m, IntPtr w, IntPtr l, out IntPtr r); }
    [StructLayout(LayoutKind.Sequential)] struct MII { public int cb; public uint mask, type, state; public int id; public IntPtr sous, coche, vide, data, texte; public int n; public IntPtr image; }
    [StructLayout(LayoutKind.Sequential)] struct MESURE { public uint ctl, id; public int item, w, h; public IntPtr data; }
    [StructLayout(LayoutKind.Sequential)] struct DESSIN { public uint ctl, id; public int item; public uint action, etat; public IntPtr h, dc; public Natif.RECT r; public IntPtr data; }
    [StructLayout(LayoutKind.Sequential)] struct BM { public int type, w, h, pas; public short plans, bpp; public IntPtr bits; }
    [StructLayout(LayoutKind.Sequential)] struct BI { public int size, w, h; public short planes, bpp; public int comp, img, xp, yp, used, imp, pal; }
    [DllImport("user32.dll")] static extern int GetMenuItemCount(IntPtr m);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMenuItemInfoW(IntPtr m, int i, bool pos, ref MII x);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern int GetObjectW(IntPtr h, int n, out BM b);
    [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr bmp, int s, int n, byte[] bits, ref BI bi, int u);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr h);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BI bi, int u, out IntPtr bits, IntPtr s, int o);

    /* un fil a part, toujours pret : les extensions des logiciels y vivent et ne bloquent jamais la fenetre */
    static Dispatcher _fil; static HwndSource _porte0; static readonly object _verrou = new();
    static Dispatcher Fil()
    {
        lock (_verrou)
        {
            if (_fil != null) return _fil; var pret = new ManualResetEventSlim();
            var t = new Thread(() =>
            {
                _fil = Dispatcher.CurrentDispatcher; _porte0 = new HwndSource(new HwndSourceParameters("Barre.menus") { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80, Width = 1, Height = 1 });
                _fil.UnhandledException += (_, e) => { Dossier.Journal("menu complet : " + e.Exception.Message); e.Handled = true; }; pret.Set(); Dispatcher.Run();
            }) { IsBackground = true, Name = "menus" }; t.SetApartmentState(ApartmentState.STA); t.Start(); pret.Wait(); return _fil;
        }
    }

    public sealed class Session
    {
        IContextMenu _cm; IContextMenu2 _2; IContextMenu3 _3; IntPtr _menu; readonly List<IntPtr> _ids = []; bool _fini; readonly string _dossier;
        Session(string d) => _dossier = d;
        /// <summary>Prépare le menu ; null si Windows n'en donne pas.</summary>
        public static async Task<(Session s, List<LigneMenu> l)> Ouvrir(List<string> l, bool etendu)
        {
            var s = new Session(Path.IsPathRooted(l[0]) ? Path.GetDirectoryName(l[0]) : null);
            var r = await Fil().InvokeAsync(() =>
            {
                foreach (var p in l) if (SHParseDisplayName(p, IntPtr.Zero, out var id, 0, IntPtr.Zero) == 0) s._ids.Add(id);
                if (s._ids.Count == 0 || SHCreateShellItemArrayFromIDLists((uint)s._ids.Count, s._ids.ToArray(), out var a) != 0) return null; Guid ui = new("3981e225-f559-11d3-8e3a-00c04f6837d5"), iid = typeof(IContextMenu).GUID;
                if (a.BindToHandler(IntPtr.Zero, ref ui, ref iid, out var o) != 0) return null;
                s._cm = (IContextMenu)o; s._2 = o as IContextMenu2; s._3 = o as IContextMenu3; s._menu = CreatePopupMenu(); s._cm.QueryContextMenu(s._menu, 0, 1, 0x7FFF, 0x10u | (etendu ? 0x100u : 0)); return s.Lire(s._menu, 0);
            });
            if (r is not { Count: > 0 }) { s.Fermer(); return (null, null); } return (s, r);
        }
        public async Task<List<LigneMenu>> SousMenu(LigneMenu m)
        {
            var l = await Fil().InvokeAsync(() => _fini ? [] : Lire(m.Sous, m.Place)); if (m.Verbe?.StartsWith("sevenzip") == true) return l;
            for (int i = 0; i < 4; i++) { await Task.Delay(70); var n = await Fil().InvokeAsync(() => _fini ? [] : Lire(m.Sous, m.Place)); if (i > 0 && n.Count == l.Count && l.Count > 2) return n; l = n; } return l; // certains sous-menus se remplissent petit a petit
        }
        IntPtr Message(uint m, IntPtr w, IntPtr l) { try { if (_3 != null) { _3.HandleMenuMsg2(m, w, l, out var r); return r; } _2?.HandleMenuMsg(m, w, l); } catch (Exception e) { Dossier.Journal("extension de menu : " + e.Message); } return IntPtr.Zero; }
        List<LigneMenu> Lire(IntPtr menu, int place)
        {
            Message(0x117, menu, place); var r = new List<LigneMenu>(); int n = GetMenuItemCount(menu);
            for (int i = 0; i < n; i++)
            {
                var t = Marshal.AllocHGlobal(2048);
                try
                {
                    Marshal.WriteInt16(t, 0); var x = new MII { cb = Marshal.SizeOf<MII>(), mask = 0x1E7, texte = t, n = 1000 }; if (!GetMenuItemInfoW(menu, i, true, ref x)) continue;
                    if ((x.type & 0x800) != 0) { if (r.Count > 0 && !r[^1].Trait) r.Add(new LigneMenu { Trait = true }); continue; }
                    var m = new LigneMenu { Id = x.id, Place = i, Sous = x.sous, Gris = (x.state & 3) != 0, Coche = (x.state & 8) != 0, Defaut = (x.state & 0x1000) != 0 };
                    var s = ((x.type & 0x100) != 0 && x.n == 0 ? "" : Marshal.PtrToStringUni(t)) ?? ""; var c = s.Split('\t'); m.Texte = c[0].Replace("&&", "\u0001").Replace("&", "").Replace('\u0001', '&').Trim(); if (c.Length > 1) m.Cle = c[1]; m.Verbe = Verbe(x.id);
                    if ((x.type & 0x100) != 0) m.Image = Peindre(menu, x, out var dessine); else m.Image = Bitmap(x.image); // ligne dessinee par le logiciel lui-meme
                    if (m.Texte == "" && m.Image == null) continue; r.Add(m);
                }
                catch (Exception e) { Dossier.Journal("ligne de menu : " + e.Message); }
                finally { Marshal.FreeHGlobal(t); }
            }
            while (r.Count > 0 && r[^1].Trait) r.RemoveAt(r.Count - 1); return r;
        }
        string Verbe(int id)
        {
            if (id < 1 || id > 0x7FFF) return null; var b = Marshal.AllocHGlobal(1024);
            try { Marshal.WriteInt32(b, 0); if (_cm.GetCommandString(id - 1, 4, IntPtr.Zero, b, 500) == 0 && Marshal.PtrToStringUni(b) is { Length: > 0 } w) return w.ToLowerInvariant(); return null; } catch { return null; } finally { Marshal.FreeHGlobal(b); }
        }
        static BitmapSource Bitmap(IntPtr h)
        {
            if (h.ToInt64() is <= 11 and >= -1 || GetObjectW(h, Marshal.SizeOf<BM>(), out var b) == 0 || b.w <= 0) return null; int w = b.w, hh = Math.Abs(b.h); var px = new byte[w * hh * 4]; var bi = new BI { size = 40, w = w, h = -hh, planes = 1, bpp = 32 };
            var dc = GetDC(IntPtr.Zero); int n = GetDIBits(dc, h, 0, hh, px, ref bi, 0); ReleaseDC(IntPtr.Zero, dc); return n == 0 ? null : Image(px, w, hh);
        }
        static BitmapSource Image(byte[] px, int w, int h)
        {
            bool opaque = true; for (int i = 3; i < px.Length && opaque; i += 4) opaque = px[i] == 0; // ancien format sans transparence : le coin donne la couleur du fond
            if (opaque) { int f = BitConverter.ToInt32(px, 0) & 0xFFFFFF; for (int i = 0; i < px.Length; i += 4) if ((BitConverter.ToInt32(px, i) & 0xFFFFFF) == f) px[i] = px[i + 1] = px[i + 2] = 0; else px[i + 3] = 255; }
            long lum = 0, al = 0, sat = 0; for (int i = 0; i < px.Length; i += 4) { int hi = Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])), lo = Math.Min(px[i], Math.Min(px[i + 1], px[i + 2])); lum += hi; sat += hi - lo; al += px[i + 3]; }
            if (al > 0 && lum < al * .35 && sat < al * .08) for (int i = 0; i < px.Length; i += 4) for (int c = 0; c < 3; c++) px[i + c] = (byte)Math.Max(0, px[i + 3] - px[i + c]); // logo noir : illisible sur fond sombre
            for (int i = 0; i < px.Length; i += 4) for (int c = 0; c < 3; c++) if (px[i + c] > px[i + 3]) px[i + c] = px[i + 3]; var s = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4); s.Freeze(); return s;
        }
        BitmapSource Peindre(IntPtr menu, MII x, out bool ok)
        {
            ok = false; var p = Marshal.AllocHGlobal(128); var dc = CreateCompatibleDC(IntPtr.Zero); IntPtr bmp = IntPtr.Zero;
            try
            {
                Marshal.StructureToPtr(new MESURE { ctl = 1, item = x.id, data = x.data }, p, false); Message(0x2C, IntPtr.Zero, p); var m = Marshal.PtrToStructure<MESURE>(p); if (m.w <= 0 || m.h <= 0 || m.w > 600 || m.h > 80) return null;
                var bi = new BI { size = 40, w = m.w, h = -m.h, planes = 1, bpp = 32 }; bmp = CreateDIBSection(dc, ref bi, 0, out var bits, IntPtr.Zero, 0); var a = SelectObject(dc, bmp);
                Marshal.StructureToPtr(new DESSIN { ctl = 1, item = x.id, action = 1, h = menu, dc = dc, r = new Natif.RECT { R = m.w, B = m.h }, data = x.data }, p, false); Message(0x2B, IntPtr.Zero, p); SelectObject(dc, a); var px = new byte[m.w * m.h * 4]; Marshal.Copy(bits, px, 0, px.Length); ok = true; return Image(px, m.w, m.h);
            }
            finally { Marshal.FreeHGlobal(p); if (bmp != IntPtr.Zero) DeleteObject(bmp); DeleteDC(dc); }
        }
        /// <summary>Lance la commande ; les fenêtres qu'elle ouvre passent devant.</summary>
        public Task Lancer(LigneMenu m) => Fil().InvokeAsync(() => { Natif.PremierPlan(_porte0.Handle); var d = _dossier == null ? IntPtr.Zero : Marshal.StringToHGlobalAnsi(_dossier); var c = new CMI { cb = Marshal.SizeOf<CMI>(), mask = 0x100000, h = _porte0.Handle, verbe = m.Id - 1, dir = d, show = 1 }; int r = _cm.InvokeCommand(ref c); if (r < 0) Dossier.Journal($"menu : {m.Verbe ?? m.Texte} a rendu {r:X}"); Liberer(); }).Task;
        public void Fermer() => Fil().BeginInvoke(Liberer);
        void Liberer() { if (_fini) return; _fini = true; if (_menu != IntPtr.Zero) DestroyMenu(_menu); foreach (var i in _ids) Marshal.FreeCoTaskMem(i); if (_cm != null) Marshal.ReleaseComObject(_cm); _cm = null; _2 = null; _3 = null; }
    }
}

/// <summary>Affiche le menu complet d'un ou plusieurs éléments dans le thème.</summary>
static class MenuComplet
{
    public class Reprises { public Dictionary<string, Action> Verbes = []; public Action<MenuF> Debut; public Action Fini; }
    static int _tour;
    static string Icone(LigneMenu m, bool dossier)
    {
        switch (m.Verbe) { case "open": return dossier ? "dossier" : "fenetre"; case "opennewwindow" or "opennewprocess" or "opennewtab": return "onglet"; case "cut": return "couper"; case "copy": return "copier"; case "paste" or "pastelink": return "coller"; case "delete": return "poubelle"; case "rename": return "crayon"; case "properties": return "info"; case "link": return "lien"; case "copyaspath": return "lien"; case "runas" or "runasuser": return "cadenas"; case "openas": return "autre"; case "edit": return "crayon"; case "print": return "doc"; case "pintohome" or "pintohomefile" or "unpinfromhome" or "pintostartscreen" or "taskbarpin" or "taskbarunpin" or "startpin" or "startunpin": return "epingle"; case "empty": return "poubelle"; case "setdesktopwallpaper": return "image"; case "rotate90" or "rotate270": return "redemarrer"; case "find": return "loupe"; case "extract": return "archive"; }
        var t = m.Texte.ToLowerInvariant(); (string, string)[] mots = [("favoris", "epingle"), ("7-zip", "archive"), ("archive", "archive"), ("épingler", "epingle"), ("accorder", "cadenas"), ("partager", "lien"), ("versions pr", "retour"), ("bibliothèque", "liste"), ("envoyer vers", "droite"), ("ouvrir avec", "autre"), ("terminal", "terminal"), ("powershell", "terminal"), ("invite", "terminal"), ("compresser", "archive"), ("extraire", "archive"), ("raccourci", "lien"), ("emplacement", "dossier"), ("chemin", "lien"), ("lire", "lecture"), ("imprimer", "doc"), ("modifier", "crayon"), ("arrière-plan", "image"), ("pivoter", "redemarrer"), ("formater", "disque"), ("éjecter", "haut"), ("nouveau", "plus"), ("compatibilité", "reglages"), ("caster", "bureau"), ("monter", "disque"), ("installer", "telecharger"), ("désinstaller", "poubelle"), ("antivirus", "cadenas")];
        foreach (var (a, b) in mots) if (t.Contains(a)) return b; return null;
    }
    /// <summary>Menu rempli par Windows ; si Windows tarde trop ou échoue, le menu court prend le relais.</summary>
    public static async void Ouvrir(Point pt, List<string> l, Reprises r, Action secours)
    {
        int tour = ++_tour; MenuF.Actuel?.Fermer();
        try
        {
            var t = Coquille.Session.Ouvrir(l, (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) != 0); if (await Task.WhenAny(t, Task.Delay(4000)) != t) { Dossier.Journal("menu complet trop lent : " + l[0]); _ = t.ContinueWith(x => { if (x.Status == TaskStatus.RanToCompletion) x.Result.s?.Fermer(); }); if (tour == _tour) secours(); return; }
            var (s, li) = await t; if (s == null) { if (tour == _tour) secours(); return; } if (tour != _tour) { s.Fermer(); return; }
            var m = new MenuF(); bool lance = false; m.Parti += () => { m.Dispatcher.BeginInvoke(() => { if (!lance) s.Fermer(); r.Fini?.Invoke(); }, DispatcherPriority.Background); }; Remplir(m, s, li, r, Directory.Exists(l[0]), true, () => lance = true); m.Ouvrir(pt);
        }
        catch (Exception e) { Dossier.Journal("menu complet : " + e.Message); if (tour == _tour) secours(); }
    }
    static void Remplir(MenuF m, Coquille.Session s, List<LigneMenu> l, Reprises r, bool dossier, bool tete, Action lance)
    {
        var rouge = Theme.B(255, 0xFF, 0x7B, 0x8C); int n = 0; m.Serre = l.Count > 14;
        foreach (var x in l)
        {
            if (x.Trait) { m.Ligne(); continue; } var ic = Icone(x, dossier); var img = ic == null || x.Image is { PixelWidth: > 40 } ? x.Image : null; var y = x;
            if (x.Sous != IntPtr.Zero) m.Sous(x.Texte, ic, img, async sm => Remplir(sm, s, await s.SousMenu(y), r, dossier, false, lance), !x.Gris);
            else m.Ajouter(x.Texte, x.Coche ? "coche" : ic, () => { if (y.Verbe != null && r.Verbes.TryGetValue(y.Verbe, out var a)) { a(); return; } lance(); _ = s.Lancer(y); }, x.Cle, !x.Gris, x.Verbe is "delete" or "empty" ? rouge : null, x.Coche ? null : img, x.Defaut);
            if (tete && n++ == 0) r.Debut?.Invoke(m);
        }
    }
    /// <summary>Charge les extensions une première fois, pour que le premier clic droit soit immédiat.</summary>
    public static async void Chauffer() { try { var (s, _) = await Coquille.Session.Ouvrir([Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)], false); s?.Fermer(); } catch { } }
}
