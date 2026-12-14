using System;
using System.IO;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Media;
[assembly: AssemblyTitle("P5T 战术面板")]
[assembly: AssemblyVersion("1.1.5.0")]
namespace Tactica {
internal partial class PanelApp {
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr w,out int id);
    Session live;
    Engine engine;
    Window w;
    CheckBox[] boxes=new CheckBox[(int)Mod.Count];
    bool silent,changing,loading,closed;
    DateTime next;
    readonly int[] keys={97,98,99,100,101,102,103,104,105,96,110,107,119};
    bool[] held=new bool[(int)Mod.Count+1];
    DispatcherTimer ticker;
    T Find<T>(string name) where T:class{return (T)w.FindName(name);}
    void Label(string name,string s){var b=Find<TextBlock>(name);if(b.Text!=s)b.Text=s;}
    void Note(string s){Label("Note",s);}
    void Sound(bool enabled){if(!silent){if(enabled)SystemSounds.Asterisk.Play();else SystemSounds.Beep.Play();}}
    void Status(string text,Brush b){Label("Status",text);Find<Ellipse>("Lamp").Fill=b;}
    static bool BattleOption(int i){return i<6||i==(int)Mod.Exp||i==(int)Mod.Voltage;}
    int BattleCount(){
        int count=0;
        for(int i=0;i<boxes.Length;i++)if(BattleOption(i)&&engine.On[i])count++;
        return count;
    }
    string BattleSummary(){
        if(!engine.Battle){
            int count=BattleCount();
            return count==0?"可提前开启战斗辅助和经验倍率":"等待战斗   ·   已预启用 "+count+" 项   ·   跨战斗保留";
        }
        string xp=engine.BaseXP>0?"基础经验 "+engine.BaseXP:engine.On[(int)Mod.Exp]?"等待经验数据":"基础经验 —";
        string costs=engine.SpActive?"  ·  SP 免耗":"";
        return "我方 "+engine.Allies+" / 敌方 "+engine.Enemies+" / "+xp+costs;
    }
    void Sync(){
        changing=true;
        for(int i=0;i<boxes.Length;i++){
            boxes[i].IsEnabled=engine!=null&&(BattleOption(i)||(i==6?engine.GpCount>0:i<8?engine.Ready:engine.Clock!=0));
            boxes[i].IsChecked=engine!=null&&engine.On[i];
        }
        Find<Button>("Apply").IsEnabled=engine!=null&&engine.Ready;
        changing=false;
    }
    void Refresh(){
        if(engine==null){
            Label("LV","队伍等级    —");Label("Money","金钱    —");Label("GP","角色 GP    —");Label("Round","回合    —");Label("Battle","等待战斗数据");
        }else{
            Status(engine.Battle?"已连接   /   战斗中":engine.Ready?"已连接   /   非战斗":"已连接   /   等待读档",Brushes.MediumSpringGreen);
            Label("LV","队伍等级    "+(engine.Ready?engine.Level.ToString():"—"));
            Label("Money","金钱    "+(engine.Ready?engine.Gold.ToString("N0"):"—"));
            Label("GP","角色 GP    "+(engine.GpCount==0?"—":engine.Gp.ToString()+(engine.Gp==engine.GpMax?"":"–"+engine.GpMax)));
            Label("Round","回合    "+(engine.Battle?engine.Turn.ToString():"—"));
            Label("Battle",BattleSummary());
        }
        Sync();
    }
    bool Values(int i){
        int factor;float speed;
        if(i==8){
            if(!int.TryParse(Find<TextBox>("Factor").Text,out factor)||factor<1||factor>20){Note("经验倍率请输入 1 到 20 的整数");return false;}
            if(engine!=null)engine.Multiplier=factor;
        }
        if(i==9){
            if(!float.TryParse(Find<TextBox>("Speed").Text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out speed)||!(speed>=0.25f&&speed<=4)){Note("速度倍率请输入 0.25 到 4 之间的数");return false;}
            if(engine!=null)engine.Speed=speed;
        }
        return true;
    }
    void Toggle(int i){
        if(changing||engine==null)return;
        bool v=!engine.On[i];
        if(v&&(!boxes[i].IsEnabled||!Values(i))){Sync();return;}
        engine.On[i]=v;
        bool waiting=BattleOption(i)&&(!engine.Battle||(i==(int)Mod.Exp&&engine.BaseXP==0));
        Note(boxes[i].Content.ToString()+(!v?"   ·   已关闭":waiting?"   ·   已预启用":"   ·   已开启"));
        if(i==(int)Mod.GP&&v)Note("已开启角色 GP 补充，请退出准备菜单后重新进入技能树");
        Sound(v);Refresh();
    }
    void Stop(){
        if(engine!=null)engine.Stop();
        Refresh();Note("已全部关闭，预启用已取消。已获得的资源和战斗结果保留。");
    }
    void Detach(){
        if(live!=null)live.Dispose();
        live=null;engine=null;armed=false;Refresh();
    }
    void Connect(){
        if(loading||DateTime.UtcNow<next)return;
        next=DateTime.UtcNow.AddSeconds(2);
        var ps=Process.GetProcessesByName("Persona 5 Tactica");
        if(ps.Length!=1){
            Status(ps.Length==0?"等待启动游戏":"检测到多个游戏进程",Brushes.Gold);
            foreach(var p in ps)p.Dispose();
            return;
        }
        loading=true;Status("正在核对游戏版本",Brushes.Gold);
        Task.Run(delegate(){
            Session s=null;string message="";
            try{s=new Session(ps[0]);}catch(Exception ex){message=ex.Message;ps[0].Dispose();}
            if(closed){if(s!=null)s.Dispose();return;}
            w.Dispatcher.BeginInvoke(new Action(delegate(){
                loading=false;
                if(s==null){
                    Status("未连接",Brushes.Orange);Note(message);next=DateTime.UtcNow.AddSeconds(10);return;
                }
                live=s;engine=new Engine(s);Note("已核对游戏版本   ·   默认只读，建议先另存一份进度");
            }));
        });
    }
    bool armed;
    void Key(int i,bool down,bool focus,bool input,bool modifier){
        if(armed&&focus&&down&&!held[i]&&!modifier){
            if(i==boxes.Length)Stop();
            else if(!input&&boxes[i].IsEnabled)Toggle(i);
        }
        held[i]=down;
    }
    void Keyboard(){
        int pid;
        GetWindowThreadProcessId(GetForegroundWindow(),out pid);
        bool focus=w.IsActive||pid==live.Id;
        bool input=w.IsActive&&System.Windows.Input.Keyboard.FocusedElement is TextBox;
        bool modifier=Down(0x10)||Down(0x11)||Down(0x12)||Down(0x5b)||Down(0x5c);
        for(int i=0;i<keys.Length;i++)Key(i,Down(keys[i]),focus,input,modifier);
        armed=true;
    }
    static bool Down(int key){return GetAsyncKeyState(key)<0;}
    void UpdateGame(){
        bool oldBattle=engine.Battle;
        engine.Tick();
        if(engine.Clock==0)engine.On[9]=engine.On[10]=false;
        if(oldBattle!=engine.Battle&&BattleCount()>0)
            Note(engine.Battle?"已进入战斗，对应数据就绪后自动应用":"战斗设置已保留，下场战斗自动应用。按 F8 可取消。");
        Refresh();
    }
    void Pulse(){
        try{
            if(live==null){Connect();return;}
            if(live.Gone){Detach();Status("游戏已退出",Brushes.Gold);Note("本次开关已清空");return;}
            Keyboard();
            UpdateGame();
        }catch(Exception ex){
            string reason=ex.Message;
            try{Stop();}catch{reason="部分临时值无法还原，请重启游戏";}
            Detach();Status("已停止修改",Brushes.Orange);Note(reason);next=DateTime.UtcNow.AddSeconds(8);
        }
    }
    void Build(){
        using(Stream s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))
            w=(Window)XamlReader.Load(s);
        using(Stream icon=Assembly.GetExecutingAssembly().GetManifestResourceStream("P5T.ico"))
            w.Icon=BitmapFrame.Create(icon,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
        w.Height=Math.Min(w.Height,SystemParameters.WorkArea.Height-12);
        w.Width=Math.Min(w.Width,SystemParameters.WorkArea.Width-12);
        for(int i=0;i<boxes.Length;i++){
            int j=i;boxes[i]=Find<CheckBox>("M"+i);
            boxes[i].Click+=delegate{Toggle(j);};
        }
        foreach(string name in new[]{"Factor","Speed"}){
            int i=name=="Factor"?8:9;
            var field=Find<TextBox>(name);
            field.KeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs a){
                if(a.Key==System.Windows.Input.Key.Enter){
                    if(Values(i)){Note("已设置倍率，开启对应开关后生效");System.Windows.Input.Keyboard.ClearFocus();}
                    a.Handled=true;
                }
            };
            field.LostKeyboardFocus+=delegate{if(!Values(i))field.Text=engine==null?"2":i==8?engine.Multiplier.ToString():engine.Speed.ToString(CultureInfo.InvariantCulture);};
        }
        Find<Button>("Sound").Click+=delegate{silent=!silent;Find<Button>("Sound").Content=silent?"提示音 关":"提示音 开";Sound(true);};
        Find<Button>("Apply").Click+=delegate{
            int n;
            if(!int.TryParse(Find<TextBox>("Amount").Text,out n)||n<0||n>9999999){Note("金额请输入 0 到 9,999,999 的整数");return;}
            if(engine==null)return;
            try{engine.Money(n);Refresh();Note("金额已写入并回读   ·   请重新打开准备菜单");Sound(true);}
            catch(Exception ex){Note(ex.Message);}
        };
        Find<Button>("Reset").Click+=delegate{try{Stop();}catch(Exception ex){Note(ex.Message);}};
        w.Closing+=delegate{
            closed=true;if(ticker!=null)ticker.Stop();
            try{Stop();}catch{MessageBox.Show("部分临时数值无法还原，请重启游戏。");}
            Detach();
        };
        Refresh();
    }
    void Preview(string path="preview.png"){
        var root=(FrameworkElement)w.Content;
        root.Measure(new Size(818,628));root.Arrange(new Rect(0,0,818,628));root.UpdateLayout();
        var r=new RenderTargetBitmap(818,628,96,96,PixelFormats.Pbgra32);
        r.Render(root);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(r));
        using(var f=File.Create(path))png.Save(f);
    }
    [STAThread] static int Main(string[] args){
        bool first;
        using(var mutex=new Mutex(true,@"Local\P5T.Tactica.Panel.V1",out first)){
            if(!first)return 0;
            try{
                var app=new Application();var panel=new PanelApp();panel.Build();
                if(args.Length==1&&args[0]=="--preview"){
                    var ps=Process.GetProcessesByName("Persona 5 Tactica");
                    if(ps.Length==1){
                        panel.live=new Session(ps[0]);panel.engine=new Engine(panel.live);panel.engine.Tick();panel.Refresh();
                    }
                    panel.Preview();panel.Detach();return 0;
                }
                panel.ticker=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
                panel.ticker.Tick+=delegate{panel.Pulse();};panel.ticker.Start();
                return app.Run(panel.w);
            }catch(Exception ex){
                if(args.Length==0)MessageBox.Show(ex.Message,"P5T");else Console.Error.WriteLine(ex);
                return 1;
            }
        }
    }
}
}
