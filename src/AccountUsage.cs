namespace Orbit;

// Dates are profile calendar dates. Never convert them through the Windows time zone.
sealed record AccountUsage(long? Current,long? Longest,long? Lifetime,long? Peak,long? Turn,
    IReadOnlyDictionary<DateOnly,long> Days,DateTime ReadAt)
{
    public static AccountUsage Parse(JsonElement result)
    {
        if(result.ValueKind!=JsonValueKind.Object||!result.TryGetProperty("summary",out var s)||s.ValueKind!=JsonValueKind.Object)
            throw new InvalidDataException();
        static long? Count(JsonElement e,string key)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number
            &&v.TryGetInt64(out long n)&&n>=0?n:null;
        var days=new SortedDictionary<DateOnly,long>();
        if(result.TryGetProperty("dailyUsageBuckets",out var rows)&&rows.ValueKind==JsonValueKind.Array)
            foreach(var r in rows.EnumerateArray()){
                if(r.ValueKind==JsonValueKind.Object&&r.TryGetProperty("startDate",out var date)&&date.ValueKind==JsonValueKind.String
                    &&DateOnly.TryParseExact(date.GetString(),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var d)
                    &&Count(r,"tokens") is long n)days[d]=n;
            }
        return new(Count(s,"currentStreakDays"),Count(s,"longestStreakDays"),Count(s,"lifetimeTokens"),
            Count(s,"peakDailyTokens"),Count(s,"longestRunningTurnSec"),days,DateTime.Now);
    }
    public long? Total(DateOnly start,DateOnly end){
        long? total=null;
        foreach(var (day,n) in Days){
            if(day<start||day>end)continue;
            if(total>long.MaxValue-n)return null;
            total=(total??0)+n;
        }
        return total;
    }
    public string Csv(){
        var sb=new StringBuilder("profile_date,profile_tokens\r\n");
        foreach(var (date,n) in Days.OrderBy(d=>d.Key))
            sb.Append(date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)).Append(',').Append(n.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
        return sb.ToString();
    }
}

static class AccountReader
{
    // Use the packaged Windows app or a running desktop installation. Never search the working directory.
    static string? Locate(){
        var apps=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"WindowsApps","OpenAI.Codex_");
        var local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenAI","Codex","bin")+Path.DirectorySeparatorChar;
        var candidates=new List<string>();
        foreach(var p in Process.GetProcessesByName("codex")){
            using(p)try{if(p.MainModule?.FileName is string f)candidates.Add(f);}catch{}
        }
        foreach(string path in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')){
            var dir=path.Trim().Trim('"');
            if(Path.IsPathFullyQualified(dir))candidates.Add(Path.Combine(dir,"codex.exe"));
        }
        string? fallback=null;
        foreach(var name in candidates){
            string file;
            try{file=Path.GetFullPath(name);}catch{continue;}
            if(!File.Exists(file))continue;
            if(file.StartsWith(apps,StringComparison.OrdinalIgnoreCase)&&file.EndsWith(@"__2p2nqsd0c76g0\app\resources\codex.exe",StringComparison.OrdinalIgnoreCase))return file;
            if(file.StartsWith(local,StringComparison.OrdinalIgnoreCase))fallback=file;
        }
        return fallback;
    }
    static async Task<JsonElement> Response(StreamReader input,int id,CancellationToken cancel){
        while(await input.ReadLineAsync(cancel).ConfigureAwait(false) is string line){
            if(string.IsNullOrWhiteSpace(line))continue;
            using var doc=JsonDocument.Parse(line);
            var msg=doc.RootElement;
            if(msg.TryGetProperty("method",out _)||!msg.TryGetProperty("id",out var key)||key.ValueKind!=JsonValueKind.Number||!key.TryGetInt32(out int n)||n!=id)continue;
            if(!msg.TryGetProperty("result",out var result))throw new InvalidDataException();
            return result.Clone();
        }
        throw new EndOfStreamException();
    }
    public static Task<AccountUsage> Read(CancellationToken cancellation)=>
        Query("account/usage/read",AccountUsage.Parse,cancellation);
    public static Task<CodexLimits> ReadLimits(CancellationToken cancellation)=>
        Query("account/rateLimits/read",CodexLimits.Parse,cancellation);
    static async Task<T> Query<T>(string method,Func<JsonElement,T> parse,CancellationToken cancellation){
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(18));
        var cancel=limit.Token;
        var utf=new UTF8Encoding(false);
        var config=new ProcessStartInfo(Locate()??throw new FileNotFoundException(),"app-server --stdio"){
            WorkingDirectory=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,
            RedirectStandardError=true,StandardInputEncoding=utf,StandardOutputEncoding=utf
        };
        cancel.ThrowIfCancellationRequested();
        using var child=Process.Start(config)??throw new IOException();
        void End(){try{if(!child.HasExited)child.Kill(true);}catch{}}
        using var stop=cancel.Register(End);
        try{
            _=child.StandardError.BaseStream.CopyToAsync(Stream.Null,cancel);
            async Task Send(object msg){
                await child.StandardInput.WriteLineAsync(JsonSerializer.Serialize(msg).AsMemory(),cancel).ConfigureAwait(false);
                await child.StandardInput.FlushAsync(cancel).ConfigureAwait(false);
            }
            await Send(new{id=1,method="initialize",@params=new{clientInfo=new{name="orbit_presence",title="Orbit Presence",version=ReleaseId.CurrentTag[1..]},capabilities=new{experimentalApi=true}}});
            await Response(child.StandardOutput,1,cancel);
            await Send(new{method="initialized",@params=new{}});
            await Send(new{id=2,method,@params=new{}});
            var usage=parse(await Response(child.StandardOutput,2,cancel));
            child.StandardInput.Close();
            if(!child.WaitForExit(1500))End();
            return usage;
        }finally{End();}
    }
}
