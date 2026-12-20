# Sauvegarde, compare ou remet la position des icones du bureau.
# Usage : icones-bureau.ps1 sauver|comparer|remettre <fichier>
param([ValidateSet('sauver', 'comparer', 'remettre')][string]$Action, [string]$Fichier)
Add-Type -TypeDefinition @'
using System;using System.Collections.Generic;using System.Runtime.InteropServices;
public static class Bureau {
 [StructLayout(LayoutKind.Sequential)] public struct PT{public int X,Y;}
 [ComImport,Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")] class ShellWindows{}
 [ComImport,Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
 interface IShellWindows{ void a();void b();void c();void d();void e();void f();void g();void h(); [return:MarshalAs(UnmanagedType.IDispatch)] object FindWindowSW([In] ref object a,[In] ref object b,int c,out int h,int o); }
 [ComImport,Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ISP{ void QueryService(ref Guid s,ref Guid r,[MarshalAs(UnmanagedType.IUnknown)] out object o); }
 [ComImport,Guid("000214E2-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IShellBrowser{ void a();void b();void c();void d();void e();void f();void g();void h();void i();void j();void k();void l(); void QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object v); }
 [ComImport,Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IFolderView{ void a();void b(); void GetFolder(ref Guid r,[MarshalAs(UnmanagedType.IUnknown)] out object o); void Item(int i,out IntPtr p); void ItemCount(uint f,out int n); void c();void d();void e(); void GetItemPosition(IntPtr p,out PT pt); void f();void g();void h();void i(); void SelectAndPositionItems(uint n,[MarshalAs(UnmanagedType.LPArray)] IntPtr[] p,[MarshalAs(UnmanagedType.LPArray)] PT[] pt,uint fl); }
 [DllImport("shell32.dll")] static extern int SHGetNameFromIDList(IntPtr p,uint s,out IntPtr n);
 [DllImport("shell32.dll")] static extern int SHCreateItemWithParent(IntPtr a,[MarshalAs(UnmanagedType.IUnknown)] object f,IntPtr p,ref Guid r,[MarshalAs(UnmanagedType.IUnknown)] out object o);
 [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IShellItem{ void a();void b(); void GetDisplayName(uint s,[MarshalAs(UnmanagedType.LPWStr)] out string n); }
 static IFolderView Vue(){ var sw=(IShellWindows)new ShellWindows(); object z=0,e=null;int h; object d=sw.FindWindowSW(ref z,ref e,8,out h,1); var s=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"); var r=typeof(IShellBrowser).GUID; object b; ((ISP)d).QueryService(ref s,ref r,out b); object v; ((IShellBrowser)b).QueryActiveShellView(out v); return (IFolderView)v; }
 static string Nom(object f,IntPtr p){ var g=typeof(IShellItem).GUID; object o; SHCreateItemWithParent(IntPtr.Zero,f,p,ref g,out o); string n; ((IShellItem)o).GetDisplayName(0x80028000,out n); return n; }
 public static Dictionary<string,PT> Lire(Dictionary<string,PT> mettre){ var v=Vue(); var g=new Guid("000214E6-0000-0000-C000-000000000046"); object f; v.GetFolder(ref g,out f); int n; v.ItemCount(2,out n); var d=new Dictionary<string,PT>(); for(int i=0;i<n;i++){ IntPtr p; v.Item(i,out p); PT t; v.GetItemPosition(p,out t); var k=Nom(f,p); PT w; if(mettre!=null&&mettre.TryGetValue(k,out w)&&(w.X!=t.X||w.Y!=t.Y)){ v.SelectAndPositionItems(1,new[]{p},new[]{w},0x80); t=w; } d[k]=t; Marshal.FreeCoTaskMem(p);} return d; }
}
'@
if ($Action -eq 'sauver') {
  $l = [Bureau]::Lire($null); $l.GetEnumerator() | ForEach-Object { "$($_.Value.X)`t$($_.Value.Y)`t$($_.Key)" } | Out-File $Fichier -Encoding utf8; "$($l.Count) icones sauvegardees"
} else {
  $av = New-Object 'System.Collections.Generic.Dictionary[string,Bureau+PT]'
  Get-Content $Fichier -Encoding UTF8 | ForEach-Object { $c = $_ -split "`t"; $p = New-Object Bureau+PT; $p.X = $c[0]; $p.Y = $c[1]; $av[$c[2]] = $p }
  if ($Action -eq 'remettre') { [void][Bureau]::Lire($av) }
  $ap = [Bureau]::Lire($null); $n = 0
  foreach ($k in $av.Keys) { if ($ap.ContainsKey($k) -and ($ap[$k].X -ne $av[$k].X -or $ap[$k].Y -ne $av[$k].Y)) { $n++; if ($n -le 8) { "$k : $($av[$k].X),$($av[$k].Y) -> $($ap[$k].X),$($ap[$k].Y)" } } }
  "$n icone(s) deplacee(s) sur $($av.Count)"
}
