namespace Orbit;
sealed record HighlightSettings(bool Enabled=false,int Spacing=3,int Progress=3,int Records=5,int Weekly=10,int Awards=5)
{
    internal static readonly int[] Minutes=[0,1,2,3,5,10,15,30,60];
    public int[] Delays()=>[Progress,Records,Weekly,Awards];
    public bool Valid()=>Spacing is >=1 and <=10&&Delays().All(Minutes.Contains);
    public bool CanShow(Options o)=>Enabled&&o.Rotate&&o.ProfileStats&&o.Totals&&o.Code&&
        (o.Layout??Presence.Default).Smart&&Delays().Any(x=>x>0);
}
sealed record Highlight(int Group,string Label,Card Card,bool Tokens=false,bool Priority=false);
static class Highlights
{
    internal static Highlight[] Examples()=>[
        new(0,"Next goal",new("Road to 5B tokens","2.15B lifetime · 42.9%","rocket"),true),
        new(1,"Streak",new("Work + Codex · 33 days","2 days to a new record","flame")),
        new(1,"Daily record",new("New daily record","42.05M tokens · Jun 18","confetti"),true),
        new(2,"Weekly trend",new("Week to date · Jun 19","+24% reported tokens vs last week","star"),true),
        new(3,"Achievement",new("Achievement · Billionaire","Reach 1B lifetime tokens","trophy"),true),
        new(3,"Achievement",new("Achievement · Marathon","Run one turn for 10 hours","diamond")),
        new(4,"Daily best",new("New local daily record","25M Codex tokens today","confetti"),true),
        new(4,"Weekly best",new("New local weekly record","140M Codex tokens since Monday","trophy"),true),
        new(5,"Token pace",new("Codex · 2.4M tokens","Last 5 minutes · 480K per minute","working"),true),
        new(6,"Week comparison",new("Codex · 140M this week","+24% tokens vs same days last week","star"),true),
        new(7,"Monthly milestone",new("Monthly milestone · 1B","Codex tokens · reached today","rocket"),true),
        new(8,"Monthly goal",new("Monthly goal · 72%","▰▰▰▰▰▰▰▱▱▱  3.6B / 5B tokens","diamond"),true),
        new(9,"Session duration",new("Codex · 4h session","Time since detection","flame"))
    ];
    public static Highlight[] Build(AccountUsage? account,Overview history,Options o){
        if(!o.Highlights.CanShow(o)||account is not {} a)return [];
        List<Highlight> list=[];
        var cfg=o.Highlights;
        string Date(DateOnly d)=>d.ToString("MMM d",CultureInfo.InvariantCulture);
        if(o.Tokens&&cfg.Progress>0&&a.Lifetime is long n){
            long goal=Milestones.Goal(n);
            double percent=Math.Floor(n*1000d/goal)/10;
            list.Add(new(0,"Next goal",new("Road to "+Presence.Short(goal)+" tokens",
                Presence.Short(n)+" lifetime · "+percent.ToString("0.#",CultureInfo.InvariantCulture)+"%","rocket"),true));
        }
        if(cfg.Records>0&&a.Current is >0&&a.Longest>=a.Current){
            var diff=a.Longest.Value-a.Current.Value;
            string state=diff<=5?(diff+1)+(diff==0?" day":" days")+" to a new record":"Personal best · "+a.Longest+" days";
            list.Add(new(1,"Streak",new("Work + Codex · "+a.Current+(a.Current==1?" day":" days"),state,"flame"),Priority:diff<=1));
        }
        if(o.Tokens&&Milestones.Latest(a) is DateOnly end&&history.Today.DayNumber-end.DayNumber is >=0 and <=2){
            if(cfg.Records>0&&a.Peak>0&&a.Days[end]==a.Peak&&a.Days.All(p=>p.Key==end||p.Value<a.Peak))
                list.Insert(0,new(1,"Daily record",new("New daily record",Presence.Short(a.Peak.Value)+" tokens · "+Date(end),"confetti"),true,true));
            if(cfg.Weekly>0&&end.Year>1){
                var comparison=Milestones.Compare(a,end)[1];
                if(comparison.Delta!=null)
                    list.Add(new(2,"Weekly trend",new("Week to date · "+Date(end),comparison.Label+" reported tokens vs last week","star"),true));
            }
        }
        if(cfg.Awards>0)foreach(var badge in Milestones.Evaluate(a,history).Where(b=>b.Earned&&!b.Private&&(!b.Tokens||o.Tokens))
            .OrderByDescending(b=>b.Reached)){
            bool recent=badge.Reached is DateOnly date&&history.Today.DayNumber-date.DayNumber is >=0 and <=1;
            string earned=badge.Name switch{
                "First Contact"=>"First Codex session started","Unstoppable"=>"30-day streak reached",
                "Marathon"=>"10 hours in a single turn","Power User"=>"500 Codex sessions started",
                _=>Presence.Short(badge.Target)+" lifetime tokens reached"};
            list.Add(new(3,badge.Name,new("Achievement · "+badge.Name,earned,recent?"confetti":badge.Icon),badge.Tokens,recent));
        }
        return list.ToArray();
    }
}

// Insert one highlight between regular cards. The regular clock is suspended while a highlight is on screen.
sealed class HighlightQueue
{
    readonly long[] ready=new long[10];
    readonly int[] cursor=new int[10];
    int group,seen,index=-1;
    long remaining,last=-1,oneAt;
    Highlight? showing;
    public void Reset(){seen=0;index=-1;remaining=0;last=-1;showing=null;}
    public void Advance(long now,ref long began){
        if(showing==null||last<0)return;
        long used=Math.Min(remaining,Math.Max(0,now-last));remaining-=used;began+=used;
    }
    public Snapshot Step(Snapshot normal,Options opts,long now,bool pinned){
        var config=opts.Highlights;
        var choices=normal.Data.Suggestions;
        if(choices!=null)choices=choices.Where(h=>h.Group<4?config.CanShow(opts):opts.Local.Accept(h,opts)).ToArray();
        if(normal.Desktop.Mode!="Codex"||normal.Reason!=""||choices is not {Length:>0}){
            Reset();return normal;
        }
        last=now;
        if(pinned)return normal;
        if(showing!=null){
            if(remaining>0&&choices.Any(h=>h.Group==showing.Group&&h.Label==showing.Label&&(!h.Tokens||opts.Tokens)))return normal with{Cards=[showing.Card],Index=0};
            showing=null;remaining=0;oneAt=now;
            return normal;
        }
        if(index<0){index=normal.Index;oneAt=now;return normal;}
        if(normal.Index==index&&(normal.Cards.Length>1||now-oneAt<opts.Interval))return normal;
        oneAt=now;index=normal.Index;seen++;
        int[] delays=[..config.Delays(),10,3,10,15,5,15];
        bool Allowed(Highlight h)=>delays[h.Group]>0&&now>=ready[h.Group]&&(!h.Tokens||opts.Tokens);
        bool urgent=choices.Any(h=>h.Priority&&Allowed(h));
        if(seen<config.Spacing&&!urgent)return normal;
        for(int i=0;i<delays.Length;i++){
            int category=(group+i)%delays.Length;
            var matches=choices.Where(h=>h.Group==category&&Allowed(h)&&(!urgent||h.Priority)).ToArray();
            if(matches.Length==0)continue;
            showing=matches[cursor[category]++%matches.Length];group=(category+1)%delays.Length;
            ready[category]=now+delays[category]*60L;
            remaining=Math.Clamp(opts.Interval,12,60);seen=0;
            return normal with{Cards=[showing.Card],Index=0};
        }
        return normal;
    }
}
