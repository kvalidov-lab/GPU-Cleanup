using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Reflection;
using GpuCleanup;
class Tests {
    static int n=0;
    static void Check(bool b,string name){if(!b)throw new Exception(name);Console.WriteLine("PASS "+name);n++;}
    static void Write(string path,int age){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path,"test");File.SetLastWriteTimeUtc(path,DateTime.UtcNow.AddDays(-age));
    }
    [STAThread] static int Main(){
        try{
            string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"t-"+Guid.NewGuid().ToString("N"));
            string drv=Path.Combine(dir,"grd");
            string shader=Path.Combine(dir,@"NVIDIA\DXCache");
            var versions=new HashSet<int>{57010};
            foreach(int i in Enumerable.Range(0,5)){
                string tag=i.ToString("x32"), raw=Path.Combine(drv,tag), expanded=Path.Combine(drv,"post-processing",tag);
                Write(Path.Combine(raw,(570+i)+".10-desktop-win10-win11-64bit-international-dch-whql-g.exe"),100);
                Write(Path.Combine(expanded,"setup.exe"),100);
                Write(Path.Combine(expanded,@"Display.Driver\nv.inf"),100);
                Directory.SetLastWriteTimeUtc(raw,DateTime.UtcNow.AddDays(-90));
                Directory.SetLastWriteTimeUtc(expanded,DateTime.UtcNow.AddDays(-90));
            }
            string old=Path.Combine(shader,"12345678abcdef12.nvph"),changed=Path.Combine(shader,"aaaaaaaaaaaaaaa1.nvph");
            string fresh=Path.Combine(shader,"0000000000000000.nvph"),other=Path.Combine(shader,"personal.jpg");
            Write(old,60);Write(changed,90);Write(fresh,2);Write(other,60);
            Write(Path.Combine(dir,@"AMD\DxCache\12345678.par"),70);
            Write(Path.Combine(dir,@"Intel\ShaderCache\12345678.bin"),70);
            Write(Path.Combine(dir,@"D3DSCache\12345678.dxcache"),70);
            var scan=new Scan(dir,drv,versions,30);scan.Run();
            Check(scan.Rows.Count==9,"five drivers and four caches");
            Check(scan.Rows.Count(x=>x.Guard=="latest")==2,"protect two newest");
            Check(scan.Rows.Count(x=>x.Guard=="installed")==1,"protect installed version");
            Check(scan.Rows.Single(x=>x.Folder==shader).Files.Count==2,"age and type filtering");
            var unknown=new Scan(dir,drv,null,30);unknown.Run();
            Check(!unknown.Rows.Any(x=>x.Package && x.Eligible>0),"fail closed on missing driver data");
            var selected=scan.Rows.Where(x=>x.Folder==shader||x.Label.EndsWith("571.10")).ToList();
            Write(changed,1);var rescan=new Scan(dir,drv,versions,30);rescan.Run();
            var errors=new List<string>();
            long bytes=Scan.Clean(selected,rescan,errors);
            Check(bytes==16 && errors.Count==1,"delete unchanged files only");
            Check(!File.Exists(old)&&File.Exists(changed)&&File.Exists(fresh)&&File.Exists(other),"preserve changed, recent and foreign files");
            Check(scan.Rows.Where(x=>x.Label.EndsWith("572.10")).Single().Files.All(f=>File.Exists(f.Path)),"preserve unchecked package");
            var live=Scan.Live(30);
            Console.WriteLine("Live read-only scan: groups={0}, bytes={1}, eligible={2}, warnings={3}",live.Rows.Count,live.Rows.Sum(g=>g.Total),live.Rows.Sum(g=>g.Eligible),live.Warnings.Count);
            foreach(var g in live.Rows)Console.WriteLine("{0} {1} {2}",g.Label,g.Total,g.Guard);
            Application.EnableVisualStyles();
            using(var app=new App()){
                var flags=BindingFlags.NonPublic|BindingFlags.Instance;
                typeof(App).GetField("scan",flags).SetValue(app,scan);
                typeof(App).GetMethod("Render",flags).Invoke(app,null);
                var t=app.Controls.OfType<ListView>().Single();
                var handle=t.Handle;Check(t.Items.Count==9&&t.CheckedItems.Count==0,"form populated, no default selection");
                t.Items[0].Checked=true;
                Check(!t.Items[0].Checked,"cannot select protected row");
                t.Items[2].Checked=true;
                Check(t.CheckedItems.Count==1,"can select eligible row");
            }
            Console.WriteLine("{0} checks passed. Synthetic fixtures: {1}",n,dir);return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
