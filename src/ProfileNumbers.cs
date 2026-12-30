namespace Orbit;

// Keep daily history inside Analytics. Only aggregate values reach card rendering.
sealed record ProfileNumbers(long? Streak,long? Best,long? Lifetime,long? Peak,long? Turn,
    long? Today,long? Week,long? Month,long? Last,DateOnly? LastDate,DateOnly? PeakDate)
{
    internal static readonly Dictionary<string,string> Tips=new(){
        ["profile_streak"]="Current streak",["profile_best_streak"]="Longest streak",
        ["profile_lifetime_tokens"]="Lifetime tokens",["profile_peak_tokens"]="Peak daily tokens",
        ["profile_longest_turn"]="Longest running turn",["profile_today_tokens"]="Today’s reported tokens",
        ["profile_week_tokens"]="Reported tokens since Monday",["profile_month_tokens"]="Reported tokens this month",
        ["profile_last_tokens"]="Latest reported daily tokens",["profile_last_date"]="Latest reported date",
        ["profile_peak_date"]="First reported peak date"
    };
    public static readonly ProfileNumbers Sample=new(8,34,2145340000,42050000,15773,145000,8650000,28100000,145000,new(2026,6,19),new(2026,4,8));
    public static ProfileNumbers From(AccountUsage usage,DateOnly today){
        var last=usage.Days.Keys.Max(d=>(DateOnly?)d);
        var peak=usage.Days.Where(d=>d.Value==usage.Peak).Min(d=>(DateOnly?)d.Key);
        return new(usage.Current,usage.Longest,usage.Lifetime,usage.Peak,usage.Turn,
            usage.Total(today,today),usage.Total(today.AddDays(-(((int)today.DayOfWeek+6)%7)),today),
            usage.Total(new(today.Year,today.Month,1),today),last.HasValue?usage.Days[last.Value]:null,last,peak);
    }
    public void Apply(Dictionary<string,string> data,bool tokens){
        string Days(long v)=>Presence.Num(v)+(v==1?" day":" days");
        if(Streak is long s)data["profile_streak"]=Days(s);
        if(Best is long b)data["profile_best_streak"]=Days(b);
        if(Turn is long t)data["profile_longest_turn"]=$"{t/3600}h {t/60%60:00}m {t%60:00}s";
        if(!tokens)return;
        void Count(string key,long? value){if(value.HasValue)data[key]=Presence.Short(value.Value);}
        Count("profile_lifetime_tokens",Lifetime); Count("profile_peak_tokens",Peak);
        Count("profile_today_tokens",Today); Count("profile_week_tokens",Week);
        Count("profile_month_tokens",Month); Count("profile_last_tokens",Last);
        if(LastDate.HasValue)data["profile_last_date"]=LastDate.Value.ToString("MMM d, yyyy",CultureInfo.InvariantCulture);
        if(PeakDate.HasValue)data["profile_peak_date"]=PeakDate.Value.ToString("MMM d, yyyy",CultureInfo.InvariantCulture);
    }
}

// One asynchronous read shared between Analytics, the editor and the tray assistant.
// Readers opt in independently and release their demand when hidden or ineligible.
sealed class ProfileFeed
{
    internal sealed record State(AccountUsage? Data=null,bool Loading=false,string Error="");
    readonly object gate=new();
    readonly Func<CancellationToken,Task<AccountUsage>> read;
    State current=new();
    bool window,rotation,closed;
    long next;
    CancellationTokenSource? active;
    public ProfileFeed(Func<CancellationToken,Task<AccountUsage>>? source=null){read=source??AccountReader.Read;}
    public State Request(bool ui,bool enabled,bool refresh=false){
        lock(gate){
            if(closed)return new();
            if(ui)window=enabled;else rotation=enabled;
            if(!window&&!rotation){
                active?.Cancel();active=null;next=0;
                if(current.Data!=null||current.Loading||current.Error!="")current=new();
            }else if(enabled&&active==null&&(refresh||Environment.TickCount64>=next)){
                var token=active=new CancellationTokenSource();
                current=new(current.Data,true);
                _=Task.Run(()=>Fetch(token));
            }
            return enabled?current:new();
        }
    }
    async Task Fetch(CancellationTokenSource request){
        State result;
        try{result=new(await read(request.Token).ConfigureAwait(false));}
        catch(Exception ex){result=new(Error:ex is FileNotFoundException?"Codex app not found":"Profile unavailable");}
        lock(gate){
            if(active==request){
                active=null;current=result;
                next=Environment.TickCount64+(result.Data==null?120000:600000);
            }
            request.Dispose();
        }
    }
    public void Stop(){
        lock(gate){closed=true;active?.Cancel();active=null;current=new();}
    }
}
