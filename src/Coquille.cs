using System.Collections.Concurrent;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Barre;

/// <summary>Actions sur les fichiers, faites par le moteur de Windows (corbeille, conflits, droits administrateur).</summary>
static partial class Coquille
{
    /* definitions */
    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IShellItem { }
    [ComImport, Guid("3ad05575-8857-4850-9277-11b85bdb8e09")] class FileOperation { }
    [ComImport, Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOperation
    {
        void Advise([MarshalAs(UnmanagedType.Interface)] ISuivi s, out uint c); void Unadvise(uint c);
        void SetOperationFlags(uint f);
        void SetProgressMessage(); void SetProgressDialog(); void SetProperties();
        void SetOwnerWindow(IntPtr h);
        void ApplyPropertiesToItem(); void ApplyPropertiesToItems();
        void RenameItem(IShellItem i, [MarshalAs(UnmanagedType.LPWStr)] string nom, IntPtr s);
        void RenameItems();
        void MoveItem(IShellItem i, IShellItem dossier, [MarshalAs(UnmanagedType.LPWStr)] string nom, IntPtr s);
        void MoveItems();
        void CopyItem(IShellItem i, IShellItem dossier, [MarshalAs(UnmanagedType.LPWStr)] string nom, IntPtr s);
        void CopyItems();
        void DeleteItem(IShellItem i, IntPtr s);
        void DeleteItems(); void NewItem();
        [PreserveSig] int PerformOperations();
        void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool a);
    }
    [ComImport, Guid("b63ea76d-1f85-456f-a19c-48159efa858b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemArray { [PreserveSig] int BindToHandler(IntPtr bc, ref Guid bhid, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object o); }
    [ComImport, Guid("000214e4-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IContextMenu
    {
        [PreserveSig] int QueryContextMenu(IntPtr menu, uint i, uint min, uint max, uint f);
        [PreserveSig] int InvokeCommand(ref CMI c);
        [PreserveSig] int GetCommandString(IntPtr id, uint t, IntPtr r, IntPtr s, uint n);
    }
    [ComImport, Guid("000214f4-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IContextMenu2 { void a(); void b(); void c(); [PreserveSig] int HandleMenuMsg(uint m, IntPtr w, IntPtr l); }
    [StructLayout(LayoutKind.Sequential)] struct CMI { public int cb; public uint mask; public IntPtr h, verbe, param, dir; public int show; public uint cle; public IntPtr icone; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEINFO { public IntPtr icone; public int i; public uint at; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string nom; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct OPENASINFO { public string fichier, classe; public int f; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string n, IntPtr bc, ref Guid iid, out IShellItem o);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHParseDisplayName(string n, IntPtr bc, out IntPtr pidl, uint a, IntPtr b);
    [DllImport("shell32.dll")] static extern int SHCreateShellItemArrayFromIDLists(uint n, IntPtr[] p, out IShellItemArray a);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfoW(string p, uint a, ref SHFILEINFO i, int cb, uint f);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHOpenWithDialog(IntPtr h, ref OPENASINFO i);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBinW(IntPtr h, string r, uint f);
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] public static extern int StrCmpLogicalW(string a, string b);
    [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr m);
    [DllImport("user32.dll")] static extern int TrackPopupMenuEx(IntPtr m, uint f, int x, int y, IntPtr h, IntPtr p);
    [DllImport("uxtheme.dll", EntryPoint = "#135")] static extern int ModeApp(int m);
    [DllImport("uxtheme.dll", EntryPoint = "#136")] static extern void ViderMenus();

    public static void MenusSombres() { try { ModeApp(2); ViderMenus(); } catch { } }

    /* noms */
    static readonly ConcurrentDictionary<string, string> _types = new();
    public static string NomAffiche(string p) { var i = new SHFILEINFO(); return SHGetFileInfoW(p, 0, ref i, Marshal.SizeOf<SHFILEINFO>(), 0x200) != IntPtr.Zero && i.nom is { Length: > 0 } ? i.nom : Path.GetFileName(p.TrimEnd('\\')); }
    public static string TypeNom(string ext, bool dossier) => dossier ? "Dossier" : _types.GetOrAdd(ext, e => { var i = new SHFILEINFO(); SHGetFileInfoW("x" + e, 0x80, ref i, Marshal.SizeOf<SHFILEINFO>(), 0x410); return i.type ?? ""; });
    public static string Poids(long o)
    {
        if (o < 0) return ""; if (o < 1024) return o + " o";
        double v = o; string[] u = ["o", "Ko", "Mo", "Go", "To"]; int i = 0; while (v >= 1000 && i < 4) { v /= 1024; i++; }
        return v.ToString(v < 10 ? "0.#" : "0") + " " + u[i];
    }

    /* travail en arriere-plan sur un fil accepte par les composants de Windows */
    public static Task<T> Sta<T>(Func<T> f)
    {
        var r = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var t = new Thread(() => { try { r.SetResult(f()); } catch (Exception e) { r.SetException(e); } }) { IsBackground = true, Name = "coquille" };
        t.SetApartmentState(ApartmentState.STA); t.Start(); return r.Task;
    }
    static IShellItem Item(string p) { var iid = typeof(IShellItem).GUID; SHCreateItemFromParsingName(p, IntPtr.Zero, ref iid, out var o); return o; }

    const uint Base = 0x40 | 0x200 | 0x40000 | 0x20000000; // annulable, crée les dossiers, demande les droits si besoin
    [ComImport, Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISuivi
    {
        [PreserveSig] int StartOperations(); [PreserveSig] int FinishOperations(int r);
        [PreserveSig] int PreRename(uint f, IntPtr i, IntPtr n); [PreserveSig] int PostRename(uint f, IntPtr i, IntPtr n, int r, IntPtr c);
        [PreserveSig] int PreMove(uint f, IntPtr i, IntPtr d, IntPtr n); [PreserveSig] int PostMove(uint f, IntPtr i, IntPtr d, IntPtr n, int r, IntPtr c);
        [PreserveSig] int PreCopy(uint f, IntPtr i, IntPtr d, IntPtr n); [PreserveSig] int PostCopy(uint f, IntPtr i, IntPtr d, IntPtr n, int r, IntPtr c);
        [PreserveSig] int PreDelete(uint f, IntPtr i); [PreserveSig] int PostDelete(uint f, IntPtr i, int r, IntPtr c);
        [PreserveSig] int PreNew(uint f, IntPtr d, IntPtr n); [PreserveSig] int PostNew(uint f, IntPtr d, IntPtr n, IntPtr t, uint a, int r, IntPtr c);
        [PreserveSig] int Progress(uint total, uint fait); [PreserveSig] int Reset(); [PreserveSig] int Pause(); [PreserveSig] int Resume();
    }
    [DllImport("shell32.dll", PreserveSig = false)] static extern void SHGetNameFromIDList(IntPtr p, uint f, [MarshalAs(UnmanagedType.LPWStr)] out string n);
    [DllImport("shell32.dll")] static extern int SHGetIDListFromObject(IntPtr o, out IntPtr p);
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    class Suivi : ISuivi
    {
        public Action<double, string> Dire; public Func<bool> Stop; string _n; double _v; const int Arret = unchecked((int)0x80270000); // annule par l'utilisateur
        int Voir(IntPtr i) { try { if (SHGetIDListFromObject(i, out var p) == 0) { SHGetNameFromIDList(p, 0, out _n); Marshal.FreeCoTaskMem(p); Dire(_v, _n); } } catch { } return Stop() ? Arret : 0; }
        public int StartOperations() => 0; public int FinishOperations(int r) => 0; public int PreRename(uint f, IntPtr i, IntPtr n) => 0; public int PostRename(uint f, IntPtr i, IntPtr n, int r, IntPtr c) => 0;
        public int PreMove(uint f, IntPtr i, IntPtr d, IntPtr n) => Voir(i); public int PostMove(uint f, IntPtr i, IntPtr d, IntPtr n, int r, IntPtr c) => 0; public int PreCopy(uint f, IntPtr i, IntPtr d, IntPtr n) => Voir(i); public int PostCopy(uint f, IntPtr i, IntPtr d, IntPtr n, int r, IntPtr c) => 0;
        public int PreDelete(uint f, IntPtr i) => Voir(i); public int PostDelete(uint f, IntPtr i, int r, IntPtr c) => 0; public int PreNew(uint f, IntPtr d, IntPtr n) => 0; public int PostNew(uint f, IntPtr d, IntPtr n, IntPtr t, uint a, int r, IntPtr c) => 0;
        public int Progress(uint total, uint fait) { _v = total == 0 ? 0 : fait / (double)total; Dire(_v, _n); return Stop() ? Arret : 0; } public int Reset() => 0; public int Pause() => 0; public int Resume() => 0;
    }
    /// <summary>Avec notre fenêtre d'avancement à la place de celle de Windows ; elle n'apparaît que si c'est long.</summary>
    static async Task<bool> Suivre(string titre, IntPtr h, uint f, Action<IFileOperation> prep)
    {
        if (!Atelier.Est("copie")) return await Operer(h, f, prep); var d = System.Windows.Threading.Dispatcher.CurrentDispatcher; Avance a = null; bool fini = false, stop = false; double v = 0; string nom = null; var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        t.Tick += (_, _) => { if (fini) return; if (a == null) { a = new Avance(titre); a.Dire(v, nom); a.Montrer(); t.Interval = TimeSpan.FromMilliseconds(80); } else { a.Dire(v, nom); if (a.Stop) stop = true; } }; t.Start();
        try { return await Operer(h, f | 0x4, op => { op.Advise(new Suivi { Dire = (x, n) => { v = x; nom = n; }, Stop = () => stop }, out _); prep(op); }); }
        finally { fini = true; t.Stop(); a?.Fermer(); }
    }
    static Task<bool> Operer(IntPtr h, uint f, Action<IFileOperation> prep) => Sta(() =>
    {
        var op = (IFileOperation)new FileOperation();
        try
        {
            op.SetOperationFlags(f); op.SetOwnerWindow(h); prep(op);
            int r = op.PerformOperations(); op.GetAnyOperationsAborted(out var stop);
            if (r < 0 && (uint)r != 0x800704C7 && (uint)r != 0x80270000) throw new IOException(Marshal.GetExceptionForHR(r)?.Message ?? "Échec", r);
            return r >= 0 && !stop;
        }
        finally { Marshal.FinalReleaseComObject(op); }
    });

    /* annulation */
    static readonly Stack<Func<IntPtr, Task>> _annuler = new();
    static void Noter(Func<IntPtr, Task> f) { _annuler.Push(f); }
    public static async Task<bool> Annuler(IntPtr h) { if (_annuler.Count == 0) return false; await _annuler.Pop()(h); return true; }
    static bool Existe(string p) => File.Exists(p) || Directory.Exists(p);

    public static async Task<bool> Supprimer(IntPtr h, List<string> l, bool definitif)
    {
        // 0x80000 : toujours la corbeille ; 0x4000 : Windows previent si un fichier ne peut pas y aller
        if (definitif && Atelier.Est("copie")) { if (await Question.Poser(l.Count == 1 ? $"Supprimer définitivement {Path.GetFileName(l[0])} ?" : $"Supprimer définitivement {l.Count} éléments ?", null, "Supprimer", "Annuler") != 0) return false; return await Suivre("Suppression", h, 0x40000 | 0x10, op => { foreach (var p in l) op.DeleteItem(Item(p), IntPtr.Zero); }); }
        bool ok = await Suivre("Suppression", h, definitif ? 0x40000u : Base | 0x80000 | 0x4000, op => { foreach (var p in l) op.DeleteItem(Item(p), IntPtr.Zero); });
        var partis = l.Where(p => !Existe(p)).ToList();
        if (!definitif && partis.Count > 0) Noter(_ => Sta(() => { Corbeille(partis, "undelete"); return true; }));
        return ok;
    }
    public static async Task<string> Renommer(IntPtr h, string p, string nom)
    {
        var but = Path.Combine(Path.GetDirectoryName(p), nom); if (but == p) return p;
        await Operer(h, Base, op => op.RenameItem(Item(p), nom, IntPtr.Zero));
        if (!Existe(but)) return p;
        Noter(x => Operer(x, Base, op => op.RenameItem(Item(but), Path.GetFileName(p), IntPtr.Zero)));
        return but;
    }
    /// <summary>Copie ou déplace ; renvoie les chemins créés.</summary>
    public static async Task<List<string>> Transferer(IntPtr h, List<string> l, string dossier, bool deplacer)
    {
        dossier = dossier.Length > 3 ? dossier.TrimEnd('\\') : dossier;
        l = l.Where(p => !(deplacer && Pareil(Path.GetDirectoryName(p), dossier)) && !Pareil(p, dossier)).ToList(); if (l.Count == 0) return [];
        bool meme = !deplacer && l.All(p => Pareil(Path.GetDirectoryName(p), dossier));
        var avant = meme ? Directory.EnumerateFileSystemEntries(dossier).ToHashSet(StringComparer.OrdinalIgnoreCase) : null;
        var buts = l.Select(p => (de: p, vers: Path.Combine(dossier, Path.GetFileName(p)))).Where(x => !Existe(x.vers)).ToList();
        uint plus = meme ? 8u : 0; var pris = meme ? [] : l.Where(p => Existe(Path.Combine(dossier, Path.GetFileName(p)))).ToList();
        if (pris.Count > 0 && Atelier.Est("copie"))
        {
            var r = await Question.Poser(pris.Count == 1 ? $"{Path.GetFileName(pris[0])} existe déjà" : $"{pris.Count} éléments existent déjà", pris.Count == 1 ? null : string.Join(", ", pris.Take(6).Select(Path.GetFileName)) + (pris.Count > 6 ? "…" : ""), "Remplacer", "Garder les deux", "Ignorer");
            if (r < 0) return []; if (r == 2) { l = l.Except(pris).ToList(); if (l.Count == 0) return []; } plus |= r == 1 ? 8u : 0x10u;
        }
        await Suivre(deplacer ? "Déplacement" : "Copie", h, Base | plus, op => { var d = Item(dossier); foreach (var p in l) { if (deplacer) op.MoveItem(Item(p), d, null, IntPtr.Zero); else op.CopyItem(Item(p), d, null, IntPtr.Zero); } });
        if (meme) { var n = Directory.EnumerateFileSystemEntries(dossier).Where(p => !avant.Contains(p)).ToList(); if (n.Count > 0) Noter(x => Jeter(x, n)); return n; }
        var faits = buts.Where(x => Existe(x.vers) && (!deplacer || !Existe(x.de))).ToList();
        if (faits.Count > 0)
        {
            if (deplacer) Noter(x => Operer(x, Base, op => { foreach (var (de, vers) in faits) op.MoveItem(Item(vers), Item(Path.GetDirectoryName(de)), Path.GetFileName(de), IntPtr.Zero); }));
            else Noter(x => Jeter(x, faits.Select(f => f.vers).ToList()));
        }
        return l.Select(p => Path.Combine(dossier, Path.GetFileName(p))).ToList();
    }
    static Task Jeter(IntPtr h, List<string> l) => Operer(h, Base | 0x80000 | 0x4000, op => { foreach (var p in l.Where(Existe)) op.DeleteItem(Item(p), IntPtr.Zero); });
    public static bool Pareil(string a, string b) => string.Equals(a?.TrimEnd('\\'), b?.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    public static string Libre(string dossier, string nom, string ext = "")
    {
        var p = Path.Combine(dossier, nom + ext); for (int i = 2; Existe(p); i++) p = Path.Combine(dossier, $"{nom} ({i}){ext}"); return p;
    }
    public static string Creer(string dossier, bool doc)
    {
        var p = doc ? Libre(dossier, "Nouveau document texte", ".txt") : Libre(dossier, "Nouveau dossier");
        if (doc) using (File.Open(p, FileMode.CreateNew)) { } else Directory.CreateDirectory(p);
        Noter(x => Jeter(x, [p])); return p;
    }

    /* presse-papiers */
    public static void Copier(List<string> l, bool couper)
    {
        var d = new DataObject(); var s = new StringCollection(); s.AddRange(l.ToArray()); d.SetFileDropList(s);
        d.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes(couper ? 2 : 5))); Clipboard.SetDataObject(d, true);
    }
    public static (List<string> l, bool couper) Presse()
    {
        try
        {
            if (!Clipboard.ContainsFileDropList()) return ([], false);
            var l = Clipboard.GetFileDropList().Cast<string>().ToList(); var b = new byte[4];
            bool c = Clipboard.GetData("Preferred DropEffect") is MemoryStream m && m.Read(b, 0, 4) == 4 && (b[0] & 2) != 0 && (b[0] & 1) == 0;
            return (l, c);
        }
        catch { return ([], false); }
    }

    /* archives */
    public static Task<string> Compresser(List<string> l) => Task.Run(() =>
    {
        var d = Path.GetDirectoryName(l[0]); var but = Libre(d, l.Count == 1 ? (Directory.Exists(l[0]) ? Path.GetFileName(l[0]) : Path.GetFileNameWithoutExtension(l[0])) : Path.GetFileName(d.TrimEnd('\\')) is { Length: > 0 } n ? n : "Archive", ".zip");
        try
        {
            using var z = ZipFile.Open(but, ZipArchiveMode.Create);
            foreach (var p in l)
                if (Directory.Exists(p))
                {
                    var tout = Directory.EnumerateFiles(p, "*", SearchOption.AllDirectories).ToList();
                    foreach (var f in tout) z.CreateEntryFromFile(f, Path.GetRelativePath(d, f).Replace('\\', '/'));
                    foreach (var v in Directory.EnumerateDirectories(p, "*", SearchOption.AllDirectories).Append(p).Where(x => !Directory.EnumerateFileSystemEntries(x).Any())) z.CreateEntry(Path.GetRelativePath(d, v).Replace('\\', '/') + "/");
                }
                else z.CreateEntryFromFile(p, Path.GetFileName(p));
        }
        catch { try { File.Delete(but); } catch { } throw; }
        Noter(x => Jeter(x, [but])); return but;
    });
    public static Task<string> Extraire(string zip) => Task.Run(() =>
    {
        var but = Libre(Path.GetDirectoryName(zip), Path.GetFileNameWithoutExtension(zip)); ZipFile.ExtractToDirectory(zip, but); Noter(x => Jeter(x, [but])); return but;
    });

    /* ouvrir */
    public static void Ouvrir(IntPtr h, string p, string verbe = null)
    {
        if (Outils.Prendre(p, verbe)) return;
        try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(p) ?? "", Verb = verbe ?? "" }); }
        catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223) { }
        catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1155) { OuvrirAvec(h, p); }
    }
    public static void OuvrirAvec(IntPtr h, string p) { var i = new OPENASINFO { fichier = p, f = 5 }; SHOpenWithDialog(h, ref i); }
    /// <summary>Raccourci vers un dossier local, sans icône choisie à la main : on le dessine comme nos dossiers.</summary>
    public static bool LienDossier(string lnk)
    {
        try { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); var k = sh.CreateShortcut(lnk); string c = k.TargetPath, i = k.IconLocation; return !string.IsNullOrEmpty(c) && !c.StartsWith(@"\\") && (string.IsNullOrEmpty(i) || i.StartsWith(',')) && Directory.Exists(c); } catch { return false; }
    }
    public static string CibleDossier(string lnk)
    {
        try { dynamic w = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); string c = w.CreateShortcut(lnk).TargetPath; return Directory.Exists(c) ? c : null; } catch { return null; }
    }

    /* menu complet de Windows */
    static IContextMenu2 _cm2;
    /// <summary>À appeler depuis la fenêtre propriétaire pour que les sous-menus de Windows se dessinent.</summary>
    public static bool MessageMenu(int m, IntPtr w, IntPtr l) { if (_cm2 == null || m is not (0x117 or 0x2B or 0x2C)) return false; return _cm2.HandleMenuMsg((uint)m, w, l) == 0; }
    public static void Windows(IntPtr h, List<string> l, int x, int y, string verbe = null)
    {
        var ids = new List<IntPtr>(); IntPtr menu = IntPtr.Zero;
        try
        {
            foreach (var p in l) if (SHParseDisplayName(p, IntPtr.Zero, out var id, 0, IntPtr.Zero) == 0) ids.Add(id);
            if (ids.Count == 0 || SHCreateShellItemArrayFromIDLists((uint)ids.Count, ids.ToArray(), out var a) != 0) return;
            Guid ui = new("3981e225-f559-11d3-8e3a-00c04f6837d5"), iid = typeof(IContextMenu).GUID;
            if (a.BindToHandler(IntPtr.Zero, ref ui, ref iid, out var o) != 0) return;
            var cm = (IContextMenu)o; menu = CreatePopupMenu(); cm.QueryContextMenu(menu, 0, 1, 0x7FFF, 0);
            var c = new CMI { cb = Marshal.SizeOf<CMI>(), h = h, show = 1 }; IntPtr txt = IntPtr.Zero;
            if (verbe != null) c.verbe = txt = Marshal.StringToHGlobalAnsi(verbe);
            else
            {
                _cm2 = o as IContextMenu2; int r; try { r = TrackPopupMenuEx(menu, 0x100, x, y, h, IntPtr.Zero); } finally { _cm2 = null; }
                if (r <= 0) return; c.verbe = r - 1;
            }
            cm.InvokeCommand(ref c); if (txt != IntPtr.Zero) Marshal.FreeHGlobal(txt);
        }
        finally { if (menu != IntPtr.Zero) DestroyMenu(menu); foreach (var i in ids) Marshal.FreeCoTaskMem(i); }
    }

    /* corbeille */
    public static List<Elem> LireCorbeille()
    {
        dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); var f = sh.NameSpace(10); var l = new List<Elem>();
        foreach (dynamic i in f.Items())
        {
            string p = i.Path; bool d = Directory.Exists(p); long t = -1; DateTime quand = default;
            try { if (!d) t = new FileInfo(p).Length; } catch { }
            try { quand = (DateTime)i.ExtendedProperty("System.Recycle.DateDeleted"); quand = DateTime.SpecifyKind(quand, DateTimeKind.Utc).ToLocalTime(); } catch { }
            l.Add(new Elem { Nom = i.Name, Chemin = p, Dossier = d, Taille = t, Date = quand, Origine = f.GetDetailsOf(i, 1), Type = f.GetDetailsOf(i, 1) });
        }
        return l;
    }
    /// <summary>Restaure des éléments : par leur chemin dans la corbeille ou par leur ancien emplacement.</summary>
    public static void Corbeille(List<string> l, string verbe)
    {
        dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); var f = sh.NameSpace(10); var reste = new HashSet<string>(l, StringComparer.OrdinalIgnoreCase);
        var tous = new List<(dynamic i, DateTime d)>();
        foreach (dynamic i in f.Items()) { DateTime d = default; try { d = (DateTime)i.ExtendedProperty("System.Recycle.DateDeleted"); } catch { } tous.Add((i, d)); }
        foreach (var (i, _) in tous.OrderByDescending(x => x.d))
        {
            string p = i.Path, o = Path.Combine((string)f.GetDetailsOf(i, 1), (string)i.Name);
            // le nom affiche peut etre sans extension selon les reglages de Windows
            var cle = reste.Contains(p) ? p : reste.Contains(o) ? o : reste.FirstOrDefault(r => string.Equals(r, o + Path.GetExtension(p), StringComparison.OrdinalIgnoreCase));
            if (cle == null) continue; reste.Remove(cle); i.InvokeVerb(verbe); if (reste.Count == 0) break;
        }
        Thread.Sleep(400); // laisse Windows terminer avant de fermer le fil
    }
    public static async Task<bool> Vider(IntPtr h) { if (await Question.Poser("Vider la corbeille ?", null, "Vider", "Annuler") != 0 || Atelier.Isole) return false; await Sta(() => SHEmptyRecycleBinW(h, null, 7)); return true; }

    /* images */
    public static BitmapSource Image(string p, int taille, bool icone)
    {
        var px = Natif.Pixels(p, taille, icone ? 4 : 8, out int w, out int h); if (px == null) return null;
        bool vide = true; for (int i = 3; i < px.Length && vide; i += 4) vide = px[i] == 0;
        if (vide) for (int i = 3; i < px.Length; i += 4) px[i] = 255;
        var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4); b.Freeze(); return b;
    }
}

/// <summary>Un fichier ou un dossier affiché.</summary>
class Elem
{
    public string Nom, Chemin, Type, Origine; public bool Dossier, Choisi, Coupe; public long Taille = -1; public DateTime Date; public FileAttributes At;
    public ImageSource Image; public bool Demandee, Photo; public volatile bool VersDossier; public Lot Lot;
    public FormattedText T1, T2, T3, T4; public double L1; // textes deja mis en forme
    public string Ext => Dossier ? "" : Path.GetExtension(Nom).ToLowerInvariant();

    static readonly HashSet<string> Photos = [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".heic", ".avif", ".jfif", ".dds", ".psd", ".svg", ".mp4", ".mkv", ".avi", ".mov", ".webm", ".wmv", ".m4v", ".pdf"];
    static readonly HashSet<string> Icones = [".exe", ".lnk", ".url", ".ico", ".msi", ".appref-ms", ".cur", ".scr"];
    public bool VeutPhoto => Photos.Contains(Ext) && ((int)At & 0x401000) == 0; // pas les fichiers restes en ligne (OneDrive)
    public bool VeutIcone => Icones.Contains(Ext);

    public static Elem De(FileSystemInfo f)
    {
        bool d = (f.Attributes & FileAttributes.Directory) != 0; var e = new Elem { Nom = f.Name, Chemin = f.FullName, Dossier = d, At = f.Attributes };
        try { e.Date = f.LastWriteTime; if (!d) e.Taille = ((FileInfo)f).Length; } catch { }
        if (d && (f.Attributes & (FileAttributes.ReadOnly | FileAttributes.System)) != 0) e.Nom = Coquille.NomAffiche(f.FullName);
        else if (e.Ext is ".lnk" or ".url") e.Nom = f.Name;
        e.Type = Coquille.TypeNom(e.Ext, d); return e;
    }
    public string Titre => !Dossier && Ext is ".lnk" or ".url" ? Nom[..^4] : Nom;

    public static List<Elem> Lire(string d, bool caches)
    {
        var l = new List<Elem>();
        foreach (var f in new DirectoryInfo(d).EnumerateFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false }))
            if (caches || (f.Attributes & FileAttributes.Hidden) == 0) l.Add(De(f));
        return l;
    }
    public static List<Elem> Trier(IEnumerable<Elem> l, string tri, bool inverse)
    {
        Comparison<Elem> c = tri switch
        {
            "date" => (a, b) => a.Date.CompareTo(b.Date), "taille" => (a, b) => a.Taille.CompareTo(b.Taille), "type" => (a, b) => string.Compare(a.Type, b.Type, StringComparison.CurrentCultureIgnoreCase),
            _ => (a, b) => Coquille.StrCmpLogicalW(a.Nom, b.Nom),
        };
        var r = l.ToList();
        r.Sort((a, b) => { if (a.Dossier != b.Dossier) return a.Dossier ? -1 : 1; int v = c(a, b); if (inverse) v = -v; if (v == 0) v = Coquille.StrCmpLogicalW(a.Nom, b.Nom); return v != 0 ? v : string.CompareOrdinal(a.Chemin, b.Chemin); });
        return r;
    }
}

/// <summary>Groupe d'éléments affichés ensemble ; mort dès qu'on quitte le dossier.</summary>
class Lot { public bool Mort; }

/// <summary>Charge les miniatures et les icônes sans bloquer la fenêtre, les plus récentes demandes d'abord.</summary>
static class Vignettes
{
    static readonly BlockingCollection<(Elem e, int t, Action f)> _file = new(new ConcurrentStack<(Elem, int, Action)>()); static readonly ConcurrentQueue<Elem> _chargees = new();
    static Vignettes() { for (int i = 0; i < 2; i++) { var t = new Thread(Boucle) { IsBackground = true, Name = "vignettes", Priority = ThreadPriority.BelowNormal }; t.SetApartmentState(ApartmentState.STA); t.Start(); } }
    static void Boucle()
    {
        foreach (var (e, t, f) in _file.GetConsumingEnumerable())
        {
            if (e.Lot is { Mort: true }) { e.Demandee = false; continue; }
            try
            {
                if (e.Ext == ".lnk" && Coquille.LienDossier(e.Chemin)) { e.VersDossier = true; f(); continue; }
                var b = Coquille.Image(e.Chemin, t, e.VeutIcone); if (b == null) continue;
                e.Photo = !e.VeutIcone; e.Image = b; _chargees.Enqueue(e);
                while (_chargees.Count > 500 && _chargees.TryDequeue(out var v)) { v.Image = null; v.Demandee = false; }
                f();
            }
            catch { }
        }
    }
    public static void Demander(Elem e, Action fini) { if (e.Demandee || !(e.VeutPhoto || e.VeutIcone)) return; e.Demandee = true; _file.Add((e, e.VeutIcone ? 96 : 256, fini)); }
}
