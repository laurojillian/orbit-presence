namespace Orbit;

sealed record SessionStart(DateOnly Day,string Model,string Project,int Hour=-1);
sealed record PeriodData(long WeekTokens,long MonthTokens,long TodaySeconds,long WeekSeconds,int Streak,string Favorite,long ProjectSeconds);
sealed record DayLog(long Tokens=0,long Chat=0,long Code=0,int Visits=0,long Longest=0,bool Reading=false,long[]? Hours=null,long ImportedChat=0,long ImportedCode=0){
    public long Time=>Chat+Code;
    public long Imported=>ImportedChat+ImportedCode;
    public long PeriodSeconds=>Time-Imported;
}
sealed record LogBook(Dictionary<DateOnly,DayLog> Days,Dictionary<string,long> Projects,TrackingInfo? Tracking=null,string? ZoneId=null);
sealed record Overview(DateOnly Today,SessionStart[] Sessions,Dictionary<DateOnly,DayLog> Days,bool Available,TrackingInfo? Tracking=null,string ZoneName="Windows"){
    public DateOnly Week=>Today.AddDays(-((int)Today.DayOfWeek+6)%7);
    public DateOnly Month=>new(Today.Year,Today.Month,1);
    public int Streak=>Runs().Current;
    public (int Current,int Best,DateOnly End,DateOnly BestEnd) Runs(){
        var days=Sessions.Where(s=>s.Day<=Today).Select(s=>s.Day.DayNumber).ToHashSet();
        int last=Today.DayNumber,finish=days.Contains(last)?last:last-1;
        int best=0,bestEnd=0,current=0;
        foreach(var n in days){
            if(days.Contains(n+1))continue;
            int length=1;
            while(days.Contains(n-length))length++;
            if(n==finish)current=length;
            if(length>best||length==best&&n>bestEnd){best=length;bestEnd=n;}
        }
        return (current,best,DateOnly.FromDayNumber(Math.Max(0,finish)),DateOnly.FromDayNumber(bestEnd));
    }
    public static KeyValuePair<string,int>[] Rank(IEnumerable<string> items)=>items.Where(s=>s!="")
        .GroupBy(s=>s,StringComparer.OrdinalIgnoreCase).Select(g=>new KeyValuePair<string,int>(g.Key,g.Count()))
        .OrderByDescending(k=>k.Value).ThenBy(k=>k.Key,StringComparer.OrdinalIgnoreCase).ToArray();
    public string Csv(){
        var counts=Sessions.GroupBy(s=>s.Day).ToDictionary(g=>g.Key,g=>g.Count());
        StringBuilder text=new("Local date,Codex sessions started,Observed Codex tokens,ChatGPT seconds,Codex seconds,Active periods,Longest active period seconds,Of which restored ChatGPT seconds,Of which restored Codex seconds\r\n");
        foreach(var day in Days.Keys.Union(counts.Keys).Order()){
            var row=Days.GetValueOrDefault(day);
            var starts=Available?counts.GetValueOrDefault(day).ToString():"";
            text.AppendLine($"{day:yyyy-MM-dd},{starts},{(row?.Reading==true?row.Tokens.ToString():"")},{row?.Chat},{row?.Code},{row?.Visits},{row?.Longest},{row?.ImportedChat},{row?.ImportedCode}");
        }
        return text.ToString();
    }
}

sealed partial class Analytics
{
    readonly string file;
    LogBook book=new(new(),new());
    SessionStart[] history=[];
    bool available,dirty;
    long nextQuery,previous,visit,lastSave,lastActive;
    DateOnly lastDay;
    string session="";
    DailyCounter counter;
    readonly string counterPath;
    bool rebase;
    public volatile Overview Current=new(DateOnly.FromDateTime(DateTime.Today),[],new(),false);
    public volatile string Warning="";
    public Analytics(string root){
        file=Path.Combine(root,"analytics.json");
        counterPath=Path.Combine(root,"daily-tokens.json");
        counter=new(counterPath);
        try{
            if(File.Exists(file)){
                var stored=JsonSerializer.Deserialize<LogBook>(File.ReadAllText(file));
                if(stored?.Days==null||stored.Projects==null||stored.Days.Values.Any(x=>x==null||x.Chat<0||x.Code<0||x.ImportedChat<0||x.ImportedCode<0||
                    x.ImportedChat>x.Chat||x.ImportedCode>x.Code||(decimal)x.Chat+x.Code>TimeSpan.MaxValue.Ticks/TimeSpan.TicksPerSecond)||
                    stored.Tracking is {UndatedChat:<0} or {UndatedCode:<0})throw new InvalidDataException();
                book=stored;Current=new(DateOnly.FromDateTime(DateTime.Today),[],new(book.Days),false,book.Tracking);
            }
        }catch{Warning="History unreadable. Export or back up the data folder before resetting.";}
    }
    public static SessionStart[] Query(TimeZoneInfo zone){
        Dictionary<string,string> projects=new();
        try{
            using var nav=new Database(Path.Combine(Paths.Codex,".codex-global-state.sqlite"));
            var data=nav.Query("SELECT value FROM settings WHERE key='local-projects'").FirstOrDefault();
            if(data!=null&&JsonNode.Parse(data[0]) is JsonObject names)
                foreach(var entry in names)projects[entry.Key]=Codex.Clean(entry.Value?["name"]?.ToString()??"");
        }catch{}
        using var db=new Database(Path.Combine(Paths.Codex,"state_5.sqlite"));
        const string query=" FROM threads WHERE originator='Codex Desktop' AND agent_path IS NULL AND (source='vscode' OR source='cli')";
        List<string[]> rows;
        try{rows=db.Query("SELECT created_at,model,cwd,project_id"+query);}
        catch(IOException){rows=db.Query("SELECT created_at,model,cwd,''"+query);}
        return rows.Where(r=>Codex.Number(r[0]) is >0 and <253402300800).Select(r=>{
            var local=zone.At(DateTimeOffset.FromUnixTimeSeconds(Codex.Number(r[0])));
            var date=DateOnly.FromDateTime(local);
            var name=projects.GetValueOrDefault(r[3],"");
            string model=Codex.Pretty(r[1]);
            return new SessionStart(date,model==""?Codex.Clean(r[1]):model,name==""?Codex.Folder(r[2]):name,local.Hour);
        }).ToArray();
    }
    static string Key(Stats d){
        string key=d.Project.Trim();
        if(key=="")return "";
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(key.ToUpperInvariant())));
    }
    public void Refresh(long now,bool code){
        if(!code){available=false;history=[];nextQuery=0;return;}
        if(now<nextQuery)return;
        try{history=Query(Calendar);available=true;nextQuery=now+45;}
        catch{available=false;history=[];nextQuery=now+10;}
    }
    public long Observe(DesktopView v,Stats d,long now,DateOnly date,bool active,bool measure){
        var today=book.Days.GetValueOrDefault(date,new());
        if(measure&&d.Ok&&d.Sessions>0){
            if(rebase)counter.Rebase(d.Lifetime,date.ToDateTime(TimeOnly.MinValue));
            rebase=false;
            today=today with{Tokens=counter.Observe(d.Lifetime,date.ToDateTime(TimeOnly.MinValue)),Reading=true};
        }else rebase=true;
        var id=v.Mode=="Codex"?"codex:"+d.Id:"chat";
        long delta=now-previous,credited=0;
        if(!active||!v.Valid||v.Private||!v.Open){
            if(now-lastActive>=300||!measure||v.Private||!v.Open)session="";
            previous=0;
        }else{
            if(lastDay!=date||session!=id||now-lastActive>=300||now<previous){
                visit=0;session=id;previous=0;
            }
            if(previous>0&&delta is >0 and <8){
                bool code=v.Mode=="Codex";
                var hours=today.Hours is {Length:24} old?(long[])old.Clone():new long[24];
                int hour=Calendar.At(DateTimeOffset.FromUnixTimeSeconds(previous)).Hour;
                hours[hour]+=delta;
                today=today with{Hours=hours,Chat=today.Chat+(code?0:delta),Code=today.Code+(code?delta:0),Visits=today.Visits+(visit==0?1:0),Longest=Math.Max(today.Longest,visit+delta)};
                visit+=delta;credited=delta;
                var key=code?Key(d):"";
                if(key!="")book.Projects[key]=book.Projects.GetValueOrDefault(key)+delta;
            }
            previous=lastActive=now;
        }
        lastDay=date;
        if(today!=book.Days.GetValueOrDefault(date,new())){book.Days[date]=today;dirty=true;}
        if(Current.Today!=date||Current.Sessions!=history||Current.Available!=available||Current.Days.GetValueOrDefault(date,new())!=today)
            Current=new(date,history,new(book.Days),available,book.Tracking,ZoneName);
        if(now-lastSave>=30){Save();lastSave=now;}
        return credited;
    }
    public Stats Attach(Stats d,DateOnly date){
        var week=date.AddDays(-((int)date.DayOfWeek+6)%7);
        var month=new DateOnly(date.Year,date.Month,1);
        var day=book.Days.GetValueOrDefault(date,new());
        long Sum(DateOnly from,bool tokens)=>book.Days.Where(x=>x.Key>=from&&x.Key<=date).Sum(x=>tokens?x.Value.Tokens:x.Value.Time);
        var metrics=new PeriodData(Sum(week,true),Sum(month,true),day.Time,Sum(week,false),available?Current.Streak:-1,
            Overview.Rank(history.Select(x=>x.Model)).FirstOrDefault().Key??"",book.Projects.GetValueOrDefault(Key(d)));
        return d with{TodayTokens=day.Reading?day.Tokens:-1,Period=metrics};
    }
    public void Save(){
        if(!dirty||Warning.StartsWith("History unreadable"))return;
        try{Paths.Atomic(file,JsonSerializer.Serialize(book,new JsonSerializerOptions{IgnoreReadOnlyProperties=true}));dirty=false;Warning="";}
        catch{Warning="Orbit could not save local history.";}
    }
    public void Reset(){
        var current=Calendar.At(DateTimeOffset.UtcNow);
        book=new(new(),new(),new(current),Calendar.Id);session="";previous=0;visit=0;dirty=true;Warning="";
        Current=new(DateOnly.FromDateTime(current),history,new(),available,book.Tracking,ZoneName);
        counter.Clear();rebase=true;Save();
    }
}

