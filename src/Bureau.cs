using System.IO;
using System.Runtime.InteropServices;

namespace Barre;

/// <summary>
/// Garde les icônes du bureau à leur place : Windows les déplace quand la zone libre de l'écran change.
/// « avant » = positions voulues par l'utilisateur ; « pendant » = positions une fois la barre installée.
/// Un écart entre « pendant » et maintenant est donc un rangement fait par l'utilisateur, à conserver.
/// </summary>
static class Bureau
{
    [StructLayout(LayoutKind.Sequential)] public struct PT { public int X, Y; }
    [ComImport, Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")] class ShellWindows { }
    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface IShellWindows { void a(); void b(); void c(); void d(); void e(); void f(); void g(); void h(); [return: MarshalAs(UnmanagedType.IDispatch)] object FindWindowSW([In] ref object a, [In] ref object b, int c, out int h, int o); }
    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IServices { void QueryService(ref Guid s, ref Guid r, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellBrowser { void a(); void b(); void c(); void d(); void e(); void f(); void g(); void h(); void i(); void j(); void k(); void l(); void QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object v); }
    [ComImport, Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFolderView
    {
        void a(); void b(); void GetFolder(ref Guid r, [MarshalAs(UnmanagedType.IUnknown)] out object o); void Item(int i, out IntPtr p); void ItemCount(uint f, out int n);
        void c(); void d(); void e(); void GetItemPosition(IntPtr p, out PT pt); void f(); void g(); void h(); void i();
        void SelectAndPositionItems(uint n, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] p, [MarshalAs(UnmanagedType.LPArray)] PT[] pt, uint fl);
    }
    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem { void a(); void b(); void GetDisplayName(uint s, [MarshalAs(UnmanagedType.LPWStr)] out string n); }
    [DllImport("shell32.dll", PreserveSig = false)]
    static extern void SHCreateItemWithParent(IntPtr a, [MarshalAs(UnmanagedType.IUnknown)] object f, IntPtr p, ref Guid r, [MarshalAs(UnmanagedType.IUnknown)] out object o);

    static Dictionary<string, PT> Lire(Dictionary<string, PT> mettre = null)
    {
        var sw = (IShellWindows)new ShellWindows(); object z = 0, vide = null;
        var d = sw.FindWindowSW(ref z, ref vide, 8, out _, 1);
        var sid = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"); var iid = typeof(IShellBrowser).GUID;
        ((IServices)d).QueryService(ref sid, ref iid, out var b); ((IShellBrowser)b).QueryActiveShellView(out var o);
        var v = (IFolderView)o; var g = new Guid("000214E6-0000-0000-C000-000000000046"); v.GetFolder(ref g, out var dossier); v.ItemCount(2, out var n);
        var r = new Dictionary<string, PT>();
        for (int i = 0; i < n; i++)
        {
            v.Item(i, out var p);
            try
            {
                v.GetItemPosition(p, out var t); var ii = typeof(IShellItem).GUID;
                SHCreateItemWithParent(IntPtr.Zero, dossier, p, ref ii, out var it); ((IShellItem)it).GetDisplayName(0x80028000, out var nom);
                if (mettre != null && mettre.TryGetValue(nom, out var w) && (w.X != t.X || w.Y != t.Y)) v.SelectAndPositionItems(1, [p], [w], 0x80);
                r[nom] = t;
            }
            finally { Marshal.FreeCoTaskMem(p); }
        }
        return r;
    }

    public static List<(string cle, string nom, PT p)> Tout() => Lire().Select(k => (k.Key, Nom(k.Key), k.Value)).ToList();
    static string Nom(string c) { if (!c.StartsWith("::")) return System.IO.Path.GetFileNameWithoutExtension(c); return c.ToUpperInvariant() switch { var x when x.Contains("645FF040") => "Corbeille", var x when x.Contains("20D04FE0") => "Ce PC", var x when x.Contains("59031A47") => Environment.UserName, var x when x.Contains("F02C1A0D") => "Réseau", var x when x.Contains("5399E694") || x.Contains("21EC2020") => "Panneau de configuration", _ => "Windows" }; }
    public static void Mettre(Dictionary<string, PT> d) => Lire(d);

    static string Avant => Dossier.Fichier("bureau-avant.txt");
    static string Pendant => Dossier.Fichier("bureau-pendant.txt");
    static string Ecrans() => string.Join(" ; ", Ecran.Tous().Select(e => e.Zone.ToString()).Order());
    static void Ecrire(string f, Dictionary<string, PT> d) => File.WriteAllLines(f, d.Select(k => $"{k.Value.X}\t{k.Value.Y}\t{k.Key}").Prepend(Ecrans()));
    static Dictionary<string, PT> Relire(string f)
    {
        if (!File.Exists(f)) return null;
        var l = File.ReadAllLines(f); if (l.Length == 0 || l[0] != Ecrans()) return null; // autre disposition d'ecrans
        return l.Skip(1).Select(x => x.Split('\t', 3)).Where(c => c.Length == 3).ToDictionary(c => c[2], c => new PT { X = int.Parse(c[0]), Y = int.Parse(c[1]) });
    }
    static void Essayer(Action a) { try { a(); } catch (Exception e) { Dossier.Journal("icones du bureau : " + e.Message); } }

    /// <summary>À appeler avant de toucher à la zone libre.</summary>
    public static void Memoriser(bool premier) => Essayer(() =>
    {
        var avant = Relire(Avant);
        if (avant == null) { Ecrire(Avant, Lire()); File.Delete(Pendant); return; }
        if (!premier && Relire(Pendant) is { } pendant)
        {
            foreach (var (k, p) in Lire()) if (!pendant.TryGetValue(k, out var q) || q.X != p.X || q.Y != p.Y) avant[k] = p;
            Ecrire(Avant, avant);
        }
        File.Delete(Pendant);
    });
    /// <summary>À appeler quand la zone libre est stable.</summary>
    public static void Remettre() => Essayer(() => { if (Relire(Avant) is { } a) Lire(a); });
    public static void Noter() => Essayer(() => Ecrire(Pendant, Lire()));
    public static void Oublier() => Essayer(() => { File.Delete(Avant); File.Delete(Pendant); });
    /// <summary>Fin de l'app : Windows bouge les icônes un peu après le retour de sa barre, d'où les passages successifs.</summary>
    public static void RemettreApresRetour() { foreach (var ms in new[] { 500, 700, 800 }) { Thread.Sleep(ms); Remettre(); } Oublier(); }
}
