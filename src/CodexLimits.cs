namespace Orbit;

enum LimitDisplay { Off, Local, Text, Buttons, Both }
enum LimitWindows { Both, FiveHours, Week }

sealed record Remaining(int Percent,long? Reset){
    public bool Expired(long now)=>Reset.HasValue&&Reset.Value<=now;
}

// Only the Codex bucket and its exact durations are relevant. The weekly window
// can be primary, and neither slot guarantees a particular duration.
sealed record CodexLimits(Remaining? Five,Remaining? Week){
    public static readonly CodexLimits Sample=new(new(82,null),new(68,null));
    public static readonly CodexLimits Empty=new(null,null);
    public static CodexLimits Parse(JsonElement result){
        if(result.ValueKind!=JsonValueKind.Object)throw new InvalidDataException();
        JsonElement bucket;
        if(result.TryGetProperty("rateLimitsByLimitId",out var byId)&&byId.ValueKind==JsonValueKind.Object&&byId.EnumerateObject().Any()){
            if(!byId.TryGetProperty("codex",out bucket))return Empty;
        }else if(!result.TryGetProperty("rateLimits",out bucket))return Empty;
        if(bucket.ValueKind!=JsonValueKind.Object)return Empty;
        if(bucket.TryGetProperty("limitId",out var id)&&id.ValueKind!=JsonValueKind.Null&&id.ToString()!="codex")return Empty;
        Remaining? five=null,week=null;
        foreach(string name in new[]{"primary","secondary"}){
            if(!bucket.TryGetProperty(name,out var w)||w.ValueKind!=JsonValueKind.Object||
               !w.TryGetProperty("windowDurationMins",out var duration)||duration.ValueKind!=JsonValueKind.Number||
               !duration.TryGetInt32(out int minutes)||minutes is not (300 or 10080)||
               !w.TryGetProperty("usedPercent",out var used)||used.ValueKind!=JsonValueKind.Number||
               !used.TryGetDecimal(out decimal pct)||pct<0||pct>100)continue;
            long? reset=null;
            if(w.TryGetProperty("resetsAt",out var r)&&r.ValueKind!=JsonValueKind.Null){
                if(r.ValueKind!=JsonValueKind.Number||!r.TryGetInt64(out long stamp)||stamp is <0 or >253402300799)continue;
                reset=stamp;
            }
            var value=new Remaining((int)Math.Round(100-pct,MidpointRounding.AwayFromZero),reset);
            if(minutes==300)five=value;else week=value;
        }
        return new(five,week);
    }
    public bool Expired(long now)=>Five?.Expired(now)==true||Week?.Expired(now)==true;
    public CodexLimits Current(long now,LimitWindows windows)=>new(
        windows==LimitWindows.Week||Five?.Expired(now)==true?null:Five,
        windows==LimitWindows.FiveHours||Week?.Expired(now)==true?null:Week);
    public bool Any=>Five!=null||Week!=null;
    public string[] Labels(){
        List<string> labels=[];
        if(Five!=null)labels.Add($"5h {Five.Percent}% left");
        if(Week!=null)labels.Add($"Week {Week.Percent}% left");
        return labels.ToArray();
    }
    public string Line(string state,LimitDisplay display)=>Any&&display is LimitDisplay.Text or LimitDisplay.Both
        ?Fields.Limit(Presence.Join(string.Join(" · ",Labels()),state)):state;
    public const string Help="https://developers.openai.com/codex/pricing/";
    public string[] Buttons(LimitDisplay display)=>display is LimitDisplay.Buttons or LimitDisplay.Both?Labels():[];
    public static bool Enabled(Snapshot s,Options opts)=>opts.Code&&opts.LimitDisplay!=LimitDisplay.Off&&s.Reason==""&&
        s.Desktop is {Mode:"Codex",Open:true,Valid:true,Private:false};
}

sealed class LimitFeed(Func<CancellationToken,Task<CodexLimits>>? reader=null){
    readonly object gate=new();
    readonly Func<CancellationToken,Task<CodexLimits>> read=reader??AccountReader.ReadLimits;
    CancellationTokenSource? active;
    long next;
    bool stopped,failed;
    CodexLimits? data;
    public (CodexLimits? Data,string Status) Poll(bool enabled,long now){
        lock(gate){
            if(stopped||!enabled){
                active?.Cancel();active=null;next=0;data=null;failed=false;
                return (null,"");
            }
            bool expired=data?.Expired(now)==true;
            if(expired)data=data!.Current(now,LimitWindows.Both);
            if(active==null&&(expired||Environment.TickCount64>=next)){
                var token=active=new CancellationTokenSource();
                _=Task.Run(()=>Fetch(token));
            }
            return (data,active!=null?"Updating…":failed?"Unavailable":"Not reported");
        }
    }
    async Task Fetch(CancellationTokenSource token){
        CodexLimits? result=null;
        try{result=await read(token.Token).ConfigureAwait(false);}
        catch(Exception){/* A failed read must never expose an old account value. */}
        lock(gate){
            if(active==token){
                active=null;
                data=result?.Current(DateTimeOffset.UtcNow.ToUnixTimeSeconds(),LimitWindows.Both);
                failed=result==null;
                next=Environment.TickCount64+120000;
            }
            token.Dispose();
        }
    }
    public void Stop(){lock(gate){stopped=true;Poll(false,0);}}
}

