using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Text.RegularExpressions;

namespace Orbit;

record DesktopView(bool Open=false,bool Front=false,string Mode="",string Model="",string Effort="",bool Busy=false,bool Private=false,bool Valid=false);
static class Desktop
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle,out uint id);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr handle);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr handle);
    public static bool Running()
    {
        var ps=Process.GetProcessesByName("ChatGPT");
        try{return ps.Any(p=>p.MainWindowHandle!=IntPtr.Zero);}finally{foreach(var p in ps)p.Dispose();}
    }
    public static DesktopView Read()
    {
        GetWindowThreadProcessId(GetForegroundWindow(),out var fore);
        var ps=Process.GetProcessesByName("ChatGPT");
        try{
            var p=ps.Where(x=>x.MainWindowHandle!=IntPtr.Zero).OrderByDescending(x=>x.Id==fore).FirstOrDefault();
            if(p==null)return new();
            var hwnd=p.MainWindowHandle;
            bool front=p.Id==fore;
            if(IsIconic(hwnd)||!IsWindowVisible(hwnd))return new(true,false);
            var root=AutomationElement.FromHandle(hwnd);
            // Restrict selection to the mode button and the controls beside the composer.
            var buttons=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button));
            string mode="",model="",effort="";
            bool busy=false,priv=false;
            foreach(AutomationElement b in buttons){
                if(b.Current.IsOffscreen)continue;
                var name=b.Current.Name??"";
                var m=Regex.Match(name,@"^(?:Modus wechseln, aktueller Modus|Switch mode, current mode|Switch mode|Switch modes, current mode):\s*(ChatGPT|Codex)$",RegexOptions.IgnoreCase);
                if(m.Success){mode=m.Groups[1].Value.Equals("Codex",StringComparison.OrdinalIgnoreCase)?"Codex":"ChatGPT";}
                if(name is "Temporärer Chat" or "Temporary chat"){
                    priv=b.GetCurrentPropertyValue(TogglePattern.ToggleStateProperty,true) is ToggleState.On ||
                         b.GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty,true) is true;
                }
                if(Regex.IsMatch(name,@"^(Exit temporary chat|Temporären Chat beenden|Temporären Chat verlassen)",RegexOptions.IgnoreCase))priv=true;
            }
            var edits=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
            foreach(AutomationElement e in edits){
                if(e.Current.IsOffscreen)continue;
                var group=TreeWalker.ControlViewWalker.GetParent(e);
                if(group==null)continue;
                var row=group.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button)).Cast<AutomationElement>().Where(b=>!b.Current.IsOffscreen).ToList();
                if(row.Count>22||!row.Any(b=>Regex.IsMatch(b.Current.Name??"", @"^(Diktieren|Dictate|Dateien und mehr hinzufügen|Add files|Sprachchat starten|Start voice|ChatGPT-Modell auswählen|Choose ChatGPT model|Select ChatGPT model|Berechtigungen ändern|Change permissions)",RegexOptions.IgnoreCase))) continue;
                busy=row.Any(b=>Regex.IsMatch(b.Current.Name??"", @"^(Stoppen|Stop|Stop generating|Generierung stoppen|Antwort stoppen|Stop streaming)$",RegexOptions.IgnoreCase));
                foreach(var b in row){
                    string s=b.Current.Name??"";
                    if(Regex.IsMatch(s,@"^(ChatGPT-Modell auswählen|Select ChatGPT model|Choose ChatGPT model|Select model|Modell auswählen|ChatGPT model selector)$",RegexOptions.IgnoreCase)){
                        s=string.Join(" ",b.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text)).Cast<AutomationElement>().Select(x=>x.Current.Name));
                    }
                    var result=ParseModel(s);
                    if(result.Item1!=""){(model,effort)=result;break;}
                }
                if(mode=="" && row.Any(b=>b.Current.Name is "Berechtigungen ändern" or "Change permissions"))mode="Codex";
                if(mode=="" && row.Any(b=>b.Current.Name is "ChatGPT-Modell auswählen" or "Select ChatGPT model" or "Choose ChatGPT model"))mode="ChatGPT";
                break;
            }
            return new(true,front,mode,model,effort,busy,priv,mode!="");
        }finally{foreach(var p in ps)p.Dispose();}
    }
    public static (string,string) ParseModel(string s)
    {
        s=Regex.Replace(s.Replace('‑','-'),@"[\s·]+"," ").Trim();
        var m=Regex.Match(s,@"^(?:GPT[- ]?)?(\d+(?:\.\d+)?(?: (?:Astra|Sol|Luna|Terra|Mini|Pro|Nano|Codex|Work)){0,2}|Standard|Auto|Default|Instant)(?: (Sehr hoch|Extra hoch|Hoch|Niedrig|Mittel|Erweitert|Pro|Ultra|High|Extra High|Low|Medium|Light|Max|Instant|Thinking|Extended|Standard|Fast|Schnell))?$",RegexOptions.IgnoreCase);
        if(!m.Success)return ("","");
        var label=m.Groups[1].Value;
        return (char.IsDigit(label[0])?"GPT-"+label:label,m.Groups[2].Value);
    }
}
sealed class Database:IDisposable
{
    const string Lib="winsqlite3.dll";
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_open_v2(byte[] path,out IntPtr d,int flags,IntPtr vfs);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_close(IntPtr d);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_busy_timeout(IntPtr d,int ms);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_prepare_v2(IntPtr d,byte[] sql,int length,out IntPtr stmt,IntPtr tail);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_column_text(IntPtr stmt,int col);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_column_count(IntPtr stmt);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_finalize(IntPtr stmt);
    IntPtr db;
    public Database(string file){
        if(!File.Exists(file))throw new FileNotFoundException();
        if(sqlite3_open_v2(Encoding.UTF8.GetBytes(file+"\0"),out db,1,IntPtr.Zero)!=0){Dispose();throw new IOException("Unable to open the local database.");}
        sqlite3_busy_timeout(db,220);
    }
    public List<string[]> Query(string sql)
    {
        if(sqlite3_prepare_v2(db,Encoding.UTF8.GetBytes(sql+"\0"),-1,out var stmt,IntPtr.Zero)!=0)throw new IOException("Unrecognized database format.");
        var rows=new List<string[]>();
        try{
            int rc;
            while((rc=sqlite3_step(stmt))==100){
                var row=new string[sqlite3_column_count(stmt)];
                for(int i=0;i<row.Length;i++)row[i]=Marshal.PtrToStringUTF8(sqlite3_column_text(stmt,i))??"";
                rows.Add(row);
            }
            if(rc!=101)throw new IOException("The database is busy. Please try again.");
        }finally{sqlite3_finalize(stmt);}
        return rows;
    }
    public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}}
}
record Usage(long Total=0,long Input=0,long Cached=0,long Output=0,long Reason=0);
record Stats(int Sessions=0,long Lifetime=0,int Projects=0,int Today=0,string Id="",string Project="",string Model="",string Effort="",long Tokens=0,Usage? Detail=null,bool Ok=false,string Hook="",DateTime LastHook=default,long ChatSeconds=0,long CodeSeconds=0,long TodayTokens=-1,string WorkingDirectory="",PeriodData? Period=null,ProfileNumbers? Official=null,Highlight[]? Suggestions=null,CodexPeriods? HistoryUsage=null);
static class Codex
{
    public static long Number(string s)=>long.TryParse(s,out var n)?n:0;
    public static string Pretty(string slug)
    {
        var parts=slug.Split('-');
        if(parts.Length<2||parts[0]!="gpt")return "";
        return Desktop.ParseModel("GPT-"+parts[1]+" "+string.Join(" ",parts.Skip(2).Select(v=>CultureInfo.InvariantCulture.TextInfo.ToTitleCase(v)))).Item1;
    }
    public static string Clean(string s)=>new(s.Where(c=>!char.IsControl(c)&&!char.IsSurrogate(c)&&c!='\\'&&c!='/'&&c!='@').Take(52).ToArray());
    public static string Folder(string cwd)
    {
        if(string.IsNullOrEmpty(cwd)||Regex.IsMatch(cwd,@"[\\/]Codex[\\/]\d{4}-\d\d-\d\d[\\/]", RegexOptions.IgnoreCase))return "";
        return Clean(Path.GetFileName(cwd.TrimEnd('\\','/')));
    }
    public static Usage? ReadUsage(string path)
    {
        try{
            path=Path.GetFullPath(path.StartsWith(@"\\?\")?path[4..]:path);
            if(!path.StartsWith(Path.GetFullPath(Paths.Codex)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||!path.EndsWith(".jsonl"))return null;
            using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            int size=(int)Math.Min(f.Length,512*1024);
            f.Seek(-size,SeekOrigin.End);
            byte[] buf=new byte[size];f.ReadExactly(buf);
            var all=buf.AsSpan();
            while(all.Length>0){
                int pos=all.LastIndexOf((byte)10);
                var line=all[(pos+1)..];
                all=all[..Math.Max(0,pos)];
                if(line.Length<30||line.Length>65536) continue;
                var head=line[..Math.Min(132,line.Length)];
                bool usage=head.IndexOf("\"token_usage_record\""u8)>=0;
                if(!usage&&head.IndexOf("\"token_count\""u8)<0)continue;
                try{
                    using var doc=JsonDocument.Parse(line.ToArray());
                    var p=doc.RootElement.GetProperty("payload");
                    var d=usage?p.GetProperty("thread_token_usage"):p.GetProperty("info").GetProperty("total_token_usage");
                    long Read(string k)=>d.TryGetProperty(k,out var v)&&v.TryGetInt64(out long n)?n:0;
                    return new(Read("total_tokens"),Read("input_tokens"),Read("cached_input_tokens"),Read("output_tokens"),Read("reasoning_output_tokens"));
                }catch{continue;}
            }
        }catch{}
        return null;
    }
    static string cached="";static Usage? recent;
    public static Stats Read(TimeZoneInfo? calendar=null)
    {
        string sid="",project="";
        try{
            using var nav=new Database(Path.Combine(Paths.Codex,".codex-global-state.sqlite"));
            var data=nav.Query("SELECT key,value FROM settings WHERE key IN ('desktop-last-route-v1','thread-project-assignments','local-projects')").ToDictionary(r=>r[0],r=>r[1]);
            if(data.TryGetValue("desktop-last-route-v1",out var raw)){
                var route=JsonNode.Parse(raw);
                string url=route is JsonObject ? route["route"]?.ToString()??"" : route?.ToString()??"";
                if(url.StartsWith("/local/")&&Guid.TryParse(url.Split('/')[2],out var id))sid=id.ToString();
            }
            if(sid!=""&&data.TryGetValue("thread-project-assignments",out var assignments)&&data.TryGetValue("local-projects",out var projects)){
                var key=JsonNode.Parse(assignments)?[sid]?["projectId"]?.ToString();
                if(key!=null)project=Clean(JsonNode.Parse(projects)?[key]?["name"]?.ToString()??"");
            }
        }catch{}
        try{
            using var db=new Database(Path.Combine(Paths.Codex,"state_5.sqlite"));
            const string filter="originator='Codex Desktop' AND agent_path IS NULL AND (source='vscode' OR source='cli')";
            var total=db.Query("SELECT count(*),sum(tokens_used),count(distinct case when cwd not like '%\\Codex\\____-__-__\\%' then cwd end),sum(created_at>="+(calendar??TimeZoneInfo.Local).StartOfDay(DateTimeOffset.UtcNow)+") FROM threads WHERE "+filter)[0];
            var row=sid.Length>0?db.Query($"SELECT tokens_used,cwd,model,reasoning_effort,rollout_path FROM threads WHERE id='{sid}' AND {filter}").FirstOrDefault():null;
            var t=row==null?0:Number(row[0]);
            Usage? detail=null;
            if(row!=null){
                if(project=="")project=Folder(row[1]);
                var ck=sid+"-"+t;
                if(ck!=cached){cached=ck;recent=ReadUsage(row[4]);}
                detail=recent;
            }
            var selected=Signal.Read(row==null?"":sid);
            long best=Math.Max(t,detail?.Total??0);
            return new((int)Number(total[0]),Number(total[1])+best-t,(int)Number(total[2]),(int)Number(total[3]),row==null?"":sid,row==null?"":project,Pretty(row?[2]??""),row?[3]??"",best,detail,true,selected.Key,selected.Utc,WorkingDirectory:row?[1]??"");
        }catch{return new();}
    }
}
