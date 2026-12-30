namespace Orbit;

sealed record Goals(long Day=100000000,long Week=1000000000,long Month=5000000000,long Streak=30,long Hours=100){
    public long[] Values()=>[Day,Week,Month,Streak,Hours];
    public bool Valid()=>Values().All(n=>n>=0&&n<=999999999999999)&&Streak<=36500&&Hours<=1000000;
}
sealed record SmartLocal(bool Records=false,bool Pace=false,bool Trend=false,bool Milestones=false,bool Targets=false,bool LongSession=false){
    public bool ValidFor(Options o)=>o.Highlights.Enabled&&o.Rotate&&o.Code&&o.Totals&&(o.Layout??Presence.Default).Smart;
    public bool NeedTokens(Options o)=>ValidFor(o)&&o.Tokens&&(Records||Pace||Trend||Milestones||Targets);
    internal bool Accept(Highlight h,Options o)=>ValidFor(o)&&h.Label switch{
        "Daily best" or "Weekly best"=>Records&&o.Tokens,"Token pace"=>Pace&&o.Tokens,
        "Week comparison"=>Trend&&o.Tokens,"Monthly milestone"=>Milestones&&o.Tokens,
        "Session duration"=>LongSession&&o.Timer,_=>Targets&&o.Tokens&&h.Label.EndsWith(" goal",StringComparison.Ordinal)
    };
    public static IEnumerable<Highlight> Build(HistoryTotals? data,Overview report,Options o,long now){
        var config=o.Local;
        if(!config.NeedTokens(o)||data is not {Failed:false,Partial:false} h||h.Today!=report.Today||h.Zone!=report.ZoneName||
           h.From!=HistoryRange.Full(h.Today,h.Zone).From)yield break;
        var day=h.TodayTokens;
        var week=h.WeekTokens;
        var month=h.Sum(report.Month,h.Today);
        var best=h.Daily.Where(x=>x.Key<h.Today).Select(x=>x.Value).DefaultIfEmpty().Max();
        if(config.Records){
            if(best>0&&day>best)yield return new(4,"Daily best",new("New local daily record",Presence.Short(day)+" Codex tokens today","confetti"),true,true);
            var prior=TokenStats.BestWeek(h,report.Week);
            if(prior>0&&week>prior)yield return new(4,"Weekly best",new("New local weekly record",Presence.Short(week)+" Codex tokens since Monday","trophy"),true,true);
        }
        if(config.Pace){
            var five=h.Recent.Where(x=>x.Stamp<=now&&x.Stamp>now-300).Sum(x=>x.Value);
            if(five>=100000)yield return new(5,"Token pace",new("Codex · "+Presence.Short(five)+" tokens","Last 5 minutes · "+Presence.Short(five/5)+" per minute","working"),true);
        }
        if(config.Trend){
            var comparison=TokenStats.Trends(h)[1];
            if(comparison.Delta!=null&&week>0)
                yield return new(6,"Week comparison",new("Codex · "+Presence.Short(week)+" this week",comparison.Label+" tokens vs same days last week","star"),true);
        }
        if(config.Milestones){
            var step=month>=1000000000?1000000000L:month>=100000000?100000000L:month>=10000000?10000000L:1000000L;
            var crossed=month/step*step;
            if(crossed>0&&month-day<crossed)
                yield return new(7,"Monthly milestone",new("Monthly milestone · "+Presence.Short(crossed),"Codex tokens · reached today","rocket"),true,true);
        }
        if(config.Targets){
            var counts=new[]{day,week,month};
            var targets=o.Goals.Values();
            for(int i=0;i<3;i++){
                if(targets[i]<=0)continue;
                string label=new[]{"Daily","Weekly","Monthly"}[i]+" goal";
                double fraction=Math.Min(1,counts[i]/(double)targets[i]);
                int n=(int)(fraction*10);
                yield return new(8,label,new(label+" · "+Math.Floor(fraction*100)+"%",new string('▰',n)+new string('▱',10-n)+"  "+Presence.Short(counts[i])+" / "+Presence.Short(targets[i])+" tokens","diamond"),true);
            }
        }
    }
}
