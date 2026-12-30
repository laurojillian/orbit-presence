namespace Orbit;

sealed record Badge(string Name,string Icon,string Goal,long? Value,long Target,DateOnly? Reached=null,bool Tokens=false,bool Private=false)
{
    public bool Earned=>Value>=Target;
    public double Ratio=>Math.Clamp((Value??0)/(double)Target,0,1);
    public string Progress=>Value==null?"Unavailable":Earned?"Unlocked":
        Target==1?"Locked":Tokens?Presence.Short(Value.Value)+" / "+Presence.Short(Target):
        Icon=="diamond"?$"{Value/3600}h / 10h":Presence.Num(Value.Value)+" / "+Presence.Num(Target);
}
sealed record Change(string Name,long? Value,long? Previous,int Readings,int PriorReadings,DateOnly From,DateOnly To,DateOnly PriorFrom,DateOnly PriorTo)
{
    public double? Delta=>Value.HasValue&&Previous>0?100*(Value.Value/(double)Previous.Value-1):null;
    public string Label=>Delta is double n?n.ToString("+0.#;-0.#;0",CultureInfo.InvariantCulture)+"%":"–";
}
sealed record WindowStats(DateOnly From,DateOnly To,long? Tokens,int Reported,DateOnly? HighDay,long? High,int? Starts,long Seconds,int? PeakHour,int? StartHour)
{
    public long? Average=>Reported>0?Tokens/Reported:null;
    public string HourLabel=>PeakHour is int h?$"{h:00}:00":StartHour is int s?$"{s:00}:00":"–";
    public static WindowStats Make(AccountUsage? account,Overview report,DateOnly from,DateOnly to){
        var rows=account?.Days.Where(x=>x.Key>=from&&x.Key<=to).OrderByDescending(x=>x.Value).ThenBy(x=>x.Key).ToArray()??[];
        var sessions=report.Sessions.Where(x=>x.Day>=from&&x.Day<=to).ToArray();
        var logs=report.Days.Where(x=>x.Key>=from&&x.Key<=to).Select(x=>x.Value).ToArray();
        var hours=new long[24];
        foreach(var d in logs)if(d.Hours is {Length:24} parts)for(int h=0;h<24;h++)hours[h]+=parts[h];
        var starts=sessions.Where(s=>s.Hour>=0).GroupBy(s=>s.Hour).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key).FirstOrDefault();
        return new(from,to,account?.Total(from,to),rows.Length,rows.Length>0?rows[0].Key:null,rows.Length>0?rows[0].Value:null,
            report.Available?sessions.Length:null,logs.Sum(x=>x.Time),hours.Max()>0?Array.IndexOf(hours,hours.Max()):null,report.Available?starts?.Key:null);
    }
}
static class Milestones
{
    internal static DateOnly? Latest(AccountUsage? account)=>account?.Days.Keys.Max(d=>(DateOnly?)d);
    internal static long Goal(long tokens)=>tokens switch{
        <1000000=>1000000,<10000000=>10000000,<100000000=>100000000,<1000000000=>1000000000,
        <5000000000=>5000000000,<10000000000=>10000000000,<25000000000=>25000000000,<50000000000=>50000000000,
        <100000000000=>100000000000,_=>tokens>long.MaxValue-100000000000?long.MaxValue:(tokens/100000000000+1)*100000000000};
    internal static long? Forecast(AccountUsage a){
        if(a.Lifetime is not long lifetime||Latest(a) is not DateOnly end)return null;
        var days=a.Days.Where(d=>d.Key.DayNumber>end.DayNumber-30).ToArray();
        if(days.Length<3)return null;
        var perDay=days.Average(d=>(double)d.Value);
        if(perDay<=0)return null;
        return (long)Math.Min(long.MaxValue/2d,Math.Ceiling((Goal(lifetime)-lifetime)/perDay));
    }
    internal static Badge[] Evaluate(AccountUsage? a,Overview history){
        var sessions=history.Sessions.Where(s=>s.Day<=history.Today).OrderBy(s=>s.Day).ToArray();
        int? count=history.Available?sessions.Length:null;
        DateOnly? Start(int n)=>count>=n?sessions[n-1].Day:null;
        var night=sessions.FirstOrDefault(x=>x.Hour is >=0 and <5)?.Day;
        var nights=history.Days.Where(d=>d.Value.Hours is {Length:24} times&&times.Take(5).Any(n=>n>0)).Select(x=>(DateOnly?)x.Key).Min();
        if(nights.HasValue&&(!night.HasValue||nights<night))night=nights;
        var days=a?.Days.OrderBy(x=>x.Key).ToArray()??[];
        bool complete=a?.Lifetime is long total&&days.Sum(x=>(decimal)x.Value)==total;
        DateOnly? Crossing(long target){
            if(!complete)return null;
            decimal cumulative=0;
            foreach(var d in days)if((cumulative+=d.Value)>=target)return d.Key;
            return null;
        }
        int run=0,prev=-2;DateOnly? streak=null;
        foreach(var d in days.Where(x=>x.Value>0)){
            run=d.Key.DayNumber==prev+1?run+1:1;prev=d.Key.DayNumber;
            if(run==30){streak=d.Key;break;}
        }
        return [
            new("First Contact","star","Start a Codex session",count,1,Start(1)),
            new("Token Millionaire","rocket","Reach 1M lifetime tokens",a?.Lifetime,1000000,Crossing(1000000),true),
            new("Billionaire","trophy","Reach 1B lifetime tokens",a?.Lifetime,1000000000,Crossing(1000000000),true),
            new("Galactic Mind","confetti","Reach 10B lifetime tokens",a?.Lifetime,10000000000,Crossing(10000000000),true),
            new("Unstoppable","flame","Reach a 30-day streak",a?.Longest,30,streak),
            new("Marathon","diamond","Run one turn for 10 hours",a?.Turn,36000),
            new("Night Owl","star","Active 00:00–04:59 · Private",night.HasValue?1:history.Available?0:null,1,night,Private:true),
            new("Power User","trophy","Start 500 Codex sessions",count,500,Start(500))
        ];
    }
    internal static Change[] Compare(AccountUsage a,DateOnly end){
        Change Pair(string name,DateOnly first,DateOnly last,DateOnly before,DateOnly until){
            int Count(DateOnly x,DateOnly y)=>a.Days.Keys.Count(d=>d>=x&&d<=y);
            return new(name,a.Total(first,last),a.Total(before,until),Count(first,last),Count(before,until),first,last,before,until);
        }
        var monday=end.AddDays(-((int)end.DayOfWeek+6)%7);
        var month=new DateOnly(end.Year,end.Month,1);
        var prior=month.AddMonths(-1);
        int n=Math.Min(end.Day,DateTime.DaysInMonth(prior.Year,prior.Month));
        return [Pair("Day",end,end,end.AddDays(-1),end.AddDays(-1)),
            Pair("Week",monday,end,monday.AddDays(-7),end.AddDays(-7)),
            Pair("Month",month,month.AddDays(n-1),prior,prior.AddDays(n-1))];
    }
}
