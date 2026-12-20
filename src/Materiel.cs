using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Windows.Devices.Radios;
using Windows.Media.Control;

namespace Barre;

/// <summary>Périphériques audio, volumes et sessions des apps.</summary>
static partial class Audio
{
    [StructLayout(LayoutKind.Sequential)] struct PV { public ushort vt, a, b, c; public IntPtr p, q; }
    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct PK { public Guid g; public uint p; }
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerateur { }
    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class Politique { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnum { void EnumAudioEndpoints(int flux, int etat, out ICol c); [PreserveSig] int GetDefaultAudioEndpoint(int flux, int role, out IDev d); }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICol { void GetCount(out uint n); void Item(uint i, out IDev d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDev { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); void OpenPropertyStore(int m, out IProps p); void GetId([MarshalAs(UnmanagedType.LPWStr)] out string s); }
    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IProps { void a(); void b(); [PreserveSig] int GetValue(ref PK k, out PV v); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVol
    {
        void a(); void b(); void c(); void d(); void Set(float v, IntPtr ctx); void f(); void Get(out float v); void h(); void i(); void j(); void k();
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool m, IntPtr ctx); void GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
    }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMgr { void a(); void b(); void GetSessionEnumerator(out ISes e); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISes { void GetCount(out int n); void GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICtl { void GetState(out int s); void b(); void c(); void d(); void e(); void f(); void g(); void h(); void i(); void j(); void k(); [PreserveSig] int GetProcessId(out uint p); [PreserveSig] int IsSystem(); }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimple { void Set(float v, IntPtr ctx); void Get(out float v); void SetMute([MarshalAs(UnmanagedType.Bool)] bool m, IntPtr ctx); void GetMute([MarshalAs(UnmanagedType.Bool)] out bool m); }
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPol { void a(); void b(); void c(); void d(); void e(); void f(); void g(); void h(); void i(); void j(); [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role); }

    static T Activer<T>(IDev d) { var g = typeof(T).GUID; Marshal.ThrowExceptionForHR(d.Activate(ref g, 23, IntPtr.Zero, out var o)); return (T)o; }
    static T Essai<T>(Func<T> f, T defaut) { try { return f(); } catch (Exception e) { Dossier.Journal("audio : " + e.Message); return defaut; } }
    static IVol Volume(bool micro) => ((IEnum)new Enumerateur()).GetDefaultAudioEndpoint(micro ? 1 : 0, 1, out var d) == 0 ? Activer<IVol>(d) : null;

    /// <summary>Volume par défaut, ou null s'il n'y a pas de périphérique.</summary>
    public static (int niveau, bool muet)? Lire(bool micro) => Essai<(int, bool)?>(() => { var v = Volume(micro); if (v == null) return null; v.Get(out var n); v.GetMute(out var m); return ((int)Math.Round(n * 100), m); }, null);
    public static void Regler(bool micro, int n) => Essai(() => { var v = Volume(micro); v?.Set(n / 100f, IntPtr.Zero); if (n > 0) v?.SetMute(false, IntPtr.Zero); return 0; }, 0);
    public static void Muet(bool micro, bool m) => Essai(() => { Volume(micro)?.SetMute(m, IntPtr.Zero); return 0; }, 0);

    static string Texte(IDev d, string g, uint p) { d.OpenPropertyStore(0, out var s); var k = new PK { g = new Guid(g), p = p }; return s.GetValue(ref k, out var v) == 0 && v.vt == 31 ? Marshal.PtrToStringUni(v.p) : null; }
    static List<IDev> Sorties0(int sens = 0) { ((IEnum)new Enumerateur()).EnumAudioEndpoints(sens, 1, out var c); c.GetCount(out var n); var l = new List<IDev>(); for (uint i = 0; i < n; i++) { c.Item(i, out var d); l.Add(d); } return l; }
    public static List<(string id, string nom, bool actif)> Sorties() => Appareils(0);
    public static List<(string id, string nom, bool actif)> Entrees() => Appareils(1);
    static List<(string id, string nom, bool actif)> Appareils(int sens) => Essai(() =>
    {
        string def = null; if (((IEnum)new Enumerateur()).GetDefaultAudioEndpoint(sens, 1, out var x) == 0) x.GetId(out def);
        return Sorties0(sens).Select(d => { d.GetId(out var id); return (id, Texte(d, "a45c254e-df1c-4efd-8020-67d146a850e0", 14) ?? "Sortie audio", id == def); }).ToList();
    }, []);
    public static void Choisir(string id) => Essai(() => { var p = (IPol)new Politique(); for (int r = 0; r < 3; r++) p.SetDefaultEndpoint(id, r); return 0; }, 0);

    public class Session { public string Exe, Aumid; public int Niveau; public bool Muet, Joue; internal List<object> Vols = []; public void Couper(bool m) => Essai(() => { foreach (ISimple v in Vols) v.SetMute(m, IntPtr.Zero); return 0; }, 0); public void Regler(int n) => Essai(() => { foreach (ISimple v in Vols) { v.Set(n / 100f, IntPtr.Zero); v.SetMute(n == 0, IntPtr.Zero); } return 0; }, 0); }
    /// <summary>Apps qui ont une sortie son ouverte, regroupées par exe.</summary>
    public static List<Session> Sessions() => Essai(() =>
    {
        var l = new Dictionary<string, Session>();
        foreach (var d in Sorties0())
        {
            Activer<IMgr>(d).GetSessionEnumerator(out var e); e.GetCount(out var n);
            for (int i = 0; i < n; i++)
            {
                e.GetSession(i, out var o); var c = (ICtl)o; c.GetState(out var etat);
                if (etat == 2 || c.IsSystem() == 0 || c.GetProcessId(out var pid) < 0 || pid == 0) continue;
                var (exe, aumid) = Natif.Processus(pid); if (exe == null) continue;
                var v = (ISimple)o; v.Get(out var niv); v.GetMute(out var m); var k = exe.ToLowerInvariant();
                if (!l.TryGetValue(k, out var s)) l[k] = s = new Session { Exe = exe, Aumid = aumid, Niveau = (int)Math.Round(niv * 100), Muet = m };
                if (etat == 1 && !s.Joue) (s.Joue, s.Niveau, s.Muet) = (true, (int)Math.Round(niv * 100), m); // le niveau de la sortie qui joue
                s.Vols.Add(o);
            }
        }
        return l.Values.OrderBy(s => System.IO.Path.GetFileName(s.Exe)).ToList();
    }, []);
}

/// <summary>Retrouve le son de l'app qui lit le média.</summary>
static class SonMedia
{
    static string Lettres(string s) => new([.. (s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit)]);
    public static Audio.Session Trouver(string source, List<Audio.Session> l)
    {
        if (string.IsNullOrEmpty(source) || l.Count == 0) return null; string Nom(Audio.Session s) => Lettres(System.IO.Path.GetFileNameWithoutExtension(s.Exe)); Audio.Session Un(Func<Audio.Session, bool> f) => l.Where(f).OrderByDescending(s => s.Joue).ThenByDescending(s => Nom(s).Length).FirstOrDefault();
        var k = Lettres(source.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? System.IO.Path.GetFileNameWithoutExtension(source) : source); bool mozilla = source.Length == 16 && source.All(Uri.IsHexDigit); // Firefox et ses proches s'annoncent par un numero
        if (Un(s => s.Aumid != null && s.Aumid.Equals(source, StringComparison.OrdinalIgnoreCase)) is { } a) return a; if (mozilla && Un(s => Nom(s) is "firefox" or "zen" or "librewolf" or "waterfox" or "floorp") is { } m) return m;
        if (source.StartsWith("PrimeSyntax.") && Un(s => s.Exe.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) is { } p) return p;
        if (Un(s => Nom(s) is { Length: > 2 } n && (k.Contains(n) || k.Length > 2 && n.Contains(k))) is { } e) return e; var j = l.Where(s => s.Joue).ToList(); return j.Count == 1 ? j[0] : null;
    }
    /// <summary>Son du média en cours, ou null si l'app n'a pas de sortie ouverte.</summary>
    internal static string Force; public static Task<Audio.Session> Lire() { var s = Force ?? Media.Source; return s == null ? Task.FromResult<Audio.Session>(null) : Task.Run(() => Trouver(s, Audio.Sessions())); }
}

/// <summary>Relevés processeur, carte graphique, mémoire et réseau.</summary>
static class Mesures
{
    [StructLayout(LayoutKind.Sequential)] struct MEM { public uint cb, charge; public ulong total, libre, a, b, c, d, e; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m);
    public const int N = 60;
    public static readonly List<double> Cpu = [], Gpu = [], Ram = [];
    public static double? GpuVal; public static double RamGo, RamTotal, Recu, Envoye; static long _r, _e; static DateTime _t;
    public static readonly string NomCpu = Court((string)Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "Processeur"));
    static string Court(string s) => (s ?? "Processeur").Replace("AMD ", "").Replace("Intel(R) Core(TM) ", "").Replace("NVIDIA GeForce ", "").Split(" 8-Core")[0].Split(" CPU")[0].Trim();
    public static string NomGpu => Court(Natif.GpuNom());
    static void Mettre(List<double> l, double v) { l.Add(v); if (l.Count > N) l.RemoveAt(0); }
    static long _vu;
    /// <summary>Relève seulement si personne ne vient de le faire (en jeu, la barre est cachée et ne relève plus rien).</summary>
    public static void Frais() { if (Environment.TickCount64 - _vu > 950) Relever(); }
    public static void Relever()
    {
        _vu = Environment.TickCount64;
        Mettre(Cpu, Natif.Cpu()); GpuVal = Natif.Gpu(); if (GpuVal is { } g) Mettre(Gpu, g);
        var m = new MEM { cb = (uint)Marshal.SizeOf<MEM>() }; GlobalMemoryStatusEx(ref m);
        RamTotal = m.total / 1073741824.0; RamGo = (m.total - m.libre) / 1073741824.0; Mettre(Ram, m.charge);
    }
    public static void Reseau()
    {
        long r = 0, e = 0;
        foreach (var i in NetworkInterface.GetAllNetworkInterfaces().Where(x => x.OperationalStatus == OperationalStatus.Up && x.GetIPProperties().GatewayAddresses.Count > 0)) { var s = i.GetIPStatistics(); r += s.BytesReceived; e += s.BytesSent; }
        var t = DateTime.UtcNow; double d = (t - _t).TotalSeconds;
        (Recu, Envoye) = d is > 0 and < 10 ? (Math.Max(0, r - _r) / d, Math.Max(0, e - _e) / d) : (0, 0); (_r, _e, _t) = (r, e, t);
    }
    public static string Debit(double o) => o >= 1e6 ? $"{o / 1e6:0.0} Mo/s" : $"{o / 1e3:0} Ko/s";
}

/// <summary>Musique ou vidéo en cours (Spotify, navigateur...).</summary>
static class Media
{
    static GlobalSystemMediaTransportControlsSessionManager _m;
    public record Info(string Titre, string Artiste, bool Lecture, BitmapSource Pochette);
    static GlobalSystemMediaTransportControlsSession S => _m?.GetCurrentSession();
    public static string Source { get { try { return S?.SourceAppUserModelId; } catch { return null; } } }
    public static async Task<Info> Lire()
    {
        try
        {
            _m ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var s = S; if (s == null) return null;
            var p = await s.TryGetMediaPropertiesAsync(); if (string.IsNullOrEmpty(p?.Title)) return null;
            BitmapSource b = null;
            if (p.Thumbnail != null)
                try { using var f = (await p.Thumbnail.OpenReadAsync()).AsStreamForRead(); var ms = new System.IO.MemoryStream(); await f.CopyToAsync(ms); ms.Position = 0; b = BitmapFrame.Create(ms, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); } catch { }
            return new Info(p.Title, p.Artist, s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing, b);
        }
        catch (Exception e) { Dossier.Journal("media : " + e.Message); return null; }
    }
    public record Court(string Titre, string Artiste, bool Lecture, double Pos, double Duree);
    /// <summary>Lecture légère, sans la pochette.</summary>
    public static async Task<Court> Bref()
    {
        try
        {
            _m ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); var s = S; if (s == null) return null; var p = await s.TryGetMediaPropertiesAsync(); if (string.IsNullOrEmpty(p?.Title)) return null;
            bool l = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; var t = s.GetTimelineProperties(); double d = (t.EndTime - t.StartTime).TotalSeconds, pos = t.Position.TotalSeconds + (l && t.LastUpdatedTime.Year > 2000 ? (DateTimeOffset.Now - t.LastUpdatedTime).TotalSeconds : 0);
            return new Court(p.Title, p.Artist, l, Math.Clamp(pos, 0, Math.Max(0, d)), d);
        }
        catch { return null; }
    }
    public static async Task Action(int a) { try { if (S is { } s) _ = a == 0 ? await s.TryTogglePlayPauseAsync() : a < 0 ? await s.TrySkipPreviousAsync() : await s.TrySkipNextAsync(); } catch (Exception e) { Dossier.Journal("media : " + e.Message); } }
}

static class Radios
{
    public static async Task<Radio> Trouver(RadioKind k) { try { return (await Radio.GetRadiosAsync()).FirstOrDefault(r => r.Kind == k); } catch { return null; } }
    public static async Task<bool> Basculer(Radio r)
    {
        try { await Radio.RequestAccessAsync(); await r.SetStateAsync(r.State == RadioState.On ? RadioState.Off : RadioState.On); } catch (Exception e) { Dossier.Journal("radio : " + e.Message); }
        return r.State == RadioState.On;
    }
}

static class ModeJeu
{
    const string C = @"HKEY_CURRENT_USER\Software\Microsoft\GameBar";
    public static bool Actif { get => (Registry.GetValue(C, "AutoGameModeEnabled", 1) as int? ?? 1) != 0; set => Registry.SetValue(C, "AutoGameModeEnabled", value ? 1 : 0, RegistryValueKind.DWord); }
}

/// <summary>Luminosité des écrans externes (DDC/CI), quand ils l'acceptent.</summary>
static class Luminosite
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)] struct PM { public IntPtr h; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string d; }
    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out uint n);
    [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, uint n, [Out] PM[] p);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint n, PM[] p);
    [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr h, out uint min, out uint cur, out uint max);
    [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr h, uint v);
    static T Chaque<T>(Func<IntPtr, T, T> f, T v)
    {
        foreach (var e in Ecran.Tous()) { if (!GetNumberOfPhysicalMonitorsFromHMONITOR(e.H, out var n) || n == 0) continue; var p = new PM[n]; if (!GetPhysicalMonitorsFromHMONITOR(e.H, n, p)) continue; foreach (var x in p) v = f(x.h, v); DestroyPhysicalMonitors(n, p); }
        return v;
    }
    public static Task<int?> Lire() => Task.Run(() => Chaque<int?>((h, v) => v ?? (GetMonitorBrightness(h, out var a, out var c, out var b) && b > a ? (int)((c - a) * 100 / (b - a)) : null), null));
    public static Task Regler(int n) => Task.Run(() => Chaque((h, v) => { if (GetMonitorBrightness(h, out var a, out _, out var b) && b > a) SetMonitorBrightness(h, a + (uint)(n * (b - a) / 100)); return 0; }, 0));
}

/// <summary>Touche Windows : ouvre le menu de la barre, y compris par-dessus un jeu.</summary>
static class Clavier
{
    delegate IntPtr Proc(int c, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct KB { public uint vk, scan, flags, time; public IntPtr x; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public int x, y; }
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr m, uint t);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint t, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string s);
    static uint _fil; static IntPtr _h; static Proc _p; static bool _win, _seul, _tab;
    /// <summary>0 = menu, sinon la lettre du raccourci ; 0x100 et plus : fenêtres (Alt+Tab).</summary>
    public static event Action<uint> Demande;
    public const uint Suivante = 0x100, Precedente = 0x101, Lacher = 0x102, Annuler = 0x103, Toutes = 0x104, Eteindre = 0x105, Bureaux = 0x106, LoupeFin = 0x107, MenuTitre = 0x108, Ecran = 0x109, Rouvrir = 0x10A, Dessine = 0x10B, Couleur = 0x10C, Film = 0x10D, Mesure = 0x10E, Sorties = 0x10F, Parle = 0x110, Aide = 0x70, Bord = 0x57;
    /// <summary>La touche Windows sert à autre chose (souris) : la relâcher n'ouvre pas le menu.</summary>
    public static void Servi() => _seul = false;
    static bool A(string id) => Atelier.Est(id);
    static string Element(uint vk) => vk switch { 0x41 or 0x4E => "centre", 0x53 or 0x58 => "menu", 0x45 => "fichiers", 0x52 => "executer", 0x09 => A("bureaux") ? "bureaux" : "alttab", 0xBB or 0x6B or 0xBD or 0x6D => "loupe", 0x36 when Loupe.Active => "loupe", >= 0x31 and <= 0x39 => "chiffres", Aide => "raccourcis", Bord => "tableau", 0x56 => "presse", 0xBE => "emoji", 0x49 => "parametres", 0x50 => "projeter", 0x47 => "jeu", 0x25 or 0x26 or 0x27 or 0x28 => "ancrage", _ => null };
    static bool Bas(int k) => GetAsyncKeyState(k) < 0;

    public static void Demarrer()
    {
        if (_fil != 0) return; var pret = new ManualResetEventSlim();
        new Thread(() =>
        {
            _fil = GetCurrentThreadId(); _p = Crochet; Poser(true); pret.Set();
            while (GetMessage(out var m, IntPtr.Zero, 0, 0) > 0) { if (m.m == 0x8001) Poser(true); else if (m.m == 0x8002 && !_win) { Poser(false); Poser(true); } else if (m.m == 0x8003) { Poser(false); break; } }
        }) { IsBackground = true, Name = "clavier", Priority = ThreadPriority.AboveNormal }.Start();
        pret.Wait(2000);
    }
    static void Poser(bool v) { if (v && _h == IntPtr.Zero) { _win = false; _h = SetWindowsHookEx(13, _p, GetModuleHandle(null), 0); } else if (!v && _h != IntPtr.Zero) { UnhookWindowsHookEx(_h); _h = IntPtr.Zero; } }
    /// <summary>Windows retire sans prévenir un crochet jugé trop lent (jeu qui charge) : on le repose de temps en temps.</summary>
    public static void Reposer() { if (_fil != 0) PostThreadMessage(_fil, 0x8002, IntPtr.Zero, IntPtr.Zero); }
    public static void Arreter() { if (_fil != 0) PostThreadMessage(_fil, 0x8003, IntPtr.Zero, IntPtr.Zero); _fil = 0; }

    static IntPtr Crochet(int c, IntPtr w, IntPtr l)
    {
        if (c == 0)
        {
            var k = Marshal.PtrToStructure<KB>(l); bool bas = w is 0x100 or 0x104;
            if (k.x != Natif.Marque)
            {
                if (k.vk is 0x5B or 0x5C)
                {
                    if (bas) { if (!_win || GetAsyncKeyState((int)k.vk) >= 0) { _win = true; _seul = true; } }
                    else { _win = false; if (_seul && A("menu")) { _seul = false; Natif.FinWin((ushort)k.vk); Demande?.Invoke(0); return 1; } }
                }
                else if (bas && _win)
                {
                    bool seul = _seul; _seul = false; bool fl = k.vk is >= 0x25 and <= 0x28 or 0xBB or 0x6B or 0xBD or 0x6D or (>= 0x31 and <= 0x39);
                    if (k.vk == 0x1B && Loupe.Active) { Natif.FinWin(0); Demande?.Invoke(LoupeFin); return 1; }
                    if (k.vk == 0x53 && Bas(0x10) && !Bas(0x11) && A("capture")) { Natif.FinWin(0); Demande?.Invoke(0x2C); return 1; }
                    if (k.vk == 0x4F && Bas(0x11) && !Bas(0x12) && A("clavier")) { Natif.FinWin(0); Demande?.Invoke(Ecran); return 1; }
                    if (k.vk == 0x54 && Bas(0x10) && !Bas(0x11) && !Bas(0x12) && A("rouvrir")) { Natif.FinWin(0); Demande?.Invoke(Rouvrir); return 1; }
                    if (!Bas(0x12) && Bas(0x10) != Bas(0x11) && (Bas(0x10) ? k.vk switch { 0x44 => ("dessiner", Dessine), 0x43 => ("pipette", Couleur), 0x52 => ("filmer", Film), _ => (null, 0u) } : k.vk switch { 0x4D => ("regle", Mesure), 0x56 => ("sortie", Sorties), 0x0D => ("voix", Parle), _ => (null, 0u) }) is { Item1: { } nom } duo && A(nom)) { Natif.FinWin(0); if (seul) Demande?.Invoke(duo.Item2); return 1; }
                    if (Element(k.vk) is { } el && A(el) && !Bas(0x10) && !Bas(0x11) && !Bas(0x12))
                    {
                        Natif.FinWin(0); if (seul || fl) Demande?.Invoke(k.vk == 9 ? A("bureaux") ? Bureaux : Toutes : k.vk); return 1;
                    }
                }
                else if (_tab && !Bas(0x12) && k.vk is not (0x12 or 0xA4 or 0xA5)) { _tab = false; Demande?.Invoke(Lacher); } // Alt relache sans que le crochet l'ait vu
                else if (_tab)
                {
                    if (!bas && k.vk is 0x12 or 0xA4 or 0xA5) { _tab = false; Natif.FinWin(0); Demande?.Invoke(Lacher); }
                    else if (bas && k.vk is not (0x12 or 0xA4 or 0xA5 or 0x10 or 0xA0 or 0xA1)) { if (k.vk == 0x1B) { _tab = false; Demande?.Invoke(Annuler); } else Demande?.Invoke(k.vk is 0x25 or 0x26 || k.vk == 9 && Bas(0x10) ? Precedente : Suivante); return 1; }
                }
                else if (bas && k.vk == 9 && Bas(0x12) && !Bas(0x11) && A("alttab")) { _tab = true; Demande?.Invoke(Bas(0x10) ? Precedente : Suivante); return 1; }
                else if (bas && k.vk == 0x20 && Bas(0x12) && !Bas(0x11) && !Bas(0x10) && A("titre") && (Natif.GetLong(Natif.GetForegroundWindow(), -16).ToInt64() & 0xC80000) == 0xC80000) { Natif.FinWin(0); Demande?.Invoke(MenuTitre); return 1; }
                else if (bas && k.vk == 0x1B && Bas(0x11) && Bas(0x10) && !Bas(0x12) && A("taches")) { Demande?.Invoke(0x1B); return 1; }
                else if (bas && k.vk == 0x2C && !Bas(0x12) && !Bas(0x11) && A("capture")) { Demande?.Invoke(0x2C); return 1; }
                else if (bas && k.vk == 0xB7 && A("calc")) { Demande?.Invoke(0xB7); return 1; }
                else if (bas && k.vk == 0x73 && Bas(0x12) && A("arret") && Natif.Classe(Natif.GetForegroundWindow()) is "Progman" or "WorkerW" or "Shell_TrayWnd") { Demande?.Invoke(Eteindre); return 1; }
                else if (!bas && k.vk is 0x14 or 0x90 && A("temoin")) Demande?.Invoke(k.vk);
                else if (k.vk is 0xAD or 0xAE or 0xAF && A("volume")) { if (bas) Demande?.Invoke(k.vk); return 1; }
            }
        }
        return CallNextHookEx(IntPtr.Zero, c, w, l);
    }
}
