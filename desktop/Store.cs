using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

namespace FocusLock {
 public class Target {
    public string Name, File;
    public Target(){}
    public Target(string name,string file){Name=name; File=file;}
    public bool Matches(string image) {
        if(String.IsNullOrEmpty(image))return false;
        if(File.IndexOf('\\')>=0) return String.Equals(File,image,StringComparison.OrdinalIgnoreCase);
        string fileName=Path.GetFileName(image);
        return String.Equals(fileName,File,StringComparison.OrdinalIgnoreCase) ||
            (File=="Weixin.exe" && String.Equals(fileName,"WeChat.exe",StringComparison.OrdinalIgnoreCase));
    }
 }
 public class Plan {
    public string Name;
    public int Minutes,Mode;
    public List<string> Files;
    public Plan(){}
    public Plan(string n,int m,int mode,IEnumerable<string> files){
        Name=n;Minutes=m;Mode=mode;Files=files.ToList();
    }
 }
 public class Round {
    public string Name,Reason;
    public long Start,End;
    public int Hits,Spent;
    public bool Done,Trial;
    public int Left {get{return Math.Max(0,(int)Math.Ceiling((End-Now)/1000.0));}}
    public static long Now {get{return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();}}
    public DateTime LocalStart(){return DateTimeOffset.FromUnixTimeMilliseconds(Start).LocalDateTime;}
    public int Elapsed(){return (int)(Math.Max(0,Math.Min(Now,End)-Start)/1000);}
 }
 public class State {
    public bool Dark,FloatHidden;
    public int FloatStyle;
    public int? FloatX,FloatY;
    public int Selected;
    public List<Target> Apps;
    public List<Plan> Plans;
    public Round Running;
    public static State Defaults(){
        var s=new State();
        s.Apps=new List<Target>{new Target("微信","Weixin.exe"),new Target("QQ","QQ.exe"),
            new Target("哔哩哔哩","bilibili.exe"),new Target("抖音","Douyin.exe"),new Target("Steam","steam.exe")};
        var files=s.Apps.Select(x=>x.File);
        s.Plans=new List<Plan>{new Plan("深度学习",45,1,files.Take(4)),new Plan("编程开发",60,2,files),new Plan("自由阅读",25,0,files.Take(2))};
        return s;
    }
 }
 sealed class Store : IDisposable {
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate int Callback(IntPtr arg,int cols,IntPtr vals,IntPtr names);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open16([MarshalAs(UnmanagedType.LPWStr)]string file,out IntPtr db);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_exec(IntPtr db,byte[] sql,Callback callback,IntPtr ctx,out IntPtr msg);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern void sqlite3_free(IntPtr p);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
    IntPtr db;
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    public State Data;
    public List<Round> History=new List<Round>();
    public Store(string folder){
        Directory.CreateDirectory(folder);
        try {
            if(sqlite3_open16(Path.Combine(folder,"FocusLock.sqlite3"),out db)!=0)throw new IOException("无法打开本地数据库。");
            Run("PRAGMA busy_timeout=2000; CREATE TABLE IF NOT EXISTS preferences(id INTEGER PRIMARY KEY,payload TEXT NOT NULL);"+
                "CREATE TABLE IF NOT EXISTS sessions(start_ms INTEGER PRIMARY KEY,payload TEXT NOT NULL);");
            string cfg=Run("SELECT payload FROM preferences WHERE id=1").FirstOrDefault();
            Data=cfg==null?State.Defaults():Decode<State>(cfg);
            foreach(string val in Run("SELECT payload FROM sessions ORDER BY start_ms DESC"))History.Add(Decode<Round>(val));
        } catch {Dispose();throw;}
    }
    // Keep the JSON in an ASCII-only alphabet, including user-provided names and reasons.
    string Encode(object o){return Convert.ToBase64String(Encoding.UTF8.GetBytes(json.Serialize(o)));}
    T Decode<T>(string v){return json.Deserialize<T>(Encoding.UTF8.GetString(Convert.FromBase64String(v)));}
    List<string> Run(string sql){
        var rows=new List<string>();
        Callback cb=delegate(IntPtr context,int cols,IntPtr values,IntPtr names){
            rows.Add(Marshal.PtrToStringAnsi(Marshal.ReadIntPtr(values)));return 0;
        };
        IntPtr err;
        int rc=sqlite3_exec(db,Encoding.UTF8.GetBytes(sql+"\0"),cb,IntPtr.Zero,out err);
        if(rc!=0){
            string text=Marshal.PtrToStringAnsi(err);sqlite3_free(err);
            throw new IOException("SQLite 写入或读取失败。"+text);
        }
        return rows;
    }
    public void Save(){Run("INSERT OR REPLACE INTO preferences VALUES(1,'"+Encode(Data)+"')");}
    public void Finish(string reason){
        Round r=Data.Running;
        if(r==null)return;
        r.Done=r.Left==0;
        r.Spent=r.Elapsed(); r.Reason=r.Done?"":reason;
        Run("BEGIN IMMEDIATE");
        try {
            Run("INSERT OR REPLACE INTO sessions VALUES("+r.Start+",'"+Encode(r)+"')");
            Data.Running=null; Save();Run("COMMIT");
            History.Insert(0,r);
        } catch {Data.Running=r;Run("ROLLBACK");throw;}
    }
    public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}}
 }
}
