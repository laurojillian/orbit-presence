namespace Orbit;

// Keep event details local. Only complete period totals are eligible for presence fields.
sealed record HistoryTotals(DateOnly Today,string Zone,long[] Days,long[] Hours,int TodayThreads,int WeekThreads,bool Partial=false,bool Failed=false)
{
    internal DateOnly From {get;init;}=Today.AddDays(-(((int)Today.DayOfWeek+6)%7));
    internal IReadOnlyDictionary<DateOnly,long> Daily {get;init;}=new Dictionary<DateOnly,long>();
    internal Slice[] Slices {get;init;}=[];
    internal Tick[] Recent {get;init;}=[];
    internal long Sum(DateOnly start,DateOnly end)=>Daily.Where(p=>p.Key>=start&&p.Key<=end).Sum(p=>p.Value);
    internal long TodayTokens=>Hours.Sum();
    internal long WeekTokens=>Days.Sum();
    internal static HistoryTotals Unavailable(DateOnly today,string zone)=>new(today,zone,new long[7],new long[24],0,0,false,true);
}

sealed class HistoryTokens
{
    // Codex can emit two parallel series. The event series matches the main
    // thread counter. A raw usage series is only a fallback for other formats.
    sealed class Series
    {
        public readonly Dictionary<DateOnly,long> Daily=new();
        public readonly long[] Hours=new long[24];
        public bool Seen,Partial;
        public readonly Dictionary<(DateOnly Day,int Hour,string Model),Parts> PartsByHour=new();
        public readonly Dictionary<DateOnly,(long First,long Last)> Limits=new();
        public readonly Dictionary<long,long> Seconds=new();
        long previous;
        public void Add(long total,long? last,DateTime local,DateOnly today,DateOnly firstDay,DateTimeOffset created,DateTimeOffset time,DateOnly createdDay,bool fork,JsonElement part,string model){
            if(total<0||last<0||time<created.AddSeconds(-1))return;
            var day=DateOnly.FromDateTime(local);
            bool inRange=day>=firstDay&&day<=today;
            if(Seen&&total==previous)return;
            if(total<previous){
                if(inRange)Partial=true;
                return;
            }
            long delta=total-previous;
            bool first=!Seen;
            previous=total;Seen=true;
            if(!inRange)return;
            // Do not assign a truncated file's entire lifetime balance to its first visible day.
            if(last is long n&&n<delta){delta=n;if(!first||!fork)Partial=true;}
            else if(first&&last==null&&(createdDay<day||fork)){Partial=true;return;}
            if(delta==0)return;
            var key=(day,local.Hour,model);
            var prior=PartsByHour.GetValueOrDefault(key);
            PartsByHour[key]=prior.Add(delta,last==delta?part:default);
            long second=time.ToUnixTimeSeconds();
            var span=Limits.GetValueOrDefault(day,(second,second));
            Limits[day]=(Math.Min(second,span.Item1),Math.Max(second,span.Item2));
            if(day.DayNumber>=today.DayNumber-1){
                var stamp=time.ToUnixTimeSeconds();
                Seconds[stamp]=checked(Seconds.GetValueOrDefault(stamp)+delta);
            }
            Daily[day]=checked(Daily.GetValueOrDefault(day)+delta);
            if(day==today)Hours[local.Hour]=checked(Hours[local.Hour]+delta);
        }
    }
    sealed class Cursor
    {
        public long Offset,Size,Stamp,Created;
        public Series Events=new(),Raw=new();
        public bool Partial,Fork;
        public string Model="";
        public Series Used=>Events.Seen?Events:Raw;
    }
    readonly Dictionary<string,Cursor> files=new(StringComparer.OrdinalIgnoreCase);
    readonly byte[] block=new byte[128*1024],line=new byte[65536];
    readonly DateOnly today,monday,firstDay;
    readonly TimeZoneInfo zone;
    readonly string zoneName;
    internal DateTime ReportNow=>zone.At(DateTimeOffset.UtcNow);
    public HistoryTokens(DateOnly day,string name):this(day,name,day.AddDays(-(((int)day.DayOfWeek+6)%7))){}
    public HistoryTokens(DateOnly day,string name,DateOnly from){
        firstDay=from;
        today=day;zoneName=name;zone=ReportClock.Resolve(name);
        monday=day.AddDays(-(((int)day.DayOfWeek+6)%7));
    }
    static bool Count(JsonElement value,out long n){
        n=0;
        return value.ValueKind==JsonValueKind.Object&&value.TryGetProperty("total_tokens",out var field)&&
            field.ValueKind==JsonValueKind.Number&&field.TryGetInt64(out n)&&n>=0;
    }
    void Parse(Cursor state,ReadOnlyMemory<byte> data,DateTimeOffset created){
        var head=data.Span[..Math.Min(data.Length,256)];
        if(head.IndexOf("\"session_meta\""u8)>=0){
            var key="\"forked_from_id\""u8;
            int pos=data.Span.IndexOf(key);
            if(pos>=0){
                var value=data.Span[(pos+key.Length)..].TrimStart((byte)' ');
                if(value.StartsWith(":"u8)&&value[1..].TrimStart((byte)' ').StartsWith("\""u8))state.Fork=true;
            }
            return;
        }
        if(head.IndexOf("\"turn_context\""u8)>=0){
            try{
                using var context=JsonDocument.Parse(data);
                var root=context.RootElement;
                if(root.GetProperty("type").ValueEquals("turn_context")&&root.GetProperty("payload").TryGetProperty("model",out var field))
                    state.Model=Codex.Clean(field.GetString()??"");
            }catch(Exception e) when(e is JsonException or KeyNotFoundException or InvalidOperationException){}
            return;
        }
        if(head.IndexOf("\"token_count\""u8)<0&&head.IndexOf("\"token_usage_record\""u8)<0)return;
        try{
            using var doc=JsonDocument.Parse(data);
            var obj=doc.RootElement;
            if(!obj.TryGetProperty("payload",out var payload)||payload.ValueKind!=JsonValueKind.Object)return;
            bool raw=obj.GetProperty("type").ValueEquals("token_usage_record");
            if(raw&&state.Events.Seen)return;
            if(!raw&&(!obj.GetProperty("type").ValueEquals("event_msg")||!payload.GetProperty("type").ValueEquals("token_count")))return;
            if(!raw){
                if(!payload.TryGetProperty("info",out var info)||info.ValueKind==JsonValueKind.Null)return;
                payload=info;
            }
            if(!Count(payload.GetProperty(raw?"thread_token_usage":"total_token_usage"),out long total)||
                !obj.GetProperty("timestamp").TryGetDateTimeOffset(out var stamp)){state.Partial=true;return;}
            long? last=payload.TryGetProperty(raw?"usage":"last_token_usage",out var part)&&Count(part,out var amount)?amount:null;
            (raw?state.Raw:state.Events).Add(total,last,zone.At(stamp),today,firstDay,created,stamp,DateOnly.FromDateTime(zone.At(created)),state.Fork,part,state.Model);
        }catch(Exception e) when(e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException){state.Partial=true;}
    }
    Cursor Read(string file,DateTimeOffset created,CancellationToken cancel){
        using var source=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,1,FileOptions.SequentialScan);
        var size=source.Length;
        var stamp=File.GetLastWriteTimeUtc(file).Ticks;
        var birth=File.GetCreationTimeUtc(file).Ticks;
        if(!files.TryGetValue(file,out var state)||state.Size>size||state.Created!=birth||
           (state.Size==size&&state.Stamp!=stamp))state=files[file]=new(){Created=birth};
        bool compressed=file.EndsWith(".zst",StringComparison.OrdinalIgnoreCase);
        if(compressed&&state.Size==size&&state.Stamp==stamp)return state;
        if(compressed)state=new(){Created=birth};
        using var decoder=compressed?new ZstdSharp.DecompressionStream(source,leaveOpen:true):null;
        Stream stream=decoder??(Stream)source;
        if(!compressed)source.Position=state.Offset;
        long bytes=state.Offset;
        int used=0;bool tooBig=false;
        while(compressed||bytes<size){
            cancel.ThrowIfCancellationRequested();
            long pos=bytes;
            int n=stream.Read(block,0,compressed?block.Length:(int)Math.Min(block.Length,size-pos));
            if(compressed&&n==0)break;
            bytes+=n;
            if(n==0)throw new EndOfStreamException();
            int i=0;
            while(i<n){
                int end=block.AsSpan(i,n-i).IndexOf((byte)10);
                int take=end<0?n-i:end;
                if(!tooBig){
                    int copy=Math.Min(take,line.Length-used);
                    block.AsSpan(i,copy).CopyTo(line.AsSpan(used));used+=copy;
                    tooBig=take>copy;
                }
                if(end<0)break;
                i+=take+1;
                if(!tooBig)Parse(state,line.AsMemory(0,used),created);
                else if(line.AsSpan(0,256).IndexOf("\"session_meta\""u8)>=0)Parse(state,line,created);
                else if(line.AsSpan(0,256).IndexOf("\"token_count\""u8)>=0)state.Partial=true;
                used=0;tooBig=false;
                state.Offset=pos+i;
            }
        }
        // Only advance past a complete line. An in-progress write will be retried.
        if(compressed&&used>0&&!tooBig)Parse(state,line.AsMemory(0,used),created);
        state.Size=size;state.Stamp=stamp;
        files[file]=state;
        return state;
    }
    static string? SessionFile(string raw){
        string root=Path.GetFullPath(Paths.Codex);
        string file=Path.GetFullPath(raw.StartsWith(@"\\?\")?raw[4..]:raw);
        if(file.EndsWith(".jsonl.zst",StringComparison.OrdinalIgnoreCase))file=file[..^4];
        if(!file.EndsWith(".jsonl",StringComparison.OrdinalIgnoreCase)||
           !Path.GetFileName(file).StartsWith("rollout-",StringComparison.OrdinalIgnoreCase))return null;
        if(!new[]{"sessions","archived_sessions"}.Any(folder=>
            file.StartsWith(Path.Combine(root,folder)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)))return null;
        return !File.Exists(file)&&File.Exists(file+".zst")?file+".zst":file;
    }
    public HistoryTotals Scan(CancellationToken cancel){
        try{
            var anchor=new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(firstDay.ToDateTime(new TimeOnly(12,0)),zone));
            var from=zone.StartOfDay(anchor);
            var after=zone.StartOfDay(new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(today.AddDays(1).ToDateTime(new TimeOnly(12,0)),zone)));
            List<string[]> rows;
            using(var db=new Database(Path.Combine(Paths.Codex,"state_5.sqlite"))){
                string filter=" FROM threads WHERE originator='Codex Desktop' AND agent_path IS NULL AND (source='vscode' OR source='cli') AND updated_at>="+from.ToString(CultureInfo.InvariantCulture)+" AND created_at<"+after.ToString(CultureInfo.InvariantCulture);
                const string cols="SELECT rollout_path,created_at,tokens_used,model,cwd,id,";
                try{rows=db.Query(cols+"project_id"+filter);}
                catch(IOException){rows=db.Query(cols+"''"+filter);}
            }
            try{
                using var nav=new Database(Path.Combine(Paths.Codex,".codex-global-state.sqlite"));
                var prefs=nav.Query("SELECT key,value FROM settings WHERE key IN ('thread-project-assignments','local-projects')").ToDictionary(r=>r[0],r=>r[1]);
                if(prefs.TryGetValue("local-projects",out var labels)&&JsonNode.Parse(labels) is JsonObject projects){
                    var ids=prefs.TryGetValue("thread-project-assignments",out var text)?JsonNode.Parse(text) as JsonObject:null;
                    foreach(var row in rows){
                        string key=ids?[row[5]]?["projectId"]?.ToString()??row[6];
                        row[5]=Codex.Clean(projects[key]?["name"]?.ToString()??"");
                    }
                }else foreach(var row in rows)row[5]="";
            }catch{foreach(var row in rows)row[5]="";}
            return Sum(rows,cancel);
        }catch(Exception e) when(e is not OperationCanceledException){return HistoryTotals.Unavailable(today,zoneName);}
    }
    internal HistoryTotals Sum(IEnumerable<string[]> rows,CancellationToken cancel){
        List<Slice> slices=[]; List<Tick> recent=[];
        int active=0,weekly=0,readable=0,missing=0;
        bool partial=false;
        var touched=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var days=new long[7];var hours=new long[24];var totals=new Dictionary<DateOnly,long>();
        foreach(var r in rows){
            cancel.ThrowIfCancellationRequested();
            try{
                var file=SessionFile(r[0]);
                if(file==null){missing++;continue;}
                if(!touched.Add(file))continue;
                var cursor=Read(file,DateTimeOffset.FromUnixTimeSeconds(Codex.Number(r[1])),cancel);
                var series=cursor.Used;
                if(!series.Seen&&Codex.Number(r[2])>0){missing++;continue;}
                readable++;
                string project=r.ElementAtOrDefault(5)??"";
                if(project=="")project=Codex.Folder(r.ElementAtOrDefault(4)??"");
                var started=zone.At(DateTimeOffset.FromUnixTimeSeconds(Codex.Number(r[1])));
                string fallback=Codex.Clean(r.ElementAtOrDefault(3)??"");
                foreach(var (key,p) in series.PartsByHour){
                    string model=key.Model==""?fallback:key.Model;
                    string pretty=Codex.Pretty(model);
                    slices.Add(new(key.Day,key.Hour,readable,started,pretty!=""?pretty:model,project,p,series.Limits[key.Day].First,series.Limits[key.Day].Last));
                }
                foreach(var (at,n) in series.Seconds)recent.Add(new(at,n));
                partial|=cursor.Partial||series.Partial;
                if(series.Daily.Keys.Any(d=>d>=monday))weekly++;
                if(series.Hours.Any(x=>x>0))active++;
                checked{
                    foreach(var (date,amount) in series.Daily){
                        totals[date]=totals.GetValueOrDefault(date)+amount;
                        if(date>=monday)days[date.DayNumber-monday.DayNumber]+=amount;
                    }
                    for(int i=0;i<24;i++)hours[i]+=series.Hours[i];
                }
            }catch(Exception e) when(e is ZstdSharp.ZstdException or InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){missing++;}
        }
        foreach(var f in files.Keys.Where(x=>!touched.Contains(x)).ToArray())files.Remove(f);
        Array.Clear(line);Array.Clear(block);
        if(missing>0&&readable==0)return HistoryTotals.Unavailable(today,zoneName);
        return new(today,zoneName,days,hours,active,weekly,partial||missing>0){From=firstDay,Daily=totals,Slices=slices.ToArray(),Recent=recent.ToArray()};
    }
}
