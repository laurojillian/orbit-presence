namespace Orbit;

// Aggregated, in-memory only. Hourly cells have no chat text or persistent IDs.
readonly record struct Parts(long Total,long? Input,long? Output,long? Cache,long? Reason)
{
    internal Parts Add(long delta,JsonElement usage){
        long? Read(string key)=>usage.ValueKind==JsonValueKind.Object&&usage.TryGetProperty(key,out var v)&&
            v.ValueKind==JsonValueKind.Number&&v.TryGetInt64(out long n)&&n>=0&&n<=delta?n:null;
        return Plus(new(delta,Read("input_tokens"),Read("output_tokens"),Read("cached_input_tokens"),Read("reasoning_output_tokens")));
    }
    internal Parts Plus(Parts b)=>Total==0?b:b.Total==0?this:new(checked(Total+b.Total),Input+b.Input,Output+b.Output,Cache+b.Cache,Reason+b.Reason);
}
sealed record Slice(DateOnly Day,int Hour,int Session,DateTime Started,string Model,string Project,Parts Tokens,long First=0,long Last=0);
readonly record struct Tick(long Stamp,long Value);
sealed record Ranking(string Name,long Value);
sealed class TokenStats
{
    internal readonly Parts Usage;
    internal readonly Ranking[] Models,Projects,Top;
    internal readonly long[] Map=new long[168];
    internal readonly int Sessions;
    internal readonly long Longest;
    internal TokenStats(HistoryTotals data,DateOnly start,DateOnly end){
        var rows=data.Slices.Where(s=>s.Day>=start&&s.Day<=end).ToArray();
        foreach(var r in rows){
            Usage=Usage.Plus(r.Tokens);
            Map[(((int)r.Day.DayOfWeek+6)%7)*24+r.Hour]+=r.Tokens.Total;
        }
        Ranking[] Rank(Func<Slice,string> key)=>rows.GroupBy(key,StringComparer.OrdinalIgnoreCase)
            .Select(g=>new Ranking(g.Key,g.Sum(s=>s.Tokens.Total))).OrderByDescending(x=>x.Value).ThenBy(x=>x.Name).ToArray();
        Models=Rank(s=>s.Model==""?"Unknown model":s.Model);
        Projects=Rank(s=>s.Project==""?"Unassigned":s.Project);
        var sessions=rows.GroupBy(s=>s.Session).ToArray();
        Sessions=sessions.Length;
        Longest=sessions.Select(g=>g.Max(x=>x.Last)-g.Min(x=>x.First)).DefaultIfEmpty().Max();
        Top=sessions.Select(g=>new Ranking(g.First().Started.ToString("MMM d, yyyy   HH:mm")+
            "    ·    "+(g.First().Project==""?"Unassigned":g.First().Project),g.Sum(s=>s.Tokens.Total)))
            .OrderByDescending(r=>r.Value).Take(10).ToArray();
    }
    internal static long[] Minutes(HistoryTotals history,long now){
        var bins=new long[60];
        foreach(var e in history.Recent){
            long age=now-e.Stamp;
            if(age>=0&&age<3600)bins[59-age/60]+=e.Value;
        }
        return bins;
    }
    internal static Change[] Trends(HistoryTotals h){
        var d=h.Today;
        var week=d.AddDays(-(((int)d.DayOfWeek+6)%7));
        var month=new DateOnly(d.Year,d.Month,1);
        Change Compare(string name,DateOnly from,DateOnly end,DateOnly prior,DateOnly until)=>
            new(name,h.Sum(from,end),h.Partial||prior<h.From?null:h.Sum(prior,until),0,0,from,end,prior,until);
        var last=d.AddMonths(-1);
        return [Compare("Yesterday",d,d,d.AddDays(-1),d.AddDays(-1)),
            Compare("Last week",week,d,week.AddDays(-7),d.AddDays(-7)),
            Compare("Last month",month,month.AddDays(last.Day-1),month.AddMonths(-1),last)];
    }
    internal static long? Forecast(HistoryTotals h){
        var d=h.Today;var start=new DateOnly(d.Year,d.Month,1);
        if(h.Partial||h.Failed||h.From>start||d.Day<4)return null;
        long n=h.Sum(start,d.AddDays(-1));
        return h.Sum(start,d)+(long)Math.Round(n/(double)(d.Day-1)*(DateTime.DaysInMonth(d.Year,d.Month)-d.Day));
    }
    internal static long BestWeek(HistoryTotals h,DateOnly before)=>h.Daily.Where(x=>x.Key<before)
        .GroupBy(x=>x.Key.AddDays(-(((int)x.Key.DayOfWeek+6)%7))).Select(g=>g.Sum(x=>x.Value)).DefaultIfEmpty().Max();
}
