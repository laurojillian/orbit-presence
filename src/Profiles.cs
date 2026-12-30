namespace Orbit;

sealed record Theme(string Pack="original",Dictionary<string,string>? Overrides=null)
{
    internal static readonly string[] Packs=["original","neon","solar","monochrome","cosmic","minimal","supernova","cyberpunk","blackhole"];
    internal static readonly string[] Names=["Orbit Original","Neon","Solar","Monochrome","Cosmic","Minimal","Supernova","Cyberpunk","Black Hole"];
    public static string File(string pack,string icon)=>pack=="original"?icon:pack+"-"+icon;
    public static IEnumerable<string> Files=>Packs.SelectMany(p=>ActivityInfo.Icons.Select(k=>File(p,k)));
    public bool Valid()=>Packs.Contains(Pack)&&(Overrides==null||Overrides.All(kv=>ActivityInfo.Icons.Contains(kv.Key)&&Files.Contains(kv.Value)));
    // Existing settings store full asset names. Only accept artwork belonging to this pack.
    public string Symbol(string status){
        if(Overrides?.GetValueOrDefault(status) is not string file)return status;
        string symbol=file[(file.IndexOf('-')+1)..];
        return ActivityInfo.Icons.Contains(symbol)&&File(Pack,symbol)==file?symbol:status;
    }
    public string Asset(string status)=>File(Pack,Symbol(status));
    public Theme WithPack(string pack){
        var next=new Dictionary<string,string>();
        foreach(var status in ActivityInfo.Icons){
            string icon=Symbol(status);
            if(icon!=status)next[status]=File(pack,icon);
        }
        return new(pack,next.Count>0?next:null);
    }
    public Theme SetSymbol(string status,string? icon){
        var map=Overrides==null?new Dictionary<string,string>():new(Overrides);
        if(icon==null||icon==status)map.Remove(status);else map[status]=File(Pack,icon);
        return this with{Overrides=map.Count>0?map:null};
    }
    public static string Local(Options o,string icon)=>o.Animate?o.Theme.Asset(icon):ActivityInfo.StaticIcon(icon);
}

sealed record Rule(string App="Both",string Project="",int Minutes=0,string From="",string To="")
{
    static bool Time(string value,out TimeOnly time)=>TimeOnly.TryParseExact(value,"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out time);
    public bool Valid()=>Layout.Scopes.Contains(App)&&Minutes is >=0 and <=1440&&Project!=null&&Project.Length<=512&&!Project.Any(char.IsControl)&&
        (From==""&&To==""||Time(From,out var a)&&Time(To,out var b)&&a!=b);
    public bool Matches(DesktopView v,Stats stats,long elapsed,DateTime local){
        if(!v.Valid||v.Private||!v.Open||App!="Both"&&App!=v.Mode||elapsed<Minutes*60L)return false;
        if(Project.Length>0){
            if(v.Mode!="Codex")return false;
            static string Norm(string text)=>text.Trim().Replace('/','\\').TrimEnd('\\');
            string target=Norm(Project),path=Norm(stats.WorkingDirectory);
            if(path.StartsWith(@"\\?\"))path=path[4..];
            if(target==""||!target.Equals(stats.Project,StringComparison.OrdinalIgnoreCase)&&
                !target.Equals(Path.GetFileName(path),StringComparison.OrdinalIgnoreCase)&&
                !target.Equals(path,StringComparison.OrdinalIgnoreCase)&&!path.StartsWith(target+"\\",StringComparison.OrdinalIgnoreCase))return false;
        }
        if(From=="")return true;
        return Time(From,out var start)&&Time(To,out var end)&&TimeOnly.FromDateTime(local).IsBetween(start,end);
    }
}

sealed record Profile(string Name,Rule Rule,DesignFile Design,Theme Theme,bool Enabled=false,bool Hide=false,
    bool Model=true,bool Details=true,bool Project=true,bool Tokens=true,bool Totals=true,bool Timer=true,bool Art=true,bool Animate=true,string Alias="")
{
    public Options Apply(Options o)=>o with{
        Local=new(),Layout=Design.Layout,Rotate=Design.Rotate,Interval=Design.Interval,Theme=Theme,
        Model=o.Model&&Model,Details=o.Details&&Details,Project=o.Project&&Project,Tokens=o.Tokens&&Tokens,
        Totals=o.Totals&&Totals,Timer=o.Timer&&Timer,Art=o.Art&&Art,Animate=o.Animate&&Animate,
        Alias=o.Alias.Length>0?o.Alias:Alias,Share=o.Share&&!Hide
    };
    public bool Valid()=>!string.IsNullOrWhiteSpace(Name)&&Name.Length<=28&&!Name.Any(char.IsControl)&&!Name.Equals("Default",StringComparison.OrdinalIgnoreCase)
        &&Rule!=null&&Rule.Valid()&&Design is {Version:1,Interval:>=12 and <=60,Layout:not null}&&Design.Layout.Error()==null
        &&Theme!=null&&Theme.Valid()&&Alias!=null&&Alias.Length<=52;
    public static Profile[] Examples(){
        Profile P(string name,Rule rule,int preset,string pack,bool hide=false)=>new(name,rule,new(1,Layout.Preset(preset),true,15),new(pack),Hide:hide);
        return [
            P("Private",new("Codex","Private"),1,"minimal",true),
            P("Night Shift",new(From:"22:00",To:"06:00"),1,"cosmic"),
            P("Statistics",new("Codex",Minutes:30),3,"solar"),
            P("Developer",new("Codex"),2,"neon"),
            P("Casual",new("ChatGPT"),1,"minimal")
        ];
    }
}

sealed class ProfileRouter
{
    string mode="",id="";
    long since=-1;
    public static bool Valid(Options opts)=>opts.Theme!=null&&opts.Theme.Valid()&&opts.Profiles is not {Length:>16}
        &&(opts.Profiles??[]).All(p=>p!=null&&p.Valid())
        &&(opts.Profiles??[]).Select(p=>p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==(opts.Profiles?.Length??0)
        &&opts.FixedProfile>=-1&&opts.FixedProfile<=(opts.Profiles?.Length??0);
    public Profile? Pick(Options opts,DesktopView view,Stats data,long now,DateTime local){
        if(since<0||now<since||!view.Open||!view.Valid||view.Private||mode!=view.Mode||view.Mode=="Codex"&&id!=data.Id){
            since=now;mode=view.Mode;id=data.Id;
        }
        var profiles=opts.Profiles??[];
        bool Match(Profile p)=>p.Enabled&&p.Rule.Matches(view,data,now-since,local);
        // Never allow manual selection or a broad rule to override a matching privacy rule.
        var hidden=profiles.FirstOrDefault(p=>p.Hide&&Match(p));
        if(hidden==null&&view.Mode=="Codex"&&(!data.Ok||data.Id==""))
            hidden=profiles.FirstOrDefault(p=>p.Enabled&&p.Hide&&p.Rule.Project!=""&&
                (p.Rule with{Project=""}).Matches(view,data,now-since,local));
        if(hidden!=null)return hidden;
        if(opts.FixedProfile>=0)return opts.FixedProfile==0?null:profiles[opts.FixedProfile-1];
        return profiles.FirstOrDefault(Match);
    }
}

