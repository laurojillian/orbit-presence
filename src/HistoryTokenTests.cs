namespace Orbit;
static partial class Tests
{
    static void CheckHistoryTokens(){
        var monday=new DateTimeOffset(2026,1,5,0,0,0,TimeSpan.Zero);
        var today=new DateOnly(2026,1,6);
        long created=monday.AddHours(-2).ToUnixTimeSeconds();
        string dir=Directory.CreateDirectory(Path.Combine(Paths.Codex,"sessions")).FullName;
        string PathFor(string name)=>Path.Combine(dir,"rollout-"+name+".jsonl");
        string[] Row(string name)=>[PathFor(name),created.ToString(),"200"];
        string Event(int h,long total,long delta)=>JsonSerializer.Serialize(new{timestamp=monday.AddHours(h),type="event_msg",payload=new{type="token_count",
            info=new{total_token_usage=new{total_tokens=total},last_token_usage=new{total_tokens=delta}}}})+"\n";
        string Raw(int h,long total,long delta)=>JsonSerializer.Serialize(new{timestamp=monday.AddHours(h),type="token_usage_record",payload=new{
            thread_token_usage=new{total_tokens=total},usage=new{total_tokens=delta}}})+"\n";
        var scan=new HistoryTokens(today,"UTC");
        HistoryTotals Read(params string[][] rows)=>scan.Sum(rows,CancellationToken.None);
        string file=PathFor("a");var a=Row("a");
        File.WriteAllText(file,Event(-1,500,500)+Event(1,600,100)+Event(23,630,30)+
            new string('x',270000)+"\n"+Raw(24,705,75)+Event(24,700,70)+Event(24,700,70)+Event(25,750,50));
        var one=Read(a);
        Check(one.WeekTokens==250&&one.TodayTokens==120&&one.Hours[0]==70&&one.Hours[1]==50&&!one.Partial,
            "An earlier session contributes only the new deltas, ignoring raw mirrors and repeated counts");
        Check(new TokenStats(one,today.AddDays(-1),today).Longest==24*3600&&one.Slices.Sum(x=>x.Tokens.Total)==250,"Cross-midnight elapsed time and per-hour totals without duplicate events");
        Check(Read(a,a).TodayTokens==120&&Read(a).WeekThreads==1,"Duplicate paths and repeated scans cannot multiply token use");
        string tail=Event(26,820,70);
        File.AppendAllText(file,tail[..28]);
        Check(Read(a).TodayTokens==120,"A pending last line waits for the writer");
        File.AppendAllText(file,tail[28..]);
        Check(Read(a).TodayTokens==190&&Read(a).WeekTokens==320,"Append after partial write is counted exactly once");
        File.WriteAllText(PathFor("b"),Raw(25,45,45)+Raw(25,45,45));
        var two=Read(a,Row("b"));
        Check(two.TodayThreads==2&&two.WeekThreads==2&&two.TodayTokens==235&&two.WeekTokens==365,"Support usage-only rollouts without adding duplicate readings");
        File.WriteAllText(file,Event(23,12,12)+Event(24,21,9));
        Check(Read(a).TodayTokens==9&&Read(a).WeekTokens==21,"Truncated files cannot replay an old cursor");
        var berlin=new HistoryTokens(today,"Europe/Berlin").Sum([a],CancellationToken.None);
        Check(berlin.TodayTokens==21&&berlin.Hours[0]==12&&berlin.Hours[1]==9,"Convert each instant before assigning its day and hour");
        File.WriteAllText(PathFor("c"),Event(24,50000,40));
        var partial=Read(Row("c"));
        Check(partial.Partial&&partial.TodayTokens==40,"A missing opening balance is not credited to the first recorded day");
        Check(Read(a,Row("missing")) is {Partial:true,TodayTokens:9}&&Read(Row("missing")).Failed,"Unreadable histories cannot appear as zero or complete");
        Check(Read([Path.Combine(Paths.Codex,"rollout-outside.jsonl"),created.ToString(),"123"]).Failed,"Only local session folders are considered");
        Check(Read() is {Failed:false,TodayTokens:0,WeekTokens:0},"An empty local week can be distinguished from an unavailable database");
        File.WriteAllText(PathFor("d"),Event(24,5000000000,5000000000)+Event(25,5000000190,190));
        Check(Read(Row("d")).WeekTokens==5000000190,"History counters use 64-bit totals");
        var mondayRoll=new HistoryTokens(today.AddDays(-1),"UTC").Sum([a],CancellationToken.None);
        Check(mondayRoll.WeekTokens==12&&mondayRoll.TodayTokens==12,"Monday excludes future dates and the previous week");
        File.WriteAllText(PathFor("e"),Event(23,40,40)+Event(24,60,20)+Event(26,80,20));
        var continued=Read(Row("e"));
        Check(continued.WeekThreads==1&&continued.TodayThreads==1&&continued.Days[0]==40&&continued.Days[1]==40,
            "Distinct active sessions and token deltas across midnight");
        string zip=PathFor("zip");
        using(var z=new ZstdSharp.CompressionStream(File.Create(zip+".zst"),leaveOpen:false)){
            var header=JsonSerializer.Serialize(new{type="session_meta",payload=new{forked_from_id="parent"}});
            z.Write(Encoding.UTF8.GetBytes(header+"\n"+Event(23,1100,100)+Event(24,1200,100)));
        }
        var zipped=Read(Row("zip"));
        Check(!zipped.Partial&&zipped.WeekTokens==200&&zipped.TodayTokens==100,"Zstandard archive ignores a fork's inherited parent balance");
        Check(Read(Row("zip"),[zip+".zst",created.ToString(),"1200"]).WeekTokens==200,"Compressed aliases cannot double count");
        File.WriteAllText(zip,Event(23,100,100)+Event(24,250,150));
        Check(Read(Row("zip")).WeekTokens==250,"A restored active log supersedes its compressed copy");
        var month=new HistoryTokens(today,"UTC",new DateOnly(2026,1,1)).Sum([a,Row("e"),Row("zip")],CancellationToken.None);
        Check(month.Daily.Count==2&&month.Daily.Values.Sum()==351,"Period scan returns one sum for every active date");
        string Named(string model)=>JsonSerializer.Serialize(new{type="turn_context",payload=new{model}})+"\n";
        string Detailed(int hour,int total)=>JsonSerializer.Serialize(new{timestamp=monday.AddHours(hour),type="event_msg",payload=new{type="token_count",
            info=new{total_token_usage=new{total_tokens=total},last_token_usage=new{total_tokens=100,input_tokens=90,cached_input_tokens=80,output_tokens=10,reasoning_output_tokens=6}}}})+"\n";
        File.WriteAllText(PathFor("changes"),Named("gpt-6")+Detailed(24,100)+Named("gpt-6-mini")+Detailed(25,200));
        var parsed=new TokenStats(Read([..Row("changes"),"gpt-6",@"C:\demo\test","Sample project"]),today,today);
        Check(parsed.Models.Length==2&&parsed.Projects.Single().Name=="Sample project"&&parsed.Usage==new Parts(200,180,20,160,12),"Attribute turns by model and assigned project, preserving input and reasoning subsets");
        bool cancelled=false;
        try{scan.Sum([a],new CancellationToken(true));}catch(OperationCanceledException){cancelled=true;}
        Check(cancelled,"Unneeded work is cancellable");
    }
}
