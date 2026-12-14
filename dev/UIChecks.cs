using System;
using System.Windows;
using System.Windows.Controls;
namespace Tactica {
internal partial class PanelApp {
    static int passed;
    static void Assert(bool b,string test){if(!b)throw new Exception(test);passed++;Console.WriteLine("OK UI "+test);}
    static void PresetChecks(){
        var p=new PanelApp();p.Build();p.silent=true;p.armed=true;
        var d=new Mock();d.Setup();var e=p.engine=new Engine(d);
        long stage=d.mem[d.scene+184];
        d.mem[d.scene+184]=0;p.UpdateGame();
        p.Find<TextBox>("Factor").Text="3";
        foreach(int i in new[]{0,1,2,3,4,5,8,11}){
            if(i==0)p.boxes[i].RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            else {p.Key(i,true,true,false,false);p.Key(i,false,true,false,false);}
        }
        for(int i=0;i<20;i++)p.UpdateGame();
        Assert(!e.Battle&&p.BattleCount()==8&&d.writes==0&&p.Find<TextBlock>("Battle").Text.Contains("等待战斗"),"eight presets wait without writes");
        p.Preview("dev/presets-preview.png");
        p.Toggle(1);p.UpdateGame();
        Assert(!e.On[1]&&p.BattleCount()==7&&d.writes==0,"cancel individual preset");
        d.mem[d.scene+184]=stage;d.mem[stage+144]=0;p.UpdateGame();
        Assert(e.Battle&&d.Num(d.hp+168)==120&&d.Num(d.hp+180)==0&&e.SpActive&&d.Num(d.skill+120)==30&&d.Num(d.enemy+168)==40&&d.Num(d.hp+220)==99&&d.Num(d.cmd+36)==0&&d.Num(d.turn+16)==2,"combat starts, cancelled preset stays off");
        Assert(e.On[8]&&p.Find<TextBlock>("Battle").Text.Contains("等待经验数据"),"delayed XP stays enabled");
        d.mem[stage+144]=d.xp;p.UpdateGame();p.UpdateGame();
        Assert(d.Num(d.xp+24)==240,"XP starts once data arrives");
        d.mem[d.scene+184]=0;p.UpdateGame();
        Assert(!e.Battle&&!e.SpActive&&p.BattleCount()==7&&d.Num(d.hp+220)==5&&d.Num(d.xp+24)==80&&d.Num(d.skill+120)==30,"battle exit restores temporary values and keeps presets");
        d.mem[d.hp+168]=10;d.mem[d.xp+24]=90;int writes=d.writes;
        p.UpdateGame();Assert(d.writes==writes,"no writes between battles");
        d.mem[d.scene+184]=stage;p.UpdateGame();
        Assert(d.Num(d.hp+168)==120&&d.Num(d.xp+24)==270,"next battle reapplies using new base XP");
        d.mem[d.scene+184]=0;p.UpdateGame();p.Key((int)Mod.Count,true,true,false,false);
        writes=d.writes;d.mem[d.hp+168]=10;d.mem[d.scene+184]=stage;p.UpdateGame();
        Assert(p.BattleCount()==0&&d.writes==writes&&d.Num(d.hp+168)==10,"F8 outside combat cancels next battle");
        p.w.Close();
    }
    public static void UIChecks(){
        var app=new Application();
        var panel=new PanelApp();panel.Build();panel.silent=true;
        var d=new Mock();d.Setup();var e=panel.engine=new Engine(d);e.Tick();panel.Refresh();
        for(int i=0;i<(int)Mod.Count;i++){
            panel.Key(i,true,true,false,false);
            panel.Key(i,false,true,false,false);
        }
        Assert(Array.IndexOf(e.On,true)==-1,"held at launch ignored");
        panel.armed=true;
        panel.Key(7,true,true,true,false);panel.Key(7,false,true,true,false);
        panel.Key(7,true,false,false,false);panel.Key(7,false,false,false,false);
        panel.Key(7,true,true,false,true);panel.Key(7,false,true,false,true);
        Assert(!e.On[7],"no hotkey during input, background or modifier");
        for(int i=0;i<(int)Mod.Count;i++){
            panel.Key(i,true,true,false,false);panel.Key(i,true,true,false,false);
            panel.Key(i,false,true,false,false);
        }
        Assert(Array.IndexOf(e.On,false)==-1,"all 12 switches toggle once");
        e.Tick();
        panel.Key((int)Mod.Count,true,true,true,false);
        Assert(Array.IndexOf(e.On,true)==-1&&d.Num(d.clock+252)==Engine.Bits(1),"F8 during editing restores time");
        panel.Find<TextBox>("Factor").Text="21";panel.Toggle(8);
        panel.Find<TextBox>("Speed").Text="0";panel.Toggle(9);
        Assert(!e.On[8]&&!e.On[9],"invalid rates rejected");
        panel.Find<TextBox>("Amount").Text="98765";
        panel.Find<Button>("Apply").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(d.Num(d.save+64)==98765,"one-shot currency button");
        d.mem[d.scene+184]=0;e.Tick();panel.Refresh();
        Assert(panel.boxes[0].IsEnabled&&panel.boxes[8].IsEnabled&&panel.boxes[9].IsEnabled,"non-battle controls enabled");
        PresetChecks();
        panel.Toggle(10);e.Tick();panel.w.Close();
        Assert(d.Num(d.clock+252)==Engine.Bits(1),"window close while paused");
        Console.WriteLine("PASS UI: "+passed);
    }
}
}
