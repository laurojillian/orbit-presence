using System.Text.RegularExpressions;
using System.Text.Json.Serialization;

namespace Orbit;

sealed record Template(string Name,string Details,string State,string Scope="Both",int Seconds=0,bool Enabled=true);
sealed record Layout(Template[] Cards,bool Smart=true,int IdleMinutes=3,int HideMinutes=15,int LeadSeconds=8)
{
    internal static readonly string[] Presets=["Orbit classic","Minimal","Developer","Statistics","Official profile"];
    public static Template HistoryCard()=>new("Codex history","Codex · {today_tokens} tokens today","{weekly_tokens} this week · {monthly_tokens} this month","Codex");
    public static Template[] OfficialCards()=>[
        new("Profile streaks","Work + Codex · Streaks","Current {profile_streak} · Best {profile_best_streak}","Codex"),
        new("Profile tokens","Work + Codex · Tokens","{profile_lifetime_tokens} lifetime · {profile_peak_tokens} daily peak","Codex"),
        new("Longest turn","Work + Codex · Longest turn","{profile_longest_turn}","Codex")];
    internal static readonly string[] Scopes=["Both","Codex","ChatGPT"];
    internal static readonly Template AllTime=new("All time","Codex · All time","{session_count} sessions · {lifetime_tokens} tokens","Codex");
    public static Layout Classic()=>new([
        new("Activity","{activity}","{model} · {reasoning} · {project}"),
        new("Current session","Codex · Current session","{session_tokens} tokens · {project}","Codex"),
        new("Token usage","Codex · Token usage","{input_tokens} input · {output_tokens} output","Codex"),
        AllTime,
        new("Today","Codex · Activity","{today_sessions} new today · {folders} folders all time","Codex"),
        new("Tracked time","{app} · Time tracked","{tracked} since setup")]);
    public static Layout Preset(int n)=>n switch{
        1=>new([new("Activity","{activity}","{model} · {reasoning}")]),
        2=>new([new("Activity","{activity}","{project} · {model} · {reasoning}"),
            new("Session","{app} · Current session","{session_tokens} tokens · {elapsed}","Codex",20),
            new("Time tracked","{app} · Time tracked","{tracked} since setup","Both",12)]),
        3=>new([new("Activity","{activity}","{model} · {elapsed}"),
            new("Today","Codex · Today","{today_tokens} tokens tracked · {today_sessions} new sessions","Codex",18),
            Classic().Cards[2],Classic().Cards[3],Classic().Cards[5]]),
        4=>new([Classic().Cards[0],..OfficialCards()]),
        _=>Classic()
    };
    public string? Error(){
        if(Cards==null||Cards.Length is <1 or >16)return "Use between 1 and 16 cards.";
        if(IdleMinutes is <0 or >60||HideMinutes is <0 or >180||Smart&&HideMinutes!=0&&HideMinutes<=IdleMinutes||LeadSeconds is <5 or >30)
            return "Set the hide time later than idle, or use zero to keep sharing.";
        foreach(var c in Cards){
            if(c==null || !Scopes.Contains(c.Scope)||c.Seconds!=0 && c.Seconds is <12 or >120)return "Invalid card scope or duration.";
            if(string.IsNullOrWhiteSpace(c.Name)||c.Name.Length>36||c.Name.Any(char.IsControl))return "Give each card a name of up to 36 characters.";
            if(string.IsNullOrWhiteSpace(c.Details))return $"Enter a first line for “{c.Name}”.";
            if(!Fields.Valid(c.Details)||!Fields.Valid(c.State))return $"Check placeholders and line lengths in “{c.Name}”.";
        }
        if(!Cards.Any(c=>c.Enabled))return "Enable at least one card.";
        return null;
    }
}
sealed record DesignFile(int Version,Layout Layout,bool Rotate,int Interval)
{
    static readonly JsonSerializerOptions Format=new(){WriteIndented=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
    public string Encode()=>JsonSerializer.Serialize(this,Format);
    public static DesignFile Decode(string text){
        var file=JsonSerializer.Deserialize<DesignFile>(text,Format);
        if(file==null||file.Version!=1||file.Layout==null||file.Interval is <12 or >60||file.Layout.Error()!=null)
            throw new InvalidDataException("Invalid Orbit layout");
        return file;
    }
}
sealed class Fields
{
    internal static readonly string[] Keys=["activity","app","model","reasoning","project","elapsed","session_tokens",
        "lifetime_tokens","today_tokens","session_count","today_sessions","input_tokens","output_tokens","tracked","folders",
        "weekly_tokens","monthly_tokens","today_time","weekly_time","streak","favorite_model","project_time","daily_sessions",..ProfileNumbers.Tips.Keys];
    static readonly Regex Token=new(@"\{([a-z_]+)\}",RegexOptions.CultureInvariant);
    public static bool Valid(string? text)=>text!=null && text.Length<=128 && !text.Any(char.IsControl) &&
        Token.Matches(text).All(m=>Keys.Contains(m.Groups[1].Value)) && Token.Replace(text,"").IndexOfAny(['{','}'])<0;
    // Align the stock card with an already shared profile total. Leave saved templates and custom fields intact.
    internal static Template ResolveAllTime(Template t,Options o){
        if(t.Name!=Layout.AllTime.Name||t.Scope!="Codex"||t.Details!=Layout.AllTime.Details||t.State!=Layout.AllTime.State)return t;
        bool profile=o.ProfileStats&&o.Rotate&&(o.Layout??Presence.Default).Cards.Any(card=>
            card.Enabled&&card.Scope!="ChatGPT"&&(card.Details.Contains("{profile_lifetime_tokens}")||card.State.Contains("{profile_lifetime_tokens}")));
        return profile?t with{State="{session_count} local sessions · {profile_lifetime_tokens} profile tokens"}:
            t with{Details="Codex · Local history"};
    }
    internal static bool UsesHistory(Template t)=>Token.Matches(t.Details+" "+t.State).Any(m=>m.Groups[1].Value is "today_tokens" or "weekly_tokens" or "monthly_tokens" or "lifetime_tokens");
    internal static bool NeedsAll(Template t)=>t.Details.Contains("{lifetime_tokens}")||t.State.Contains("{lifetime_tokens}");
    internal static bool NeedsAll(Options o)=>o.Local.NeedTokens(o)||(o.Layout??Presence.Default).Cards.Any(t=>t.Enabled&&t.Scope!="ChatGPT"&&NeedsAll(ResolveAllTime(t,o)));
    internal static bool NeedsMonth(Options o)=>(o.Layout??Presence.Default).Cards.Any(t=>t.Enabled&&t.Scope!="ChatGPT"&&
        (t.Details.Contains("{monthly_tokens}")||t.State.Contains("{monthly_tokens}")));
    internal static bool WantsHistory(Options o,DesktopView v)=>o.Share&&o.Code&&o.Totals&&o.Tokens&&v.Open&&v.Valid&&!v.Private&&
        v.Mode=="Codex"&&(v.Front||o.Background)&&(o.Layout??Presence.Default).Cards.Any(t=>t.Enabled&&t.Scope!="ChatGPT"&&(UsesHistory(ResolveAllTime(t,o))||o.Local.NeedTokens(o)));
    internal static bool UsesProfile(Template t)=>t.Details.Contains("{profile_")||t.State.Contains("{profile_");
    internal static bool WantsProfile(Options o,DesktopView v){
        if(!o.Code||!o.ProfileStats||!o.Totals||!v.Open||!v.Valid||v.Private||v.Mode!="Codex"&&!o.Chat||!v.Front&&!o.Background)return false;
        if(v.Mode=="Codex"&&o.Highlights.CanShow(o)&&(o.Layout??Presence.Default).Cards.Any(t=>t.Enabled&&t.Scope!="ChatGPT"))return true;
        return (o.Layout??Presence.Default).Cards.Any(t=>t.Enabled&&(t.Scope=="Both"||t.Scope==v.Mode)&&UsesProfile(t)&&
            (o.Tokens||Token.Matches(t.Details+" "+t.State).Any(m=>m.Groups[1].Value is "profile_streak" or "profile_best_streak" or "profile_longest_turn")));
    }
    readonly Dictionary<string,string> data=new();
    readonly string mode,icon;
    readonly Options options;
    public readonly Card Primary;
    public Fields(DesktopView v,Stats d,Options o,string activity,string art,long seconds){
        options=o;mode=v.Mode;icon=art;
        bool code=mode=="Codex";
        string model=o.Model?Presence.ModelName(v.Model!=""?v.Model:code?d.Model:""):"";
        string effort=o.Model?Presence.Friendly(v.Effort!=""?v.Effort:code&&v.Model==""?d.Effort:""):"";
        string project=code&&o.Project&&d.Project!=""?Codex.Clean(o.Alias.Trim()==""?d.Project:o.Alias.Trim()):"";
        data["app"]=mode;data["activity"]=activity;
        data["model"]=model;data["reasoning"]=effort;data["project"]=project;
        string Time(long t)=>$"{t/3600}h {t/60%60}m";
        if(o.Timer)data["elapsed"]=seconds<60?"<1 min":Time(seconds);
        long total=code?d.CodeSeconds:d.ChatSeconds;
        if(o.Totals&&total>=60)data["tracked"]=Time(total);
        if(o.Totals&&d.Period is {} metrics){
            if(metrics.TodaySeconds>0)data["today_time"]=Time(metrics.TodaySeconds);
            if(metrics.WeekSeconds>0)data["weekly_time"]=Time(metrics.WeekSeconds);
            if(code&&d.Ok){
                if(metrics.Streak>=0)data["streak"]=Presence.Num(metrics.Streak);
                if(o.Model&&metrics.Favorite!="")data["favorite_model"]=metrics.Favorite;
                if(o.Project&&project!=""&&metrics.ProjectSeconds>0)data["project_time"]=Time(metrics.ProjectSeconds);
                data["daily_sessions"]=Presence.Num(d.Today);
            }
        }
        if(code&&d.Ok){
            if(o.Tokens){
                if(d.Tokens>0)data["session_tokens"]=Presence.Short(d.Tokens);
                if(d.Detail is {Input:>0} u){
                    data["input_tokens"]=Presence.Short(u.Input);
                    data["output_tokens"]=Presence.Short(u.Output);
                }

                if(o.Code&&o.Totals&&!v.Private&&d.HistoryUsage is {} usage){
                    if(usage.Lifetime is long lifetime)data["lifetime_tokens"]=Presence.Short(lifetime);
                    data["today_tokens"]=Presence.Short(usage.Today);
                    data["weekly_tokens"]=Presence.Short(usage.Week);
                    if(usage.Month.HasValue)data["monthly_tokens"]=Presence.Short(usage.Month.Value);
                }
            }
            if(o.Totals&&d.Sessions>0){
                data["session_count"]=Presence.Num(d.Sessions);
                if(d.Today>0||d.Projects>0){
                    data["today_sessions"]=Presence.Num(d.Today);
                    data["folders"]=Presence.Num(d.Projects);
                }
            }
        }
        if(o.Code&&o.ProfileStats&&o.Totals&&!v.Private&&d.Official!=null)
            d.Official.Apply(data,o.Tokens);
        var state=Presence.Join(model,effort,project);
        Primary=new(Limit(activity),Limit(state.Length<2?"Desktop session":state),icon);
    }
    public static string Limit(string line){
        line=line.Trim();
        if(Encoding.UTF8.GetByteCount(line)<=128)return line;
        var b=new StringBuilder();int bytes=0;
        foreach(var r in line.EnumerateRunes()){
            if(bytes+r.Utf8SequenceLength>125)break;
            bytes+=r.Utf8SequenceLength;b.Append(r.ToString());
        }
        return b.ToString().TrimEnd()+"…";
    }
    string Expand(string format){
        List<string> parts=[];
        foreach(string piece in format.Split('·',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)){
            bool missing=false;
            var expanded=Token.Replace(piece,m=>{
                if(data.TryGetValue(m.Groups[1].Value,out var value)&&value.Length>0)return value;
                missing=true;return "";
            }).Trim();
            if(!missing&&expanded.Length>0)parts.Add(expanded);
        }
        return Limit(string.Join(" · ",parts));
    }
    public Card? Render(Template c){
        c=ResolveAllTime(c,options);
        if(c.Scope!="Both"&&c.Scope!=mode||!Valid(c.Details)||!Valid(c.State))return null;
        if(UsesHistory(c)&&!data.ContainsKey("today_tokens")&&!c.Details.Contains("{activity}"))return null;
        // Suppress a profile-only card if its data is missing, including cards with a literal second line.
        if(UsesProfile(c)&&!c.Details.Contains("{activity}")&&!Token.Matches(c.Details+" "+c.State)
            .Any(m=>m.Groups[1].Value.StartsWith("profile_")&&data.ContainsKey(m.Groups[1].Value)))return null;
        // Avoid leaving a statistics card with just a project or a model after redaction.
        var counters=Token.Matches(c.State).Select(m=>m.Groups[1].Value).Where(k=>k.StartsWith("profile_")||k.EndsWith("_tokens")||
            k is "tracked" or "session_count" or "today_sessions" or "folders").ToArray();
        if(counters.Length>0&&!counters.Any(data.ContainsKey)&&!c.Details.Contains("{activity}"))return null;
        string a=Expand(c.Details), b=Expand(c.State);
        if(a.Length<2)return null;
        if(b.Length<2){
            if(c.State.Length!=0 && !c.Details.Contains("{activity}"))return null;
            b="Desktop session";
        }
        return new(a,b,icon);
    }
    public (Card[],int) Choose(Layout layout,Options opts,long elapsed,bool priority){
        if(!layout.Cards.Any(c=>c.Enabled&&(c.Scope=="Both"||c.Scope==mode)))return ([],0);
        if(priority){
            var pinned=layout.Cards.FirstOrDefault(c=>c.Enabled&&c.Details.Contains("{activity}")&&
                (c.Scope=="Both"||c.Scope==mode));
            return ([pinned==null?Primary with{State="Desktop session"}:Render(pinned)??Primary with{State="Desktop session"}],0);
        }
        var cards=new List<Card>();var times=new List<int>();
        foreach(var c in layout.Cards){
            if(!c.Enabled || Render(c) is not Card card)continue;
            cards.Add(card);times.Add(c.Seconds==0?Math.Clamp(opts.Interval,12,60):c.Seconds);
            if(!opts.Rotate)break;
        }
        if(cards.Count==0)return ([],0);
        var position=Math.Max(0,elapsed)%times.Sum();
        int i=0;
        while(i<times.Count-1 && position>=times[i])position-=times[i++];
        return (cards.ToArray(),i);
    }
}

// One local counter, no session IDs or chat content. Count increases observed during this local date.
sealed class DailyCounter
{
    sealed record Reading(string Day,long Previous,long Count);
    readonly string file;
    Reading? old;
    public DailyCounter(string path){
        file=path;
        try{if(File.Exists(path))old=JsonSerializer.Deserialize<Reading>(File.ReadAllText(file));}catch{}
    }
    internal bool Missing(DateOnly date)=>old?.Day!=date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    internal void Align(DateOnly date,DayLog? row){
        var key=date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        if(old==null&&row?.Reading!=true||old?.Day==key&&row==null)return;
        old=new(key,old?.Previous??-1,row?.Reading==true?row.Tokens:0);
        try{Paths.Atomic(file,JsonSerializer.Serialize(old));}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public void Rebase(long value,DateTime day){
        var key=day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        old=new(key,value,old?.Day==key?old.Count:0);
        try{Paths.Atomic(file,JsonSerializer.Serialize(old));}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public void Clear(){
        old=null;
        if(File.Exists(file))File.Delete(file);
    }
    public long Observe(long value,DateTime day){
        var key=day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        if(old?.Day==key&&old.Previous<0){Rebase(value,day);return old.Count;}
        if(old?.Day==key&&old.Previous==value)return old.Count;
        if(old?.Day==key&&value<old.Previous)return old.Count;
        var amount=old?.Day==key?old.Count+(value-old.Previous):0;
        old=new(key,value,amount);
        try{Paths.Atomic(file,JsonSerializer.Serialize(old));}catch(IOException){}catch(UnauthorizedAccessException){}
        return amount;
    }
}

sealed class RotationClock
{
    readonly HighlightQueue queue=new();
    string mode="",session="",focus="";
    long start=-1,quiet=-1,began=-1,until=-1,nextLead=-1,held=-1;
    public Snapshot Step(DesktopView view,Stats data,Options opts,long now,bool changed=false){
        var info=view.Mode=="Codex"&&opts.Details?ActivityInfo.Current(data,DateTime.UtcNow):null;
        var layout=opts.Layout??Presence.Default;
        bool reset=start<0||!view.Open||!view.Valid||view.Private||mode!=view.Mode||view.Mode=="Codex"&&session!=data.Id||now<start;
        if(reset||changed){
            queue.Reset();
            if(reset)start=now;
            began=now;if(reset)quiet=-1;until=nextLead=held=-1;focus="";
            mode=view.Mode;session=data.Id;
        }
        bool active=view.Busy||info?.Active==true;
        if(view.Front||active||!view.Valid||view.Private)quiet=-1;
        else if(quiet<0)quiet=now;
        var key=info?.Icon??(active?"working":"");
        bool live=view.Mode=="Codex"&&opts.Details&&opts.ActivityMode==ActivityMode.Live;
        bool balanced=view.Mode!="Codex"||opts.ActivityMode==ActivityMode.Balanced;
        if(balanced&&layout.Smart && active && key!=focus && now>=nextLead){
            until=now+layout.LeadSeconds;
            nextLead=until+Math.Max(12,opts.Interval);
        }
        focus=key;
        var idleAge=quiet<0?0:now-quiet;
        bool lead=active&&(live||balanced&&layout.Smart&&now<until);
        bool pin=lead||info?.Icon=="waiting"||info is {Active:false}||
                 layout.Smart&&quiet>=0&&idleAge>=layout.IdleMinutes*60L;
        // Pause card time across priority events. A first activity card already covers the intro.
        if(pin&&held<0&&(live||!lead||info?.Icon=="waiting"||until-layout.LeadSeconds>began||
            layout.Cards.FirstOrDefault(c=>c.Enabled&&(c.Scope=="Both"||c.Scope==mode))?.Details.Contains("{activity}")!=true))held=now;
        if(!pin&&held>=0){began+=now-held;held=-1;}
        if(!pin)queue.Advance(now,ref began);
        if(opts.Local.LongSession&&opts.Local.ValidFor(opts)&&opts.Timer&&view.Mode=="Codex"&&now-start>=7200)
            data=data with{Suggestions=[..data.Suggestions??[],new Highlight(9,"Session duration",
                new Card("Codex · "+((now-start)/3600)+"h session","Time since detection","flame"))]};
        var normal=Presence.Build(view,data,opts,start,now-began,idleAge,lead,now);
        return queue.Step(normal,opts,now,pin);
    }
}
