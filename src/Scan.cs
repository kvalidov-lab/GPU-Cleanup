using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GpuCleanup {
internal sealed class Entry {
    internal string Path;
    internal long Bytes, Ticks;
    internal Entry(FileInfo f){ Path=f.FullName; Bytes=f.Length; Ticks=f.LastWriteTimeUtc.Ticks; }
    internal bool Current(){
        var f=new FileInfo(Path);
        return Scan.Safe(f) && f.Exists && !f.IsReadOnly && f.Length==Bytes && f.LastWriteTimeUtc.Ticks==Ticks;
    }
}
internal sealed class Group {
    internal string Label, Folder, Guard="";
    internal bool Package;
    internal long Total,Recent;
    internal List<Entry> Files=new List<Entry>();
    internal long Eligible {get{return Files.Sum(f=>f.Bytes);}}
}
internal sealed class Scan {
    internal readonly List<Group> Rows=new List<Group>();
    internal readonly List<string> Warnings=new List<string>();
    readonly string local,grd;
    readonly HashSet<int> drivers;
    readonly DateTime cutoff;
    internal static readonly string DriverRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        @"NVIDIA Corporation\NVIDIA app\UpdateFramework\ota-artifacts\grd");
    internal static Scan Live(int days){
        var scan=new Scan(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),DriverRoot,ReadDrivers(),days);
        scan.Run();return scan;
    }
    internal Scan(string user,string root,HashSet<int> installed,int days){
        if(days<7)throw new ArgumentException("Minimum age: 7 days");
        local=Path.GetFullPath(user); grd=Path.GetFullPath(root);drivers=installed;
        cutoff=DateTime.UtcNow.AddDays(-days);
    }
    static HashSet<int> ReadDrivers(){
        var versions=new HashSet<int>();
        try{
            using(var root=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")){
                foreach(string sub in root.GetSubKeyNames().Where(s=>Regex.IsMatch(s,@"^\d{4}$"))){
                    using(var k=root.OpenSubKey(sub)){
                        if(k==null) return null;
                        if((k.GetValue("DriverDesc")+"").IndexOf("NVIDIA",StringComparison.OrdinalIgnoreCase)<0)continue;
                        Version v;
                        if(!Version.TryParse(k.GetValue("DriverVersion")+"",out v)||v.Revision<0)return null;
                        versions.Add((v.Build%10)*10000+v.Revision);
                    }
                }
            }
        }catch{return null;}
        return versions.Count==0?null:versions;
    }
    internal static bool Safe(FileSystemInfo f){
        const FileAttributes skip=FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.Encrypted|FileAttributes.System;
        for(string path=f.FullName;path!=null;path=Path.GetDirectoryName(path)){
            if(Path.GetPathRoot(path)!=path && (File.GetAttributes(path)&skip)!=0)return false;
        }
        return true;
    }
    IEnumerable<FileInfo> Walk(DirectoryInfo folder){
        if(!Safe(folder))throw new IOException("Link or offline directory");
        foreach(var item in folder.EnumerateFileSystemInfos()){
            if(!Safe(item))throw new IOException("Link or offline object");
            var d=item as DirectoryInfo;
            if(d==null)yield return (FileInfo)item;
            else foreach(var f in Walk(d))yield return f;
        }
    }
    void Shader(string title,string sub,string pattern){
        string root=Path.Combine(local,sub);
        var g=new Group{Label=title,Folder=root};
        if(Directory.Exists(root)){
            try{
                var match=new Regex(pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
                foreach(var f in Walk(new DirectoryInfo(root))){
                    g.Total+=f.Length; if(f.LastWriteTimeUtc>=DateTime.UtcNow.AddDays(-7))g.Recent+=f.Length;
                    if(f.LastWriteTimeUtc<cutoff && !f.IsReadOnly && f.Length>0 && match.IsMatch(f.Name))g.Files.Add(new Entry(f));
                }
            }catch(Exception e){Warnings.Add(title+": "+e.Message);g.Files.Clear();g.Guard="skip";}
        }
        if(g.Total>0||g.Guard!="")Rows.Add(g);
    }
    class Pair {internal int Version;internal DirectoryInfo Raw,Expanded;internal string Text;}
    void Drivers(){
        if(!Directory.Exists(grd))return;
        var pairs=new List<Pair>();
        var root=new DirectoryInfo(grd);
        if(!Safe(root))throw new IOException("Unsafe driver path");
        foreach(var d in root.EnumerateDirectories()){
            if(d.Name=="post-processing")continue;
            if(!Regex.IsMatch(d.Name,@"^[a-fA-F0-9]{32}$")||!Safe(d)){Warnings.Add("Unknown package skipped");continue;}
            var files=d.GetFiles();
            var m=Regex.Match(files.Length==1?files[0].Name:"",@"^([0-9]{3})\.([0-9]{2})-(?:desktop|notebook)-win10-win11-64bit-[a-z0-9-]+\.exe$",RegexOptions.IgnoreCase);
            var expanded=new DirectoryInfo(Path.Combine(grd,"post-processing",d.Name));
            if(!m.Success || d.GetDirectories().Length!=0 || !expanded.Exists || !Safe(expanded)
                || !File.Exists(Path.Combine(expanded.FullName,"setup.exe")) || !Directory.Exists(Path.Combine(expanded.FullName,"Display.Driver"))){
                Warnings.Add("Unpaired package skipped");continue;
            }
            pairs.Add(new Pair{Version=int.Parse(m.Groups[1].Value+m.Groups[2].Value),Text=m.Groups[1].Value+"."+m.Groups[2].Value,Raw=d,Expanded=expanded});
        }
        var keep=pairs.Select(x=>x.Version).Distinct().OrderByDescending(v=>v).Take(2).ToList();
        foreach(var pair in pairs.OrderByDescending(x=>x.Version)){
            var g=new Group{Label="NVIDIA GRD  "+pair.Text,Folder=pair.Raw.FullName,Package=true};
            if(drivers==null||drivers.Count==0)g.Guard="unknown";
            else if(drivers.Contains(pair.Version))g.Guard="installed";
            else if(keep.Contains(pair.Version))g.Guard="latest";
            else if(pair.Raw.LastWriteTimeUtc>=cutoff || pair.Expanded.LastWriteTimeUtc>=cutoff)g.Guard="recent";
            try{
                foreach(var f in Walk(pair.Raw).Concat(Walk(pair.Expanded))){
                    g.Total+=f.Length; if(f.LastWriteTimeUtc>=DateTime.UtcNow.AddDays(-7))g.Recent+=f.Length;
                    if(g.Guard!="")continue;
                    if(f.IsReadOnly||f.LastWriteTimeUtc>=cutoff)g.Guard="recent";
                    else g.Files.Add(new Entry(f));
                }
            }catch(Exception e){g.Guard="skip";Warnings.Add(g.Label+": "+e.Message);}
            if(g.Guard!="")g.Files.Clear();
            Rows.Add(g);
        }
    }
    internal void Run(){
        try{Drivers();}catch(Exception e){Warnings.Add("NVIDIA GRD: "+e.Message);Rows.Clear();}
        Shader("NVIDIA  /  DirectX",@"NVIDIA\DXCache",@"^[a-f0-9]{16}\.nvph$");
        Shader("NVIDIA  /  OpenGL",@"NVIDIA\GLCache",@"^[a-f0-9_-]{8,}\.(bin|toc|nvgl)$");
        Shader("AMD  /  DirectX",@"AMD\DxCache",@"^[a-f0-9_-]{8,}\.(par|bin|cache)$");
        Shader("AMD  /  OpenGL",@"AMD\GLCache",@"^[a-f0-9_-]{8,}\.(bin|toc|cache)$");
        Shader("AMD  /  Vulkan",@"AMD\VkCache",@"^[a-f0-9_-]{8,}\.(bin|par|cache)$");
        Shader("Intel  /  Shader Cache",@"Intel\ShaderCache",@"^[a-f0-9_-]{8,}\.(bin|cache|shader)$");
        Shader("Windows  /  Direct3D",@"D3DSCache",@"^[a-f0-9_-]{8,}\.dxcache$");
    }
    internal static bool Busy(){
        foreach(string p in new[]{"NVIDIA app","NVIDIA Installer","setup","nvsetup","nvupdate","msiexec"}){
            if(Process.GetProcessesByName(p).Length>0)return true;
        }
        return false;
    }
    // Only delete individual unchanged files that appear in both inventories.
    internal static long Clean(IEnumerable<Group> selected,Scan fresh,List<string> issues){
        long removed=0;
        foreach(var g in selected){
            var now=fresh.Rows.FirstOrDefault(r=>r.Folder==g.Folder&&r.Guard=="");
            if(now==null){issues.Add(g.Label+" (changed)");continue;}
            var matches=now.Files.ToDictionary(x=>x.Path);
            if(g.Package&&(g.Files.Count!=matches.Count||g.Files.Any(x=>!matches.ContainsKey(x.Path)||matches[x.Path].Bytes!=x.Bytes||matches[x.Path].Ticks!=x.Ticks))){
                issues.Add(g.Label+" (rescan)");continue;
            }
            foreach(var f in g.Files.AsEnumerable().Reverse()){
                try{
                    Entry copy;
                    if(!matches.TryGetValue(f.Path,out copy)||copy.Ticks!=f.Ticks||copy.Bytes!=f.Bytes||!f.Current())throw new IOException("Changed");
                    File.Delete(f.Path);removed+=f.Bytes;
                }catch(Exception ex){issues.Add(g.Label+" / "+Path.GetFileName(f.Path)+": "+ex.Message);if(g.Package)break;}
            }
        }
        return removed;
    }
}
}
