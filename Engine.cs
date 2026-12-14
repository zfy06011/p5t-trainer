using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace Tactica {
internal interface IData {
    long Game {get;}
    long Unity {get;}
    long Ptr(long p);
    int Num(long p);
    byte Flag(long p);
    string Class(long p);
    void Set(long p,int value);
    void Bit(long p,byte value);
    void SyncSp();
}
internal sealed class Session : IData, IDisposable {
    [DllImport("kernel32.dll",SetLastError=true)] static extern SafeProcessHandle OpenProcess(int access,bool inherit,int id);
    [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(SafeProcessHandle h,long p,byte[] b,int n,out IntPtr got);
    [DllImport("kernel32.dll")] static extern bool WriteProcessMemory(SafeProcessHandle h,long p,byte[] b,int n,out IntPtr got);
    [DllImport("kernel32.dll")] static extern bool FlushInstructionCache(SafeProcessHandle h,long address,IntPtr size);
    public void SyncSp(){
        foreach(int site in SpRules.Sites)
            if(!FlushInstructionCache(wr,Game+site,(IntPtr)1))
                throw new IOException("SP 规则同步失败");
    }
    SafeProcessHandle rd,wr;
    readonly Process proc;
    public int Id {get{return proc.Id;}}
    public bool Gone {get{return proc.HasExited;}}
    public long Game {get;private set;}
    public long Unity {get;private set;}
    public bool ReadOnly {get{return wr==null;}}
    public int Writes {get;private set;}
    static void Check(string path,string hash) {
        using(var f=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
        using(var sha=SHA256.Create()) if(BitConverter.ToString(sha.ComputeHash(f)).Replace("-","")!=hash)
            throw new InvalidDataException("版本不匹配，已禁止修改 · "+Path.GetFileName(path));
    }
    public Session(Process p) {
        proc=p;
        if(p.ProcessName!="Persona 5 Tactica") throw new InvalidDataException("进程不匹配");
        string dir=Path.GetDirectoryName(p.MainModule.FileName);
        foreach(ProcessModule m in p.Modules) {
            if(!String.Equals(dir,Path.GetDirectoryName(m.FileName),StringComparison.OrdinalIgnoreCase))continue;
            if(m.ModuleName=="GameAssembly.dll") Game=m.BaseAddress.ToInt64();
            if(m.ModuleName=="UnityPlayer.dll") Unity=m.BaseAddress.ToInt64();
        }
        if(Game==0||Unity==0)throw new IOException("等待游戏模块加载");
        Check(p.MainModule.FileName,"5C43FCE9F97AC3ED224F37FC53D0EF963C39AF52C5CBAF53273794FCE3E530EF");
        Check(Path.Combine(dir,"GameAssembly.dll"),"BCE1FEC4AED52B8500DD7FAE5EE3D884FB0EBB0D891E22F7D0BE783D8A16CFE3");
        Check(Path.Combine(dir,"UnityPlayer.dll"),"ABE88053943E465954C6B82C30D026FBA9FE6FAD20902FB811E0875FED9ED619");
        Check(Path.Combine(dir,@"Persona 5 Tactica_Data\il2cpp_data\Metadata\global-metadata.dat"),"78E4C1787BBBF8F66CE78654E00968C682CDD9BFD3AF44CCCDED6ED8A49BE1C5");
        rd=OpenProcess(0x1010,false,Id);
        if(rd.IsInvalid||Gone)throw new IOException("无法读取游戏，请确认两者权限相同");
    }
    public void Dispose(){if(wr!=null)wr.Dispose();if(rd!=null)rd.Dispose();proc.Dispose();}
    readonly byte[] buf=new byte[8];
    bool Read(long p,byte[] b,int size){
        IntPtr n;
        return p>=65536 && p<0x7fffffffffff && ReadProcessMemory(rd,p,b,size,out n)&&n.ToInt64()==size;
    }
    public long Ptr(long p){return Read(p,buf,8)?BitConverter.ToInt64(buf,0):0;}
    public int Num(long p){if(!Read(p,buf,4))throw new IOException("数值读取失败");return BitConverter.ToInt32(buf,0);}
    public byte Flag(long p){if(!Read(p,buf,1))throw new IOException("标志读取失败");return buf[0];}
    readonly Dictionary<long,string> names=new Dictionary<long,string>();
    string Text(long p){
        var b=new byte[64];if(!Read(p,b,b.Length))return "";
        int z=Array.IndexOf(b,(byte)0);return z<0?"":Encoding.ASCII.GetString(b,0,z);
    }
    public string Class(long p){
        long c=Ptr(p);if(c<65536||(c&7)!=0)return "";
        string s;if(names.TryGetValue(c,out s))return s;
        s=Text(Ptr(c+16));if(s.Length==0)return "";
        if(s=="UnitData"||s=="PlayerSaveData"||s=="UnitStatus"||s=="Stage"||s=="StageData"||s=="TurnData"||s=="BattleData"||s=="CommandData")
            s=Text(Ptr(c+24))+"."+s;
        else if(s=="Param")s=Text(Ptr(Ptr(c+0x50)+16))+".Param";
        names[c]=s;return s;
    }
    void Put(long p,byte[] b) {
        if(p<65536||Gone)throw new IOException("游戏已退出");
        if(wr==null||wr.IsInvalid){
            if(wr!=null)wr.Dispose();
            wr=OpenProcess(0x28,false,Id);
            if(wr.IsInvalid||Gone)throw new IOException("写入不可用，请确认两者权限相同");
        }
        IntPtr n;
        if(!WriteProcessMemory(wr,p,b,b.Length,out n)||n.ToInt64()!=b.Length)throw new IOException("写入失败，已停止");
        Writes++;
    }
    public void Set(long p,int v){Put(p,BitConverter.GetBytes(v));}
    public void Bit(long p,byte v){Put(p,new byte[]{v});}
}
// Only player SP calculations and the SP gauges use zero. The skill price
// label and the separate Voltage path still read the original database.
internal sealed class SpRules {
    internal const int Check=0x32323c5,Charge=0x33d3ebc,Animation=0x352d93e,
        TargetPreview=0x35be8f0,CommandPreview=0x35f609a;
    internal static readonly int[] Sites={Charge,Animation,TargetPreview,CommandPreview,Check};
    const byte Cost=0x78,SpType=0x74;
    readonly IData data;
    readonly HashSet<int> owned=new HashSet<int>();
    public SpRules(IData d){data=d;}
    public bool Active {get{return owned.Count==Sites.Length;}}
    byte Expected(int site){return owned.Contains(site)?SpType:Cost;}
    bool Match(int rva,params byte[] bytes){
        for(int i=0;i<bytes.Length;i++)if(data.Flag(data.Game+rva+i)!=bytes[i])return false;
        return true;
    }
    internal bool Valid(){
        return Match(0x3232362,0x41,0x83,0x7e,0x20,1,0x0f,0x85)
            && Match(0x323237e,0x83,0x79,0x74,0,0x74,0x35)
            && Match(Check-2,0x8b,0x71,Expected(Check),0x89,0xb4,0x24)
            && Match(0x33d3ceb,0x83,0x78,0x20,1,0x74,0x49)
            && Match(0x33d3d61,0x83,0x79,0x74,0,0x0f,0x84,0x27,1)
            && Match(Charge-3,0x44,0x8b,0x70,Expected(Charge),0x44,0x89,0xb4)
            && Match(Animation-3,0x44,0x8b,0x78,Expected(Animation),0x44,0x89,0xbc,0x24)
            && Match(0x352dd1d,0x8b,0x46,0x68,0x41,0x2b,0xc7,0x89,0x46,0x68)
            && Match(0x35be8d3,0x83,0x79,0x74,0,0x0f,0x85)
            && Match(TargetPreview-3,0x44,0x8b,0x71,Expected(TargetPreview),0x44,0x89,0xb4,0x24)
            && Match(0x35f5f00,0x44,0x39,0x69,0x74,0x0f,0x84)
            && Match(CommandPreview-3,0x45,0x8b,0x76,Expected(CommandPreview),0x44,0x89,0xb4,0x24)
            && Match(0x35f2610,0x45,0x8b,0x76,Cost);
    }
    public void Reset(){
        if(owned.Count==0)return;
        for(int i=Sites.Length-1;i>=0;i--){
            int site=Sites[i];
            if(!owned.Contains(site))continue;
            long p=data.Game+site;
            try{
                if(data.Flag(p)==SpType)data.Bit(p,Cost);
                if(data.Flag(p)==Cost)owned.Remove(site);
            }catch(IOException){ /* Continue restoring the other sites. */ }
        }
        data.SyncSp();
        if(owned.Count>0)throw new IOException("部分 SP 规则无法恢复，请重启游戏");
    }
    public void SetActive(bool enabled){
        if(!enabled){Reset();return;}
        if(Active){
            foreach(int site in Sites)if(data.Flag(data.Game+site)!=SpType){
                Reset();throw new IOException("SP 规则发生变化，已停止修改");
            }
            return;
        }
        if(!Valid())throw new IOException("此版本的 SP 规则不匹配，未启用");
        try{
            foreach(int site in Sites){
                data.Bit(data.Game+site,SpType);
                owned.Add(site);
            }
            data.SyncSp();
            if(!Valid())throw new IOException("SP 规则回读失败");
        }catch{Reset();throw;}
    }
}
internal enum Mod { HP, Kill, Spirit, Range, Action, Turns, GP, Gold, Exp, Speed, Pause, Voltage, Count }
internal sealed class Engine {
    readonly IData d;
    public readonly bool[] On=new bool[(int)Mod.Count];
    public int Multiplier=2;
    public float Speed=2;
    readonly SpRules sp;
    public bool SpActive {get{return sp.Active;}}
    public int Gold,Level,Exp,Gp,GpMax,GpCount,Allies,Enemies,Turn,BaseXP,VoltageMax;
    public long Player,Scene,Stage,Clock;
    public float Scale;
    public bool Ready {get{return Player!=0;}}
    public bool Battle {get{return Scene!=0&&Stage!=0;}}
    public Engine(IData data){d=data;sp=new SpRules(data);}
    long As(long p,string type){return p>=65536 && (p&7)==0 && d.Class(p)==type?p:0;}
    long At(long p,int offset,string type){return p==0?0:As(d.Ptr(p+offset),type);}
    long Root(int rva,string type){
        long c=d.Ptr(d.Game+rva);if(c<65536)return 0;
        long fields=d.Ptr(c+0xb8);return fields<65536?0:At(fields,0,type);
    }
    long Save(){return At(Root(0x49708a8,"CommonResource"),0x18,"Game.SaveDataFormat.PlayerSaveData");}
    static bool In(int n,int a,int b){return n>=a&&n<=b;}
    public static int Bits(float x){return BitConverter.ToInt32(BitConverter.GetBytes(x),0);}
    static float Float(int x){return BitConverter.ToSingle(BitConverter.GetBytes(x),0);}
    bool Is(Mod m){return On[(int)m];}
    void Set(long p,int value){if(d.Num(p)!=value)d.Set(p,value);}
    IEnumerable<long> Items(long obj,int cap){
        if(As(obj,"List"+(char)96+"1")==0)yield break;
        int n=d.Num(obj+24);long a=d.Ptr(obj+16);
        if(!In(n,1,cap)||a<65536||!In(d.Num(a+24),n,4096))yield break;
        for(int j=0;j<n;j++)yield return d.Ptr(a+32+j*8);
    }
    // Restore only a value still owned by this session, never a newer game value.
    class Change {
        public long Owner;public string Type;public int Offset,Old,Last;public bool Byte;
    }
    readonly Dictionary<long,Change> temp=new Dictionary<long,Change>();
    readonly HashSet<long> current=new HashSet<long>();
    void Hold(long owner,string type,int offset,int value,bool small){
        long p=owner+offset;current.Add(p);
        int now=small?d.Flag(p):d.Num(p);
        Change c;
        if(!temp.TryGetValue(p,out c)){
            if(now==value)return;
            c=new Change{Owner=owner,Type=type,Old=now,Offset=offset,Byte=small};
            temp.Add(p,c);
        }else if(c.Last!=now)c.Old=now;
        c.Last=value;
        if(now!=value){if(small)d.Bit(p,(byte)value);else d.Set(p,value);}
    }
    void Restore(){
        foreach(long p in new List<long>(temp.Keys)){
            if(current.Contains(p))continue;
            Change c=temp[p];
            if(c.Type=="Time"?d.Ptr(d.Unity+0x1ad7228)==c.Owner:As(c.Owner,c.Type)!=0){
                if(c.Byte){if(d.Flag(p)==c.Last)d.Bit(p,(byte)c.Old);}
                else if(d.Num(p)==c.Last)d.Set(p,c.Old);
            }
            temp.Remove(p);
        }
    }
    public void Stop(){
        Array.Clear(On,0,On.Length);current.Clear();try{sp.Reset();}finally{Restore();}
    }
    public void Money(int n){
        if(!Ready||Save()!=Player||!In(n,0,9999999))throw new InvalidOperationException("请先读档并输入有效金额");
        On[(int)Mod.Gold]=false;Set(Player+0x40,n);
        if(d.Num(Player+0x40)!=n)throw new IOException("金额未能回读");
        Gold=n;
    }
    void Time(){
        Clock=d.Ptr(d.Unity+0x1ad7228);
        if(Clock<65536||(Clock&7)!=0){Clock=0;return;}
        Scale=Float(d.Num(Clock+0xfc));
        if(!(Scale>=0&&Scale<=20)){Clock=0;return;}
        if(Is(Mod.Pause)||Is(Mod.Speed)){
            if(Scale==0&&!temp.ContainsKey(Clock+0xfc))return;
            Hold(Clock,"Time",0xfc,Bits(Is(Mod.Pause)?0:Speed),false);
        }
    }
    // UnitData.m_GrowPoint belongs to each character, unlike PlayerSaveData.m_GrowPoint.
    void CharacterPoints(){
        long units=At(Player,0x60,"UnitData[]");
        if(units==0)return;
        long count=d.Ptr(units+24);
        if(count<1||count>64)return;
        for(int i=0;i<count;i++){
            int offset=32+8*i;
            long unit=At(units,offset,"Game.SaveDataFormat.UnitData");
            if(unit==0||d.Num(unit+16)<=0)continue;
            long field=unit+0x28;
            int points=d.Num(field);
            if(!In(points,0,100000))continue;
            if(Is(Mod.GP)&&points<999){
                if(Save()!=Player||d.Ptr(Player+0x60)!=units||d.Ptr(units+offset)!=unit||
                   As(unit,"Game.SaveDataFormat.UnitData")==0||d.Num(field)!=points)
                    throw new IOException("角色数据已变化，请重新开启 GP");
                d.Set(field,999);
                points=d.Num(field);
                if(points!=999)throw new IOException("角色 GP 写入后回读不一致");
            }
            if(GpCount==0||points<Gp)Gp=points;
            if(points>GpMax)GpMax=points;
            GpCount++;
        }
    }
    public void Tick(){
        GpCount=Gp=GpMax=0;
        current.Clear();Allies=Enemies=Turn=BaseXP=VoltageMax=0;
        Time();
        long previous=Player;
        Player=Save();
        if(previous!=0&&previous!=Player)On[6]=On[7]=false;
        if(Ready){
            Level=d.Num(Player+0x34);Exp=d.Num(Player+0x38);Gold=d.Num(Player+0x40);
            if(!In(Level,1,100)||!In(Gold,0,99999999)||Exp<0)Player=0;
        }
        if(!Ready)On[6]=On[7]=false;
        if(Ready&&Save()==Player){
            if(Is(Mod.Gold)&&Gold<9999999)Set(Player+0x40,9999999);
            CharacterPoints();
        }
        if(GpCount==0)On[(int)Mod.GP]=false;
        Scene=Root(0x4969a20,"BattleSceneManager");
        Stage=At(Scene,0xb8,"Battle.Stage.Stage");
        if(Scene!=0&&Stage==0)Stage=Root(0x497e138,"Battle.Stage.Stage");
        if(Battle && d.Flag(Scene+0xe1)==0)Combat();else Stage=0;
        sp.SetActive(Battle&&Is(Mod.Spirit));
        Restore();
    }
    void Combat(){
        long bd=At(Scene,0x20,"Battle.DataFormat.BattleData");
        long map=At(Stage,0x20,"Battle.DataFormat.StageData");
        if(bd==0||map==0||d.Ptr(bd+0x68)!=map){Stage=0;return;}
        long turn=At(bd,0x70,"Battle.DataFormat.TurnData");
        if(turn!=0){
            int t=d.Num(turn+16),skip=d.Num(turn+32);
            if(In(t,0,9999)&&In(skip,0,t)){
                Turn=t-skip;
                if(Is(Mod.Turns)&&Turn>1)Set(turn+16,skip+1);
            }
        }
        const string reward="Entity_stage_reward_database.Param";
        long xp=At(Stage,0x90,reward);
        if(xp!=0){
            int raw=d.Num(xp+24);Change c;
            if(temp.TryGetValue(xp+24,out c)&&c.Last==raw)raw=c.Old;
            if(In(raw,1,10000000)){
                BaseXP=raw;
                if(Is(Mod.Exp)&&In(Multiplier,1,20))Hold(xp,reward,24,raw*Multiplier,false);
            }
        }
        long tp=At(At(Stage,0x38,"UnitManagerUseCase"),0x40,"TpData");
        if(tp!=0){
            int max=d.Num(tp+20);
            if(In(max,1,1000000)&&In(d.Num(tp+16),0,max)){
                VoltageMax=max;
                if(Is(Mod.Voltage))Set(tp+16,max);
            }
        }
        foreach(long info in Items(d.Ptr(map+16),256)){
            long unit=At(As(info,"UnitInfo"),16,"UnitUseCase");
            long status=At(unit,24,"Battle.DataFormat.UnitStatus");
            if(status==0||d.Flag(unit+0x60)!=0)continue;
            int side=d.Num(status+32),hp=d.Num(status+0xa8),max=d.Num(status+0xac);
            if(!In(max,1,9999999)||!In(hp,1,max))continue;
            if(side==2){
                Enemies++;
                if(Is(Mod.Kill)&&hp>1&&d.Flag(status+0x21e)==0)Set(status+0xa8,1);
                continue;
            }
            if(side!=1||d.Flag(status+0x98)!=0)continue;
            Allies++;
            if(Is(Mod.HP)){
                // Damage rate uses (100 - DamageCutRate). Restore prior buffs when disabled.
                int cut=d.Num(status+0x120);
                if(In(cut,0,100))Hold(status,"Battle.DataFormat.UnitStatus",0x120,100,false);
                Set(status+0xa8,max);
                if(In(d.Num(unit+0x64),0,max))Set(unit+0x64,max);
            }
            if(Is(Mod.Range)&&In(d.Num(status+0xdc),1,99))
                Hold(status,"Battle.DataFormat.UnitStatus",0xdc,99,false);
            if(Is(Mod.Action)){
                long cmd=At(status,0x78,"Battle.DataFormat.CommandData");
                if(cmd==0||!In(d.Num(cmd+0x24),0,999))continue;
                foreach(long act in Items(d.Ptr(cmd+24),64))
                    if(As(act,"OneAction")!=0&&d.Flag(act+16)==1)d.Bit(act+16,0);
                Set(cmd+0x24,0);
            }
        }
    }
}
}
