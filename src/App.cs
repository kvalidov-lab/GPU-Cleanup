using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Reflection;
[assembly: AssemblyTitle("GPU Cleanup")]
[assembly: AssemblyProduct("GPU Cleanup")]
[assembly: AssemblyVersion("0.1.0.0")]
namespace GpuCleanup {
internal sealed class App:Form {
    readonly Color bg=Color.FromArgb(15,23,34),card=Color.FromArgb(26,39,55),
        mint=Color.FromArgb(101,232,190),ink=Color.FromArgb(239,245,251),muted=Color.FromArgb(167,189,206);
    readonly ListView table=new ListView();
    readonly ComboBox age=new ComboBox();
    readonly Label size=new Label(),found=new Label(),hint=new Label(),note=new Label(),chosen=new Label();
    readonly Button refresh=new Button(),apply=new Button(),lang=new Button(),details=new Button();
    readonly List<string> notes=new List<string>();
    bool ru=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru", working;
    Scan scan;
    string L(string en,string russian){return ru?russian:en;}
    static string F(long bytes){
        string[] units={"B","KiB","MiB","GiB","TiB"};double n=bytes;int i=0;
        while(n>=1024&&i<4){i++;n/=1024;}
        return n.ToString(i==0?"0":"0.##")+" "+units[i];
    }
    Font Face(float n,bool bold){return new Font("Segoe UI",n,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Point);}
    void TextBlock(Label l,int x,int y,int w,int h,float n,Color color,bool bold){
        l.SetBounds(x,y,w,h);l.Font=Face(n,bold);l.ForeColor=color;l.BackColor=Color.Transparent;
        l.TextAlign=ContentAlignment.MiddleLeft;l.AutoEllipsis=true;Controls.Add(l);
    }
    void Btn(Button b,int x,int y,int w,int h,bool accent,Action a){
        b.SetBounds(x,y,w,h);b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
        b.BackColor=accent?mint:card;b.ForeColor=accent?bg:ink;b.Font=Face(10,true);
        b.Cursor=Cursors.Hand;b.Click+=delegate{a();};Controls.Add(b);
    }
    int Days {get{return new[]{7,30,90}[Math.Max(0,age.SelectedIndex)];}}
    internal App(){
        Text="GPU Cleanup  /  0.1.0";ClientSize=new Size(930,642);StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;BackColor=bg;ForeColor=ink;
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        Font=Face(10,false);
        var title=new Label();TextBlock(title,26,16,380,41,20,ink,true);title.Text="GPU Cleanup";
        TextBlock(note,28,57,665,24,10,muted,false);
        Btn(lang,834,24,68,34,false,delegate{ru=!ru;Copy();Render();});
        Btn(refresh,666,24,155,34,false,delegate{Run(false);});
        var line=new Panel{BackColor=card};line.SetBounds(28,96,874,1);Controls.Add(line);
        TextBlock(size,25,110,356,48,25,mint,true);TextBlock(found,29,156,515,24,10,muted,false);
        TextBlock(hint,520,115,375,24,10,muted,false);hint.TextAlign=ContentAlignment.MiddleRight;
        age.SetBounds(740,144,160,32);age.Font=Face(11,false);age.DropDownStyle=ComboBoxStyle.DropDownList;
        age.SelectionChangeCommitted+=delegate{BeginInvoke(new Action(()=>Run(false)));};Controls.Add(age);
        table.SetBounds(28,200,874,289);table.View=View.Details;table.CheckBoxes=true;table.FullRowSelect=true;
        table.BorderStyle=BorderStyle.None;table.HeaderStyle=ColumnHeaderStyle.Nonclickable;
        table.BackColor=card;table.ForeColor=ink;table.ShowItemToolTips=true;table.Font=Face(10,false);
        table.Columns.Add("",285);table.Columns.Add("",132,HorizontalAlignment.Right);
        table.Columns.Add("",145,HorizontalAlignment.Right);table.Columns.Add("",280);
        var images=new ImageList();images.ImageSize=new Size(1,31);table.SmallImageList=images;
        table.ItemCheck+=delegate(object sender,ItemCheckEventArgs e){
            if(((Group)table.Items[e.Index].Tag).Eligible==0)e.NewValue=CheckState.Unchecked;
            if(IsHandleCreated)BeginInvoke(new Action(Selection));
        };
        table.SelectedIndexChanged+=delegate{Status();};Controls.Add(table);
        TextBlock(chosen,28,506,872,45,10,muted,false);
        Btn(details,28,568,165,45,false,ShowInfo);
        Btn(apply,558,568,344,45,true,delegate{Run(true);});
        Copy();Shown+=delegate{Run(false);};FormClosing+=delegate(object sender,FormClosingEventArgs e){if(working)e.Cancel=true;};
    }
    void Copy(){
        note.Text=L("Local scan   /   No background service   /   No network","Локальная проверка   /   Без фоновых служб и сети");
        lang.Text=ru?"EN":"RU";refresh.Text=L("Rescan","Обновить");details.Text=L("Scan report","Отчёт");
        hint.Text=L("Only files last modified more than","Показывать файлы без изменений дольше");
        int i=age.SelectedIndex;age.Items.Clear();foreach(int n in new[]{7,30,90})age.Items.Add(n+L(" days"," дней"));
        age.SelectedIndex=i<0?1:i;
        table.Columns[0].Text=L("   Cache or package","   Кэш или пакет");table.Columns[1].Text=L("On disk","Всего");
        table.Columns[2].Text=L("Eligible","К очистке");table.Columns[3].Text=L("     Status","     Статус");
    }
    string State(Group g){
        switch(g.Guard){
            case "installed":return L("Registered driver","Зарегистрированный драйвер");
            case "latest":return L("Two newest versions","Две последние версии");
            case "recent":return L("Recent or read-only","Новый или только чтение");
            case "unknown":return L("Unknown driver version","Версия драйвера неизвестна");
            case "skip":return L("Skipped","Пропущено");
            default:return g.Eligible==0?L("Nothing eligible","Нет подходящих файлов"):g.Files.Count+L(" files"," файлов");
        }
    }
    void Render(){
        if(scan==null)return;
        table.BeginUpdate();table.Items.Clear();
        foreach(var g in scan.Rows){
            var item=new ListViewItem(new[]{g.Label,F(g.Total),F(g.Eligible),"     "+State(g)});
            item.Tag=g;item.ToolTipText=g.Folder;item.ForeColor=g.Eligible==0?muted:ink;table.Items.Add(item);
        }
        table.EndUpdate();
        long all=scan.Rows.Sum(x=>x.Total),ready=scan.Rows.Sum(x=>x.Eligible);
        size.Text=F(ready);found.Text=L("Eligible for cleanup   /   Scanned ","Можно освободить   /   Проверено ")+F(all);
        Selection();Status();
    }
    void Status(){
        chosen.Text=table.SelectedItems.Count>0?table.SelectedItems[0].ToolTipText:
          (notes.Count>0?string.Join("   ",notes.Take(2)):L("Nothing is selected by default. Shader caches rebuild as games run.","Отметьте нужные строки. При запуске игр кэш шейдеров создаётся заново."));
    }
    List<Group> Selected(){return table.CheckedItems.Cast<ListViewItem>().Select(i=>(Group)i.Tag).Where(g=>g.Eligible>0).ToList();}
    void Selection(){
        long n=Selected().Sum(g=>g.Eligible);
        apply.Enabled=!working&&n>0;apply.Text=L("Clean selected   /   ","Очистить выбранное   /   ")+F(n);
    }
    void ShowInfo(){
        if(scan==null)return;
        var all=new List<string>(notes);all.AddRange(scan.Warnings);
        foreach(var g in scan.Rows)all.Add(g.Label+"   "+F(g.Eligible)+" / "+F(g.Total)+"   "+State(g)+L("    Modified in 7 days: ","    Изменено за 7 дней: ")+F(g.Recent)+Environment.NewLine+g.Folder);
        using(var win=new Form{Text=this.Text,ClientSize=new Size(740,415),StartPosition=FormStartPosition.CenterParent}){
            win.Controls.Add(new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Text=string.Join(Environment.NewLine+Environment.NewLine,all),Font=Face(10,false)});
            win.ShowDialog(this);
        }
    }
    async void Run(bool clean){
        if(working)return;
        var todo=Selected();int days=Days;
        if(clean){
            if(todo.Count==0)return;
            string msg=L("Close games and driver installers first. Permanently delete these files?","Закройте игры и установщики. Удалить эти файлы без корзины?")+
             "\n\n"+string.Join("\n",todo.Select(g=>g.Label+"   "+F(g.Eligible)))+"\n\n"+
             L("Rebuilding shaders may cause temporary stutter.","При пересборке шейдеров возможны временные подтормаживания.");
            if(MessageBox.Show(this,msg,Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        }
        working=true;table.Enabled=apply.Enabled=refresh.Enabled=age.Enabled=lang.Enabled=details.Enabled=false;
        size.Text=L("Scanning…","Проверка…");found.Text="";chosen.Text="";notes.Clear();
        try{
            var issues=new List<string>();long removed=0;
            scan=await Task.Run(delegate{
                var now=Scan.Live(days);
                if(clean){
                    if(todo.Any(g=>g.Package)&&Scan.Busy())throw new IOException(L("Close NVIDIA App and installers, then retry.","Закройте NVIDIA App и установщики и повторите попытку."));
                    removed=Scan.Clean(todo,now,issues);return Scan.Live(days);
                }
                return now;
            });
            if(scan.Rows.Sum(g=>g.Recent)>=2147483648L)notes.Add(L("Modified in 7 days: ","Изменено за 7 дней: ")+F(scan.Rows.Sum(g=>g.Recent))); if(clean)notes.Add(L("Deleted ","Удалено ")+F(removed));
            if(issues.Count+scan.Warnings.Count>0)notes.Add(L("See report. Skipped: ","См. отчёт. Пропущено: ")+(issues.Count+scan.Warnings.Count));
            notes.AddRange(issues.Take(30));
            if(scan.Rows.Count==0)notes.Add(L("No recognized caches found.","Распознанных кэшей нет."));
        }catch(Exception e){notes.Add(e.Message);MessageBox.Show(this,e.Message,Text);scan=new Scan(".", ".",null,days);}
        finally{working=false;table.Enabled=refresh.Enabled=age.Enabled=lang.Enabled=details.Enabled=true;Render();}
    }
    [STAThread] static void Main(){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new App());}
}
}
