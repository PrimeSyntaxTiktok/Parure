using System.Runtime.InteropServices;
using System.Text;

namespace Barre;

/// <summary>Appels Windows.</summary>
static class Natif
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int L, T, R, B;
        public readonly int W => R - L;
        public readonly int H => B - T;
        public readonly bool Contient(int x, int y) => x >= L && x < R && y >= T && y < B;
        public readonly bool Contient(RECT o) => L <= o.L && T <= o.T && R >= o.R && B >= o.B;
        public readonly bool Touche(RECT o) => L < o.R && R > o.L && T < o.B && B > o.T;
        public override readonly string ToString() => $"{L},{T} {W}x{H}";
    }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cb; public RECT Ecran, Travail; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] public struct APPBARDATA { public int cb; public IntPtr hWnd; public uint Msg, Edge; public RECT rc; public IntPtr lParam; }
    [StructLayout(LayoutKind.Sequential)] public struct THUMB { public int Flags; public RECT Dest, Source; public byte Opacity; public int Visible, ClientOnly; }
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; readonly uint vide; public ushort vk, scan; public uint flags, time; public IntPtr extra; readonly long pad; }
    [StructLayout(LayoutKind.Sequential)] struct BMI { public int size, w, h; public short planes, bpp; public int comp, img, xp, yp, used, imp; readonly int pal; }
    [StructLayout(LayoutKind.Sequential, Pack = 4)] public struct PROPERTYKEY { public Guid fmt; public uint pid; public PROPERTYKEY(string g, uint p) { fmt = new Guid(g); pid = p; } }
    [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort vt, a, b, c; public IntPtr p, q; }

    public delegate bool EnumProc(IntPtr h, IntPtr l);
    public delegate bool MonProc(IntPtr m, IntPtr dc, ref RECT r, IntPtr l);
    public delegate void EventProc(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time);

    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonProc p, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
    [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr m, int t, out uint x, out uint y);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetLong(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetLong(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr h, bool alt);
    [DllImport("user32.dll")] public static extern IntPtr GetLastActivePopup(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int c);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
    [DllImport("user32.dll")] public static extern bool RegisterShellHookWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool DeregisterShellHookWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, EventProc p, uint pid, uint tid, uint f);
    [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] i, int cb);
    [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(uint m, ref APPBARDATA d);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int cb);
    [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(IntPtr dst, IntPtr src, out IntPtr t);
    [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr t);
    [DllImport("dwmapi.dll")] public static extern int DwmQueryThumbnailSourceSize(IntPtr t, out SIZE s);
    [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(IntPtr t, ref THUMB p);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int f, StringBuilder s, ref int n);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr h, ref int n, StringBuilder s);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr bmp, int s, int n, byte[] bits, ref BMI bi, int u);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string n, IntPtr bc, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object o);
    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore s);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT v);

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore { void GetCount(out uint n); void GetAt(uint i, out PROPERTYKEY k); [PreserveSig] int GetValue(ref PROPERTYKEY k, out PROPVARIANT v); [PreserveSig] int SetValue(ref PROPERTYKEY k, ref PROPVARIANT v); }
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IImageFactory { [PreserveSig] int GetImage(SIZE s, int f, out IntPtr h); }
    [ComImport, Guid("7e9fb0d3-919f-4307-ab2e-9b1860310c93"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem2
    {
        void BindToHandler(); void GetParent();
        [PreserveSig] int GetDisplayName(uint sigdn, [MarshalAs(UnmanagedType.LPWStr)] out string s);
        void GetAttributes(); void Compare(); void GetPropertyStore(); void GetPropertyStoreWithCreateObject(); void GetPropertyStoreForKeys();
        void Update(); void GetProperty(); void GetCLSID(); void GetFileTime(); void GetInt32();
        [PreserveSig] int GetString(ref PROPERTYKEY k, [MarshalAs(UnmanagedType.LPWStr)] out string s);
    }

    static PROPERTYKEY CleAumid = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3", 5);
    static PROPERTYKEY CleCible = new("B9B4B3FC-2B51-4A42-B5D8-324146AFCF25", 2);

    public static string Titre(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    public static string Classe(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    public static bool Voilee(IntPtr h) => DwmGetWindowAttribute(h, 14, out int v, 4) == 0 && v != 0;

    [DllImport("user32.dll", EntryPoint = "GetAsyncKeyState")] public static extern short EtatTouche(int v);
    public static string AumidFenetre(IntPtr h)
    {
        var iid = typeof(IPropertyStore).GUID;
        if (SHGetPropertyStoreForWindow(h, ref iid, out var s) != 0 || s == null) return null;
        try
        {
            if (s.GetValue(ref CleAumid, out var v) != 0) return null;
            var r = v.vt == 31 ? Marshal.PtrToStringUni(v.p) : null;
            PropVariantClear(ref v);
            return string.IsNullOrEmpty(r) ? null : r;
        }
        finally { Marshal.ReleaseComObject(s); }
    }

    /// <summary>Chemin de l'exe et identifiant de paquet (apps du Store) d'un processus.</summary>
    public static (string exe, string aumid) Processus(uint pid)
    {
        var p = OpenProcess(0x1000, false, pid);
        if (p == IntPtr.Zero) return (null, null);
        try
        {
            var s = new StringBuilder(1024); int n = 1024;
            var exe = QueryFullProcessImageName(p, 0, s, ref n) ? s.ToString() : null;
            var a = new StringBuilder(256); n = 256;
            return (exe, GetApplicationUserModelId(p, ref n, a) == 0 ? a.ToString() : null);
        }
        finally { CloseHandle(p); }
    }

    /// <summary>Nom, cible et image d'un élément du shell (chemin ou shell:AppsFolder\id).</summary>
    public static bool Element(string chemin, int taille, out string nom, out string cible, out byte[] pixels)
    {
        nom = cible = null; pixels = null;
        object o;
        try { var iid = typeof(IShellItem2).GUID; SHCreateItemFromParsingName(chemin, IntPtr.Zero, ref iid, out o); }
        catch { return false; }
        try
        {
            var it = (IShellItem2)o;
            it.GetDisplayName(0, out nom);
            if (it.GetString(ref CleCible, out cible) != 0) cible = null;
            if (((IImageFactory)o).GetImage(new SIZE { W = taille, H = taille }, 4, out var bmp) == 0)
            {
                var bi = new BMI { size = 40, w = taille, h = -taille, planes = 1, bpp = 32 };
                var px = new byte[taille * taille * 4];
                var dc = GetDC(IntPtr.Zero);
                if (GetDIBits(dc, bmp, 0, taille, px, ref bi, 0) > 0) pixels = px;
                ReleaseDC(IntPtr.Zero, dc);
                DeleteObject(bmp);
            }
            return true;
        }
        catch { return false; }
        finally { Marshal.ReleaseComObject(o); }
    }

    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int type, w, h, pas; public short plans, bpp; public IntPtr bits; }
    [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out BITMAP b);
    /// <summary>Miniature (8) ou icône (4) d'un fichier, à ses vraies proportions.</summary>
    public static byte[] Pixels(string chemin, int taille, int drapeau, out int w, out int h)
    {
        w = h = 0; object o;
        try { var iid = typeof(IShellItem2).GUID; SHCreateItemFromParsingName(chemin, IntPtr.Zero, ref iid, out o); } catch { return null; }
        try
        {
            if (((IImageFactory)o).GetImage(new SIZE { W = taille, H = taille }, drapeau, out var bmp) != 0) return null;
            GetObject(bmp, Marshal.SizeOf<BITMAP>(), out var b); w = b.w; h = Math.Abs(b.h);
            var bi = new BMI { size = 40, w = w, h = -h, planes = 1, bpp = 32 }; var px = new byte[w * h * 4]; var dc = GetDC(IntPtr.Zero);
            int n = GetDIBits(dc, bmp, 0, h, px, ref bi, 0); ReleaseDC(IntPtr.Zero, dc); DeleteObject(bmp); return n > 0 ? px : null;
        }
        catch { return null; }
        finally { Marshal.ReleaseComObject(o); }
    }

    /// <summary>Range une fenêtre sous l'identifiant d'une app (regroupement dans la barre).</summary>
    public static void Identifier(IntPtr h, string id)
    {
        var iid = typeof(IPropertyStore).GUID; if (SHGetPropertyStoreForWindow(h, ref iid, out var s) != 0 || s == null) return;
        var v = new PROPVARIANT { vt = 31, p = Marshal.StringToCoTaskMemUni(id) }; s.SetValue(ref CleAumid, ref v); PropVariantClear(ref v); Marshal.ReleaseComObject(s);
    }
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int cb);

    /// <summary>Appuie sur un raccourci clavier (touches virtuelles).</summary>
    public static readonly IntPtr Marque = new(0x42415252); // touches envoyees par la barre elle-meme
    /// <summary>Écrit un texte dans l'app active, emojis compris.</summary>
    public static void Ecrire(string t) { var l = new List<INPUT>(); foreach (var c in t) { l.Add(new INPUT { type = 1, extra = Marque, scan = c, flags = 4 }); l.Add(new INPUT { type = 1, extra = Marque, scan = c, flags = 6 }); } SendInput((uint)l.Count, l.ToArray(), Marshal.SizeOf<INPUT>()); }
    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] public static extern int DwmRect(IntPtr h, int a, out RECT v, int cb);
    /// <summary>Contour visible d'une fenêtre, sans son ombre.</summary>
    public static RECT Contour(IntPtr h) => DwmRect(h, 9, out var r, 16) == 0 ? r : GetWindowRect(h, out r) ? r : default;
    public static void Touches(params ushort[] vk)
    {
        var l = new List<INPUT>();
        foreach (var k in vk) l.Add(new INPUT { type = 1, extra = Marque, vk = k, flags = Etendue(k) });
        foreach (var k in vk.Reverse()) l.Add(new INPUT { type = 1, extra = Marque, vk = k, flags = 2 | Etendue(k) });
        SendInput((uint)l.Count, l.ToArray(), Marshal.SizeOf<INPUT>());
        static uint Etendue(ushort k) => k is 0x5B or 0x5C or (>= 0x21 and <= 0x28) or 0x2D or 0x2E ? 1u : 0u;
    }

    /* processus independant (parent : l'explorateur), qui survit meme si toute l'app est tuee */
    [StructLayout(LayoutKind.Sequential)] struct SIEX { public int cb; readonly IntPtr r1, desk, title; readonly int x, y, xs, ys, xc, yc, fill, flags; readonly short show, r2; readonly IntPtr r3, i, o, e; public IntPtr attrs; }
    [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr p, t; public int pid, tid; }
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool InitializeProcThreadAttributeList(IntPtr l, int n, int f, ref IntPtr t);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool UpdateProcThreadAttribute(IntPtr l, uint f, IntPtr a, ref IntPtr v, IntPtr cb, IntPtr p, IntPtr r);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool CreateProcessW(string app, StringBuilder cmd, IntPtr a, IntPtr b, bool inh, uint f, IntPtr env, string dir, ref SIEX si, out PI pi);
    public static bool LancerIndependant(string exe, string args)
    {
        GetWindowThreadProcessId(BarreWindows.Vraie(), out var pid);
        var parent = OpenProcess(0x80, false, pid); if (parent == IntPtr.Zero) return false;
        IntPtr t = IntPtr.Zero; InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref t);
        var l = Marshal.AllocHGlobal(t);
        try
        {
            if (!InitializeProcThreadAttributeList(l, 1, 0, ref t) || !UpdateProcThreadAttribute(l, 0, 0x20000, ref parent, IntPtr.Size, IntPtr.Zero, IntPtr.Zero)) return false;
            var si = new SIEX { cb = Marshal.SizeOf<SIEX>(), attrs = l };
            if (!CreateProcessW(exe, new StringBuilder($"\"{exe}\" {args}"), IntPtr.Zero, IntPtr.Zero, false, 0x80000, IntPtr.Zero, null, ref si, out var pi)) return false;
            CloseHandle(pi.p); CloseHandle(pi.t); return true;
        }
        finally { Marshal.FreeHGlobal(l); CloseHandle(parent); }
    }
    [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint c, byte a, uint f);

    /// <summary>Relâche la touche Windows (vk) sans ouvrir le menu de Windows ; 0 = seulement marquer la touche comme utilisée.</summary>
    public static void FinWin(ushort vk)
    {
        var l = new List<INPUT> { new() { type = 1, extra = Marque, vk = 0xE8 }, new() { type = 1, extra = Marque, vk = 0xE8, flags = 2 } };
        if (vk != 0) l.Add(new INPUT { type = 1, extra = Marque, vk = vk, flags = 3 });
        SendInput((uint)l.Count, l.ToArray(), Marshal.SizeOf<INPUT>());
    }
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool v);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    public static void PremierPlan(IntPtr h)
    {
        if (SetForegroundWindow(h) && GetForegroundWindow() == h) return;
        uint t = GetWindowThreadProcessId(GetForegroundWindow(), out _), m = GetCurrentThreadId();
        AttachThreadInput(m, t, true); SetForegroundWindow(h); AttachThreadInput(m, t, false);
    }

    static long _i, _t;
    public static double Cpu()
    {
        GetSystemTimes(out var i, out var k, out var u);
        long di = i - _i, dt = k + u - _t; _i = i; _t = k + u;
        return dt <= 0 ? 0 : Math.Clamp(100.0 * (dt - di) / dt, 0, 100);
    }

    /* carte graphique NVIDIA */
    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr d, out ulong u);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr d, int s, out uint t);
    [DllImport("nvml.dll", CharSet = CharSet.Ansi)] static extern int nvmlDeviceGetName(IntPtr d, StringBuilder s, uint n);
    public static int? GpuTemp() { try { return _gpuEtat == 1 && nvmlDeviceGetTemperature(_gpu, 0, out var t) == 0 ? (int)t : null; } catch { return null; } }
    public static string GpuNom() { try { var s = new StringBuilder(96); return _gpuEtat == 1 && nvmlDeviceGetName(_gpu, s, 96) == 0 ? s.ToString() : "Carte graphique"; } catch { return "Carte graphique"; } }
    static IntPtr _gpu; static int _gpuEtat;
    public static double? Gpu()
    {
        try
        {
            if (_gpuEtat == 0) _gpuEtat = nvmlInit_v2() == 0 && nvmlDeviceGetHandleByIndex_v2(0, out _gpu) == 0 ? 1 : -1;
            return _gpuEtat == 1 && nvmlDeviceGetUtilizationRates(_gpu, out var u) == 0 ? (uint)u : null;
        }
        catch { _gpuEtat = -1; return null; }
    }
}

/// <summary>Volume de la sortie audio par défaut.</summary>
static class Son
{
    public static (int niveau, bool muet) Lire() => Audio.Lire(false) ?? (0, true);
    public static void Ajouter(int d) => Audio.Regler(false, Math.Clamp(Lire().niveau + d, 0, 100));
    public static void BasculerMuet() => Audio.Muet(false, !Lire().muet);
}
