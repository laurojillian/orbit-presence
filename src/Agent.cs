namespace Orbit;
sealed class Agent
{
    readonly Rpc rpc=new();
    public readonly ProfileFeed Feed=new();
    readonly LimitFeed limits=new();
    public readonly HistoryFeed UsageHistory=new();
    public volatile Options Options;
    public volatile bool Paused;
    public readonly Analytics History;
    public SentActivity? LastSent=>rpc.LastSent;
    public volatile string Protection="";
    public volatile bool StreamDetected;
    long resumeAt;
    int resetRequested;
    public long ResumeAt=>Interlocked.Read(ref resumeAt);
    string PauseFile=>Path.Combine(Paths.Home,"pause-until.txt");
    public void PauseFor(int minutes){
        EndDemo();
        long value=minutes>0?DateTimeOffset.UtcNow.ToUnixTimeSeconds()+minutes*60L:0;
        Interlocked.Exchange(ref resumeAt,value);
        Paused=minutes!=0;Refresh();
        try{Paths.Atomic(PauseFile,minutes<0?"-1":value.ToString());}catch{}
    }
    public bool ResumeIfDue(long now){
        long due=ResumeAt;
        if(!Paused||due<=0||now<due||Interlocked.CompareExchange(ref resumeAt,0,due)!=due)return false;
        Paused=false;Refresh();return true;
    }
    public void ResetHistory(){Interlocked.Exchange(ref resetRequested,1);Refresh();}
    public volatile Options? Effective;
    public volatile string ActiveName="Default";
    public volatile Broadcast? Demo;
    public void EndDemo(){if(Interlocked.Exchange(ref Demo,null)!=null)Refresh();}
    public void BeginDemo(Simulation tour){
        if(!Options.Share||Paused||tour.Scenes.Length==0||!tour.Settings.Share)return;
        Demo=new(tour,Environment.TickCount64,DateTimeOffset.UtcNow.ToUnixTimeSeconds()-845);
        Refresh();
    }
    public volatile Snapshot? Live;
    public volatile ActivityTrace ActivityTrace=Orbit.ActivityTrace.Empty;
    public volatile string HookStatus="Waiting for an event";
    public volatile string LastEvent="No events yet";
    public volatile string Link="Local preview";
    public string ArtworkStatus=>rpc.Artwork;
    public long Seconds,ChatSeconds,CodexSeconds;
    bool stop;
    long seq=0;
    readonly SemaphoreSlim signal=new(0,1);
    Task? loop;
    public string TimeFile=>Path.Combine(Paths.Home,"active-seconds.txt");
    public Agent(Options o){
        Options=o;
        History=new(Paths.Home);
        try{
            var until=Codex.Number(File.ReadAllText(PauseFile));
            if(until==-1){Paused=true;}
            else if(until>DateTimeOffset.UtcNow.ToUnixTimeSeconds()){resumeAt=until;Paused=true;}
        }catch{}
        try{
            var duration=File.ReadAllLines(TimeFile);
            ChatSeconds=Codex.Number(duration.ElementAtOrDefault(0)??"0");
            CodexSeconds=Codex.Number(duration.ElementAtOrDefault(1)??"0");
            Seconds=ChatSeconds+CodexSeconds;
        }catch{}
        try{
            if(Directory.Exists(Paths.Signals))
            foreach(var file in new DirectoryInfo(Paths.Signals).EnumerateFiles("*.txt"))
                if(Guid.TryParse(file.Name[..^4],out _)&&DateTime.UtcNow-file.LastWriteTimeUtc>TimeSpan.FromDays(1))file.Delete();
        }catch{}
    }
    void WriteTime(){try{Paths.Atomic(TimeFile,ChatSeconds+"\n"+CodexSeconds);}catch{}}
    public void Start(){
        (ChatSeconds,CodexSeconds)=History.BeginTracking(ChatSeconds,CodexSeconds,DateTime.Now);
        Seconds=ChatSeconds+CodexSeconds;
        History.SetZone(Options.StatsZone,DateTimeOffset.UtcNow);
        loop=Task.Run(Run);
    }
    void Wake(){if(signal.CurrentCount==0)try{signal.Release();}catch(SemaphoreFullException){}}
    public void Refresh(){Interlocked.Increment(ref seq);Wake();}
    async Task Run()
    {
        Task<DesktopView>? pending=null;
        Stats stats=new();DesktopView lastSeen=new();
        long lastUi=0,nextDb=0,nextSave=0,lastRevision=-1;
        RotationClock clock=new();
        var engine=new ActivityEngine();
        using var inbox=new HookInbox(Wake);
        ProfileRouter router=new();
        Profile? prior=null;
        long nextStream=0;string priorProtection="";
        while(!Volatile.Read(ref stop)){
            long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            ResumeIfDue(now);
            var revision=Interlocked.Read(ref seq);var opts=Options;
            if(revision!=lastRevision&&History.ZoneName!=opts.StatsZone)
                History.SetZone(opts.StatsZone,DateTimeOffset.FromUnixTimeSeconds(now));
            if(Interlocked.Exchange(ref resetRequested,0)==1){
                Interlocked.Exchange(ref ChatSeconds,0);Interlocked.Exchange(ref CodexSeconds,0);Interlocked.Exchange(ref Seconds,0);
                try{History.Reset();}catch{History.Warning="Unable to clear local statistics.";}
                WriteTime();nextDb=0;
            }
            if(!opts.Privacy.AutoStream)StreamDetected=false;
            else if(now>=nextStream||revision!=lastRevision){StreamDetected=Privacy.Streaming();nextStream=now+4;}
            DesktopView view=new();
            try{
                if(!Paused&&(opts.Chat||opts.Code)){
                    pending??=Task.Run(Desktop.Read);
                    if(await Task.WhenAny(pending,Task.Delay(2000))==pending){
                        var done=pending;pending=null;view=await done;
                        if(view.Valid){lastUi=now;lastSeen=view;}
                        else if(!view.Open||view.Front)lastSeen=new();
                        else if(!view.Front&&lastSeen.Valid)
                            view=lastSeen with{Front=false,Busy=lastSeen.Busy&&now-lastUi<20};
                    }
                    if((now>=nextDb||revision!=lastRevision||inbox.OtherSession(stats.Id)) && opts.Code){
                        stats=Codex.Read(History.Calendar);
                        nextDb=now+3;
                    }
                    if(!opts.Code)stats=new();
                    else {
                        var latest=Signal.Latest();
                        var age=(DateTime.UtcNow-latest.Utc).TotalSeconds;
                        HookStatus=latest.Utc==default?"Waiting for first event":age<90?"Receiving events":"Last event received";
                        LastEvent=latest.Utc==default?"No events yet":ActivityInfo.Describe(latest.Key)+" · "+latest.Utc.ToLocalTime().ToString("MMM d, HH:mm:ss");
                        // The active session wins even when other sessions emit newer events.
                        var sig=Signal.Read(stats.Id);
                        stats=stats with{Hook=sig.Key,LastHook=sig.Utc};
                    }
                }
            }catch{view=new();pending=null;}
            if(Volatile.Read(ref stop))break;
            if(revision!=Interlocked.Read(ref seq))continue;
            stats=stats with{ChatSeconds=ChatSeconds,CodeSeconds=CodexSeconds};
            var profile=router.Pick(opts,view,stats,now,DateTime.Now);
            var scoped=profile?.Apply(opts)??opts;
            string protection=opts.Privacy.Resolve(view,stats,scoped,StreamDetected,out var active);
            if(profile?.Hide==true)protection="Hidden by profile";
            if(Paused)protection="Paused";
            Protection=protection;
            bool observe=protection==""&&active.Code&&active.Details&&view is {Open:true,Valid:true,Private:false,Mode:"Codex"}&&
                         (view.Front||active.Background)&&stats.Ok&&stats.Id!="";
            var events=inbox.Drain(observe?stats.Id:"");
            if(observe)stats=engine.Resolve(stats,view,events,DateTime.UtcNow);
            else engine.Clear(DateTime.UtcNow);
            ActivityTrace=engine.Trace;
            bool switching=revision!=lastRevision||!ReferenceEquals(prior,profile)||priorProtection!=protection;
            priorProtection=protection;
            DateOnly today=History.Calendar.DayAt(now);
            if(!Paused||!opts.Code)History.Refresh(now,opts.Code);
            stats=History.Attach(stats,today);
            bool showHistory=protection==""&&Demo==null&&stats.Ok&&Fields.WantsHistory(active,view);
            var periods=UsageHistory.Request(false,showHistory?(Fields.NeedsAll(active)?HistoryRange.Full(today,History.ZoneName):HistoryRange.Live(today,History.ZoneName,Fields.NeedsMonth(active))):null);
            stats=stats with{HistoryUsage=CodexPeriods.From(periods,today,History.ZoneName)};
            var usage=Feed.Request(false,protection==""&&active.Share&&Demo==null&&Fields.WantsProfile(active,view)).Data;
            stats=stats with{Official=usage==null?null:ProfileNumbers.From(usage,today),
                Suggestions=[..Highlights.Build(usage,History.Current,active),..SmartLocal.Build(periods,History.Current,active,now)]};
            var snap=clock.Step(view,stats,active,now,switching);
            prior=profile;
            ActiveName=profile?.Name??"Default";Effective=active;
            if(protection!="")snap=new(view,stats,[new("No activity",protection,"idle")],0,0,protection);
            lastRevision=revision;
            if(Paused)snap=new(new(),stats,[new("Paused","Sharing is paused","idle")],0,0,"Paused");
            // Decorate the final selection, including highlights and priority events.
            var allowance=limits.Poll(Demo==null&&CodexLimits.Enabled(snap,active),DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            snap=snap with{Limits=allowance.Data,LimitStatus=allowance.Status};
            // Credit the same measured seconds once to both the daily and the since-setup counters.
            long credited=History.Observe(view,stats,now,today,snap.Reason==""&&(view.Front||view.Busy),protection==""&&!view.Private);
            if(credited>0){
                if(view.Mode=="Codex")Interlocked.Add(ref CodexSeconds,credited);
                else Interlocked.Add(ref ChatSeconds,credited);
                Interlocked.Add(ref Seconds,credited);
            }
            if(now>=nextSave){History.Save();WriteTime();nextSave=now+30;}
            Live=snap;
            var outgoing=snap;
            var demo=Demo;
            if(demo!=null){
                var frame=demo.Frame(demo.Elapsed);
                if(frame==null||Paused||!active.Share||view.Private||snap.Reason!="")
                    Interlocked.CompareExchange(ref Demo,null,demo);
                else {outgoing=frame;active=demo.Tour.Settings;}
            }
            if(revision!=Interlocked.Read(ref seq)||Volatile.Read(ref stop))continue;
            try{
                if(switching||demo!=null&&!ReferenceEquals(demo,Demo))await rpc.Close();
                if(revision!=Interlocked.Read(ref seq)||Volatile.Read(ref stop))continue;
                await rpc.Sync(outgoing,active);
                Link=protection!=""?protection:rpc.Status;
                if(demo!=null&&rpc.Status!="Connected to Discord")Interlocked.CompareExchange(ref Demo,null,demo);
            }catch{Link="Discord unavailable";if(demo!=null)Interlocked.CompareExchange(ref Demo,null,demo);}
            int interval=view.Mode=="Codex"&&!Paused?1000:2200;
            await signal.WaitAsync(Math.Min(interval,rpc.NextCheckMs));
        }
        await rpc.Close();History.Save();WriteTime();
    }
    public async Task Stop(){
        Volatile.Write(ref stop,true);Feed.Stop();limits.Stop();UsageHistory.Stop();Refresh();
        if(loop!=null)await Task.WhenAny(loop,Task.Delay(4400));
        rpc.Dispose();WriteTime();
    }
}
