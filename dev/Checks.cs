using System;
using System.Diagnostics;
using System.Collections.Generic;
using Tactica;
class Check {
    static int count;
    static void OK(bool yes,string label){if(!yes)throw new Exception(label);count++;Console.WriteLine("OK "+label);}
    [STAThread] static void Main(string[] args){
        var d=new Mock();var e=new Engine(d);d.Setup();
        e.Tick();OK(e.Ready&&e.Battle&&e.Gold==12345&&e.Allies==1&&e.Enemies==1&&e.BaseXP==80&&e.Turn==4&&d.writes==0,"read, exclude neutral, no default writes");
        e.Money(5678);OK(e.Gold==5678&&d.Num(d.save+64)==5678,"edit money");
        for(int i=0;i<10;i++)e.On[i]=true;
        e.Multiplier=3;e.Speed=1.5f;e.Tick();e.Tick();
        OK(d.Num(d.save+64)==9999999&&d.Num(d.save+60)==999,"gold and GP");
        OK(d.Num(d.hp+168)==120&&d.Num(d.enemy+168)==1&&d.Num(d.neutral+168)==40,"HP, enemy, neutral");
        OK(d.Num(d.hp+180)==50&&d.Num(d.tp+16)==100,"SP and voltage");
        OK(d.Num(d.hp+220)==99&&d.Num(d.cmd+36)==0&&d.Flag(d.act+16)==0,"move and action");
        OK(d.Num(d.turn+16)==2&&d.Num(d.xp+24)==240,"effective turn and reward, no compounding");
        OK(e.Scale==1.5f,"speed");
        e.On[10]=true;e.Tick();OK(d.Num(d.clock+252)==0,"pause");
        e.On[10]=false;e.Multiplier=4;e.Tick();OK(d.Num(d.clock+252)==Engine.Bits(1.5f)&&d.Num(d.xp+24)==320,"resume and change multiplier");
        d.mem[d.hp+168]=0;e.Tick();OK(d.Num(d.hp+168)==0,"do not resurrect");
        e.Stop();OK(d.Num(d.clock+252)==Engine.Bits(1)&&d.Num(d.xp+24)==80&&d.Num(d.hp+220)==5,"restore");
        e.On[8]=true;e.Tick();d.mem[d.xp+24]=123;e.Stop();OK(d.Num(d.xp+24)==123,"do not overwrite newer game value");
        e.On[8]=true;e.Tick();d.mem[d.scene+184]=0;e.Tick();OK(!e.Battle&&d.Num(d.xp+24)==123,"stage exit");
        d.types[d.save]="invalid";e.On[7]=true;d.mem[d.save+64]=150;e.Tick();OK(!e.Ready&&d.Num(d.save+64)==150,"reject wrong type");
        Console.WriteLine("PASS simulated: "+count);
        Tactica.PanelApp.UIChecks();
        if(args.Length!=1||args[0]!="--live-read-only")return;
        var ps=Process.GetProcessesByName("Persona 5 Tactica");
        if(ps.Length!=1){Console.WriteLine("LIVE SKIPPED");return;}
        using(var live=new Session(ps[0])){
            var a=new Engine(live);
            for(int i=0;i<20;i++){a.Tick();System.Threading.Thread.Sleep(20);}
            a.Stop();
            Console.WriteLine("BATTLE {0} WRITES {1}",a.Battle,live.Writes);
            OK(live.ReadOnly&&live.Writes==0&&a.Ready&&a.Clock!=0,"live read-only");
        }
    }
}
class Mock:IData {
    public long Game{get{return 0x10000000;}} public long Unity{get{return 0x30000000;}}
    public Dictionary<long,long> mem=new Dictionary<long,long>();
    public Dictionary<long,string> types=new Dictionary<long,string>();
    public int writes;
    public long Ptr(long p){long v;return mem.TryGetValue(p,out v)?v:0;}
    public int Num(long p){return (int)Ptr(p);}
    public byte Flag(long p){return (byte)Ptr(p);}
    public string Class(long p){string s;return types.TryGetValue(p,out s)?s:"";}
    public void Set(long p,int n){writes++;mem[p]=n;}
    public void Bit(long p,byte n){Set(p,n);}
    long next=0x100000;
    long Obj(long slot,string name){long v=next+=4096;types[v]=name;mem[slot]=v;return v;}
    long Root(int r,string name){return Obj(Obj(Obj(Game+r,"class")+184,"statics"),name);}
    long List(long slot,int n){
        long l=Obj(slot,"List"+(char)96+"1");long a=Obj(l+16,"array");mem[a+24]=mem[l+24]=n;return a+32;
    }
    long Unit(long loc,int side){
        long u=Obj(Obj(Obj(loc,"UnitInfo")+16,"UnitUseCase")+24,"Battle.DataFormat.UnitStatus");
        mem[u+32]=side;mem[u+168]=40;mem[u+172]=120;mem[u+184]=50;mem[u+220]=5;return u;
    }
    public long clock,save,scene,turn,xp,hp,enemy,neutral,cmd,act,tp;
    public void Setup(){
        clock=Obj(Unity+0x1ad7228,"Time");mem[clock+252]=Engine.Bits(1);
        save=Obj(Root(0x49708a8,"CommonResource")+24,"Game.SaveDataFormat.PlayerSaveData");
        mem[save+52]=12;mem[save+64]=12345;
        scene=Root(0x4969a20,"BattleSceneManager");
        long bd=Obj(scene+32,"Battle.DataFormat.BattleData"),st=Obj(scene+184,"Battle.Stage.Stage");
        long map=Obj(st+32,"Battle.DataFormat.StageData");mem[bd+104]=map;
        turn=Obj(bd+112,"Battle.DataFormat.TurnData");mem[turn+16]=5;mem[turn+32]=1;
        xp=Obj(st+144,"Entity_stage_reward_database.Param");mem[xp+24]=80;
        tp=Obj(Obj(st+56,"UnitManagerUseCase")+64,"TpData");mem[tp+20]=100;
        long list=List(map+16,3);hp=Unit(list,1);enemy=Unit(list+8,2);neutral=Unit(list+16,3);
        cmd=Obj(hp+120,"Battle.DataFormat.CommandData");mem[cmd+36]=1;act=Obj(List(cmd+24,1),"OneAction");mem[act+16]=1;
    }
}
