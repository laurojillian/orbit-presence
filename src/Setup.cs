global using System;
global using System.Collections.Generic;
global using System.Linq;
global using System.IO;
global using System.Text;
global using System.Text.Json;
global using System.Text.Json.Nodes;
global using System.Threading;
global using System.Threading.Tasks;
global using System.Diagnostics;
global using System.Globalization;
global using System.Reflection;
using Microsoft.Win32;
using System.Text.RegularExpressions;

namespace Orbit;

record Distribution(string ApplicationId, string AssetBaseUrl, string ApplicationName)
{
    public bool Configured => !string.IsNullOrEmpty(ApplicationId) &&
        Regex.IsMatch(ApplicationId,@"\A[1-9][0-9]{16,19}\z") && ulong.TryParse(ApplicationId,out _);
}
record Options
{
    public LimitDisplay LimitDisplay {get;set;}
    public LimitWindows LimitWindows {get;set;}
    public ActivityMode ActivityMode {get;set;}=ActivityMode.Live;
    public string StatsZone {get;set;}="Windows";
    public Privacy Privacy {get;set;}=new();
    public Profile[]? Profiles {get;set;}
    public int FixedProfile {get;set;}=-1;
    public Theme Theme {get;set;}=new();
    public string ArtUrl { get; set; } = "";
    public Goals Goals {get;set;}=new();
    public SmartLocal Local {get;set;}=new();
    public HighlightSettings Highlights { get; set; }=new();
    public bool BetaUpdates {get;set;}=true;
    public bool AutoUpdates {get;set;}
    public bool ProfileStats { get; set; }
    public bool Share { get; set; }
    public bool Model { get; set; } = true;
    public bool Project { get; set; }
    public bool Details { get; set; } = true;
    public string Alias { get; set; } = "";
    public bool Totals { get; set; } = true;
    public bool Tokens { get; set; } = true;
    public bool Rotate { get; set; } = true;
    public Layout? Layout { get; set; }
    public int Interval { get; set; } = 15;
    public bool Animate { get; set; } = true;
    public bool Art { get; set; } = true;
    public bool Background { get; set; } = true;
    public bool Timer { get; set; } = true;
    public bool Idle { get; set; } = true;
    public bool Code { get; set; } = true;
    public bool Chat { get; set; } = true;
    public string ActualArt => (ArtUrl.Trim().Length>0 ? ArtUrl.Trim() : Paths.Release.AssetBaseUrl).TrimEnd('/');
    public bool UrlOK => ActualArt.Length == 0 || (Uri.TryCreate(ActualArt,UriKind.Absolute,out var u) &&
        u.Scheme=="https" && !u.IsLoopback && u.Query=="" && u.Fragment=="" && u.UserInfo=="" && ActualArt.Length<220);
}
static class Paths
{
    public static string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrbitPresence");
    public static string Codex=Environment.GetEnvironmentVariable("CODEX_HOME") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
    public static string Config=>Path.Combine(Home,"settings.json");
    public static string Signals=>Path.Combine(Home,"signals");
    public static string Hooks=>Path.Combine(Codex,"hooks.json");
    public static string Exe=>Path.Combine(Home,"OrbitPresence.exe");
    public static bool Installed => string.Equals(Environment.ProcessPath,Exe,StringComparison.OrdinalIgnoreCase);
    public static Stream Resource(string file)
    {
        var asm=Assembly.GetExecutingAssembly();
        return asm.GetManifestResourceStream(asm.GetManifestResourceNames().Single(s=>s.EndsWith("."+file,StringComparison.Ordinal)))!;
    }
    public static readonly Distribution Release=JsonSerializer.Deserialize<Distribution>(Resource("project.json"))!;
    public static Options Load()
    {
        if(!File.Exists(Config))return new();
        return ReadOptions(Config);
    }
    public static Options ReadOptions(string path){
        var o=JsonSerializer.Deserialize<Options>(File.ReadAllText(path))??throw new InvalidDataException();
        if(!Enum.IsDefined(o.LimitDisplay)||!Enum.IsDefined(o.LimitWindows)){
            o.LimitDisplay=LimitDisplay.Off;o.LimitWindows=LimitWindows.Both;
        }
        if(!Enum.IsDefined(o.ActivityMode))o.ActivityMode=ActivityMode.Live;
        o.Local??=new();if(o.Goals?.Valid()!=true)o.Goals=new();
        if(o.Highlights?.Valid()!=true)o.Highlights=new();
        if(o.Layout?.Error()!=null||!ProfileRouter.Valid(o)||o.Privacy?.Valid()!=true)
            return o with{Layout=null,Share=false,Theme=new(),Profiles=null,FixedProfile=-1,Privacy=new()};
        // Discard legacy cross-pack and identity assignments before any profile can use them.
        o.Theme=o.Theme.WithPack(o.Theme.Pack);
        o.Profiles=o.Profiles?.Select(p=>p with{Theme=p.Theme.WithPack(p.Theme.Pack)}).ToArray();
        return o;
    }
    public static void Atomic(string dest,string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        string tmp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(tmp,content,new UTF8Encoding(false)); File.Move(tmp,dest,true);}
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    public static void Save(Options o)=>Atomic(Config,JsonSerializer.Serialize(o,new JsonSerializerOptions{WriteIndented=true,IgnoreReadOnlyProperties=true}));
    const string RegKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool Startup => (Registry.CurrentUser.OpenSubKey(RegKey)?.GetValue("OrbitPresence") as string)?.Contains(Exe,StringComparison.OrdinalIgnoreCase)==true;
    public static void AutoStart(bool on)
    {
        using var key=Registry.CurrentUser.CreateSubKey(RegKey);
        if(on)key.SetValue("OrbitPresence","\""+Exe+"\" --tray");else key.DeleteValue("OrbitPresence",false);
    }
    public static void ExtractArt()
    {
        string art=Path.Combine(Home,"Assets");
        Directory.CreateDirectory(art);
        foreach(var x in ActivityInfo.Icons)
        foreach(var ext in new[]{".gif",".png"}){
            string file=x+ext;
            using var src=Resource(file);
            using var dest=File.Create(Path.Combine(art,file));
            src.CopyTo(dest);
        }
        foreach(string name in Theme.Files.Where(x=>x.Contains('-'))){
            using var src=Resource(name+".gif");
            using var dest=File.Create(Path.Combine(art,name+".gif"));
            src.CopyTo(dest);
        }
    }
    public static void RemoveIntegration(Options settings,Action<bool> startup){
        if(File.Exists(Hooks))HookManager.Set(false);
        startup(false);
        Save(settings with{Share=false,AutoUpdates=false});
    }
    public static void Install(Action<bool>? startup=null)
    {
        if(!Installed&&File.Exists(Exe)){Upgrade.Replace(Environment.ProcessPath!);return;}
        Directory.CreateDirectory(Home);
        if(!Installed){
            var temp=Exe+".install";
            File.Copy(Environment.ProcessPath!,temp,true);
            File.Move(temp,Exe,true);
        }
        ExtractArt();
        if(!File.Exists(Config))Save(Load());
        (startup??AutoStart)(true);
        if(Directory.Exists(Codex))HookManager.Set(true);
    }
}
static class HookManager
{
    public static readonly string[] Events={"SessionStart","UserPromptSubmit","PreToolUse","PostToolUse","PermissionRequest","SubagentStart","SubagentStop","PreCompact","PostCompact","Stop","Interrupt","SessionEnd"};
    static string Legacy=>"\""+Paths.Exe.Replace('\\','/')+"\" --hook";
    static string Command {
        get {
            string path=Paths.Exe.Replace('\\','/');
            if(Regex.IsMatch(path,@"^[A-Za-z]:/[\w./-]+$"))return path+" --hook";
            if(path.IndexOfAny(new[]{'%','!','^','`','$','&','|','<','>'})>=0)
                throw new IOException("The Windows profile path contains an unsupported character. Orbit could not safely set up the hooks.");
            return "cmd.exe /d /c call "+Legacy;
        }
    }
    static JsonObject Read()=> File.Exists(Paths.Hooks)
        ? JsonNode.Parse(File.ReadAllText(Paths.Hooks),null,new JsonDocumentOptions{AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip})!.AsObject() : new();
    static bool Own(JsonNode? n)=>n?["command"]?.ToString()==Command||n?["command"]?.ToString()==Legacy;
    public static int Count()
    {
        try{var h=Read()["hooks"];return Events.Count(name=>h?[name]?.AsArray().Any(g=>g?["hooks"]?.AsArray().Any(Own)==true)==true);}
        catch{return -1;}
    }
    public static void Set(bool enabled)
    {
        if(!Directory.Exists(Paths.Codex))throw new IOException("Orbit couldn’t find the Codex folder.");
        if(!enabled && !File.Exists(Paths.Hooks))return;
        var before=File.Exists(Paths.Hooks)?File.ReadAllText(Paths.Hooks):null;
        var root=Read();
        root["hooks"]??=new JsonObject();
        var hooks=root["hooks"]!.AsObject();
        bool changed=false;
        foreach(string evt in Events){
            if(hooks[evt]==null&&!enabled)continue;
            hooks[evt]??=new JsonArray();
            var groups=hooks[evt]!.AsArray();
            bool present=false;
            foreach(var group in groups.ToArray()){
                if(group?["hooks"] is not JsonArray actions)continue;
                bool touched=false;
                foreach(var action in actions.Where(Own).ToArray()){
                    present=true;
                    if(enabled && action!["command"]!.ToString()!=Command){action["command"]=Command;changed=true;}
                    if(!enabled){actions.Remove(action);changed=true;touched=true;}
                }
                if(!enabled && actions.Count==0 && touched)groups.Remove(group);
            }
            if(enabled&&!present){
                groups.Add(new JsonObject{["hooks"]=new JsonArray(new JsonObject{
                    ["type"]="command",["command"]=Command,["async"]=true,["timeout"]=3
                })});
                changed=true;
            }
            if(!enabled&&groups.Count==0&&present)hooks.Remove(evt);
        }
        if(!changed)return;
        if(before!=(File.Exists(Paths.Hooks)?File.ReadAllText(Paths.Hooks):null))throw new IOException("Another app changed hooks.json. Please try again.");
        if(before!=null)File.Copy(Paths.Hooks,Paths.Hooks+"."+DateTime.UtcNow.Ticks+".orbit.bak");
        Paths.Atomic(Paths.Hooks,root.ToJsonString(new JsonSerializerOptions{WriteIndented=true}));
    }
    public static void Receive(Stream input)
    {
        // Only consume the documented, bounded event envelope. Never persist raw hook input.
        using var buf=new MemoryStream();
        var chunk=new byte[16384];
        int n;
        while((n=input.Read(chunk))!=0){if(buf.Length+n>2097152)return;buf.Write(chunk,0,n);}
        using var doc=JsonDocument.Parse(buf.ToArray());
        var root=doc.RootElement;
        string ReadKey(string key)=>root.TryGetProperty(key,out var prop)&&prop.ValueKind==JsonValueKind.String ? prop.GetString()! : "";
        var evt=ReadKey("hook_event_name");
        var id=ReadKey("session_id");
        if(!Events.Contains(evt)||!Guid.TryParseExact(id,"D",out var guid))return;
        var action=ActivityInfo.Classify(evt,ReadKey("tool_name"),root);
        HookInbox.Publish(guid,action);
    }
}
