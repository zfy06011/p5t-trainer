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
        OK(e.Gp==12&&e.GpMax==1100&&e.GpCount==2,"GP range excludes invalid entries");
        e.Money(5678);OK(e.Gold==5678&&d.Num(d.save+64)==5678,"edit money");
        var ally=d.ally;
        d.mem[d.hp+0x120]=25;e.On[(int)Mod.HP]=true;e.Tick();
        OK(d.Num(d.hp+0x120)==100&&d.Num(ally+0x64)==120&&d.Num(ally+0x68)==0&&d.Num(d.enemy+0x120)==0,"HP protection isolated to allies");
        d.mem[ally+0x64]=10;d.mem[d.hp+168]=7;e.Tick();
        OK(d.Num(ally+0x64)==120&&d.Num(d.hp+168)==120,"restore both HP pools after hit");
        e.On[(int)Mod.HP]=false;e.On[(int)Mod.Spirit]=true;e.Tick();
        OK(d.Num(d.hp+0x120)==25&&d.Num(ally+0x68)==0&&d.Num(d.tp+16)==0,"prior damage buff restored, SP independent");
        d.mem[d.hp+180]=1;d.mem[ally+0x68]=2;d.mem[d.hp+184]=70;e.Tick();
        OK(d.Num(d.hp+180)==1&&d.Num(ally+0x68)==2,"never refill current or temporary SP");
        OK(e.SpActive&&d.Price(d.skill,0x35f2613)==30&&d.Num(d.skill+120)==30,"display reads original price");
        d.mem[d.skill+120]=35;
        OK(150-d.Price(d.skill,SpRules.Animation)==150&&d.Price(d.skill,0x35f2613)==35,"cast animation preserves SP and displayed price");
        OK(d.Price(d.skill,SpRules.TargetPreview)==0&&d.Price(d.skill,SpRules.CommandPreview)==0,"no SP preview dip");
        d.mem[d.skill+120]=30;
        OK(d.Price(d.skill,SpRules.Check)==0&&d.Price(d.skill,SpRules.Charge)==0,"1 SP vs 30 cost: eligibility and charge both zero");
        d.mem[d.hp+180]=0;e.Tick();
        OK(d.Num(d.hp+180)>=d.Price(d.skill,SpRules.Check)&&d.Num(d.hp+180)-d.Price(d.skill,SpRules.Charge)==0,"zero balance stays zero");
        OK(d.Price(d.volt,SpRules.Check)==100&&d.Price(d.volt,SpRules.Charge)==100,"TP unchanged");
        OK(d.Num(d.shared+120)==20&&d.Price(d.shared,SpRules.Check,false)==20,"enemy prices unchanged");
        int before=d.writes;e.Tick();OK(d.writes==before,"no repeated SP writes");
        e.Stop();OK(!e.SpActive&&d.Price(d.skill,SpRules.Check)==30&&d.Price(d.skill,SpRules.Charge)==30,"F8 restores both rules");
        OK(Array.TrueForAll(SpRules.Sites,k=>d.Price(d.skill,k)==30),"all five SP rules restored");
        e.On[2]=true;e.Tick();d.mem[d.skill+120]=16;e.Tick();e.On[2]=false;e.Tick();
        OK(d.Price(d.skill,SpRules.Check)==16&&d.Price(d.skill,SpRules.Charge)==16,"toggle respects changed cost");
        d.mem[d.skill+120]=30;
        d.failCheck=true;e.On[2]=true;bool failed=false;
        try{e.Tick();}catch(System.IO.IOException){failed=true;}d.failCheck=false;
        OK(failed&&!e.SpActive&&Array.TrueForAll(SpRules.Sites,k=>d.Price(d.skill,k)==30),"last write failure rolls back earlier changes");
        d.mem[d.Game+0x35f2613]=0x74;before=d.writes;failed=false;
        try{e.Tick();}catch(System.IO.IOException){failed=true;}
        OK(failed&&d.writes==before,"unexpected display rule fails closed");
        d.mem[d.Game+0x35f2613]=0x78;
        e.Stop();d.mem[d.hp+180]=9;d.mem[ally+0x68]=9;d.mem[d.hp+184]=50;
        e.On[(int)Mod.Voltage]=true;e.Tick();
        OK(d.Num(d.hp+180)==9&&d.Num(ally+0x68)==9&&d.Num(d.tp+16)==100,"voltage independent of SP");
        for(int i=0;i<10;i++)e.On[i]=true;
        e.Multiplier=3;e.Speed=1.5f;e.Tick();e.Tick();
        OK(d.Num(d.save+64)==9999999&&d.Num(d.save+60)==17&&e.Gp==999&&e.GpMax==1100&&e.GpCount==2,"per-unit GP floor, preserve higher GP and team field");
        OK(d.Num(d.hp+168)==120&&d.Num(d.enemy+168)==1&&d.Num(d.neutral+168)==40,"HP, enemy, neutral");
        OK(d.Num(d.hp+180)==9&&d.Num(d.tp+16)==100,"SP and voltage");
        OK(d.Num(d.hp+220)==99&&d.Num(d.cmd+36)==0&&d.Flag(d.act+16)==0,"move and action");
        OK(d.Num(d.turn+16)==2&&d.Num(d.xp+24)==240,"effective turn and reward, no compounding");
        OK(e.Scale==1.5f,"speed");
        e.On[10]=true;e.Tick();OK(d.Num(d.clock+252)==0,"pause");
        e.On[10]=false;e.Multiplier=4;e.Tick();OK(d.Num(d.clock+252)==Engine.Bits(1.5f)&&d.Num(d.xp+24)==320,"resume and change multiplier");
        d.mem[d.hp+168]=0;e.Tick();OK(d.Num(d.hp+168)==0,"do not resurrect");
        d.mem[d.member+40]=450;e.Tick();
        OK(d.Num(d.member+40)==999&&d.Num(d.other+40)==55,"refill valid unit only");
        e.Stop();d.mem[d.member+40]=40;e.Tick();OK(e.Gp==40,"F8 stops GP refill");
        long units=d.mem[d.save+96];d.mem[units+24]=999;e.On[6]=true;e.Tick();
        OK(!e.On[6]&&e.GpCount==0&&d.Num(d.member+40)==40,"invalid array disables GP");
        d.mem[units+24]=4;e.On[6]=true;d.mem[d.save+96]=0;e.Tick();
        OK(!e.On[6]&&e.GpCount==0,"missing roster disables GP");d.mem[d.save+96]=units;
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
            OK(new SpRules(live).Valid(),"live SP gate, charge and menu signatures");
            var a=new Engine(live);
            for(int i=0;i<20;i++){a.Tick();System.Threading.Thread.Sleep(20);}
            a.Stop();
            Console.WriteLine("GP units {0}, range {1}-{2}",a.GpCount,a.Gp,a.GpMax);
            Console.WriteLine("BATTLE {0} WRITES {1} ALLIES {2} ENEMIES {3}",a.Battle,live.Writes,a.Allies,a.Enemies);
            OK(live.ReadOnly&&live.Writes==0&&a.Ready&&a.GpCount>0&&a.Clock!=0,"live read-only");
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
    public bool failCheck;
    public void Bit(long p,byte n){
        if(failCheck&&p==Game+SpRules.Check)throw new System.IO.IOException("mock");
        Set(p,n);
    }
    public void SyncSp(){}
    void Fixture(int pos,params byte[] b){for(int i=0;i<b.Length;i++)mem[Game+pos+i]=b[i];}
    public int Price(long param,int site,bool player=true){
        if(!player||Num(param+116)!=0)return Num(param+120);
        return Num(param+Flag(Game+site));
    }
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
    public long skill,volt,shared,ally,member,other,clock,save,scene,turn,xp,hp,enemy,neutral,cmd,act,tp;
    public void Setup(){
        Fixture(0x3232362,0x41,0x83,0x7e,0x20,1,0x0f,0x85);
        Fixture(0x323237e,0x83,0x79,0x74,0,0x74,0x35);
        Fixture(0x32323c3,0x8b,0x71,0x78,0x89,0xb4,0x24);
        Fixture(0x33d3ceb,0x83,0x78,0x20,1,0x74,0x49);
        Fixture(0x33d3d61,0x83,0x79,0x74,0,0x0f,0x84,0x27,1);
        Fixture(0x33d3eb9,0x44,0x8b,0x70,0x78,0x44,0x89,0xb4);
        Fixture(0x352d93b,0x44,0x8b,0x78,0x78,0x44,0x89,0xbc,0x24);
        Fixture(0x352dd1d,0x8b,0x46,0x68,0x41,0x2b,0xc7,0x89,0x46,0x68);
        Fixture(0x35be8d3,0x83,0x79,0x74,0,0x0f,0x85);
        Fixture(0x35be8ed,0x44,0x8b,0x71,0x78,0x44,0x89,0xb4,0x24);
        Fixture(0x35f5f00,0x44,0x39,0x69,0x74,0x0f,0x84);
        Fixture(0x35f6097,0x45,0x8b,0x76,0x78,0x44,0x89,0xb4,0x24);
        Fixture(0x35f2610,0x45,0x8b,0x76,0x78);
        clock=Obj(Unity+0x1ad7228,"Time");mem[clock+252]=Engine.Bits(1);
        save=Obj(Root(0x49708a8,"CommonResource")+24,"Game.SaveDataFormat.PlayerSaveData");
        mem[save+52]=12;mem[save+64]=12345;
        mem[save+60]=17;
        long roster=Obj(save+96,"UnitData[]");mem[roster+24]=4;
        member=Obj(roster+32,"Game.SaveDataFormat.UnitData");mem[member+16]=1;mem[member+40]=12;
        long high=Obj(roster+40,"Game.SaveDataFormat.UnitData");mem[high+16]=2;mem[high+40]=1100;
        other=Obj(roster+48,"Battle.DataFormat.UnitData");mem[other+16]=3;mem[other+40]=55;
        scene=Root(0x4969a20,"BattleSceneManager");
        long bd=Obj(scene+32,"Battle.DataFormat.BattleData"),st=Obj(scene+184,"Battle.Stage.Stage");
        long map=Obj(st+32,"Battle.DataFormat.StageData");mem[bd+104]=map;
        turn=Obj(bd+112,"Battle.DataFormat.TurnData");mem[turn+16]=5;mem[turn+32]=1;
        xp=Obj(st+144,"Entity_stage_reward_database.Param");mem[xp+24]=80;
        tp=Obj(Obj(st+56,"UnitManagerUseCase")+64,"TpData");mem[tp+20]=100;
        long list=List(map+16,3);hp=Unit(list,1);enemy=Unit(list+8,2);neutral=Unit(list+16,3);
        ally=Ptr(Ptr(list)+16);
        cmd=Obj(hp+120,"Battle.DataFormat.CommandData");mem[cmd+36]=1;act=Obj(List(cmd+24,1),"OneAction");mem[act+16]=1;
        long slots=List(hp+384,3);
        long first=Obj(slots,"SkillStatus");mem[act+32]=first;
        skill=Obj(first+16,"skilldatabase.Param");mem[skill+16]=1;mem[skill+120]=30;
        volt=Obj(Obj(slots+8,"SkillStatus")+16,"skilldatabase.Param");mem[volt+16]=2;mem[volt+116]=1;mem[volt+120]=100;
        shared=Obj(Obj(slots+16,"SkillStatus")+16,"skilldatabase.Param");mem[shared+16]=3;mem[shared+120]=20;
        mem[Obj(List(enemy+384,1),"SkillStatus")+16]=shared;
    }
}
