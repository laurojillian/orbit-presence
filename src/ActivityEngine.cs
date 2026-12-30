namespace Orbit;

enum ActivityMode { Live, Balanced, Statistics }

// Publish the last known state atomically for startup and polling. The rename also
// carries the category so quick successive events cannot overwrite a queued read.
sealed class HookInbox : IDisposable
{
    readonly FileSystemWatcher? watch;
    readonly Action wake;
    readonly Queue<(string Id,Signal Sample)> pending=new();
    public HookInbox(Action wake){
        this.wake=wake;
        try{
            Directory.CreateDirectory(Paths.Signals);
            watch=new FileSystemWatcher(Paths.Signals){NotifyFilter=NotifyFilters.FileName};
            watch.Renamed+=Renamed;
            watch.Created+=(_,e)=>{if(e.Name?.EndsWith(".txt")==true)wake();};
            watch.Error+=(_,_)=>wake();
            watch.EnableRaisingEvents=true;
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public static void Publish(Guid session,string key){
        Directory.CreateDirectory(Paths.Signals);
        string id=session.ToString("D");
        var utc=DateTime.UtcNow;
        string temp=Path.Combine(Paths.Signals,$"{id}.{utc.Ticks}.{key}.{Guid.NewGuid():N}.tmp");
        try{
            File.WriteAllText(temp,key);
            File.SetLastWriteTimeUtc(temp,utc);
            File.Move(temp,Path.Combine(Paths.Signals,id+".txt"),true);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    void Renamed(object sender,RenamedEventArgs e){
        if(e.Name?.EndsWith(".txt")!=true)return;
        var parts=e.OldName?.Split('.');
        if(parts is [var id,var stamp,var key,_,"tmp"]&&e.Name==id+".txt"&&Guid.TryParseExact(id,"D",out _)&&
           ActivityInfo.Known(key)&&long.TryParse(stamp,out long ticks)&&ticks>0&&ticks<=DateTime.UtcNow.Ticks){
            lock(pending){
                if(pending.Count==64)pending.Dequeue();
                pending.Enqueue((id,new(key,new DateTime(ticks,DateTimeKind.Utc))));
            }
        }
        wake();
    }
    public Signal[] Drain(string session){
        lock(pending){
            var batch=pending.Where(x=>x.Id==session).Select(x=>x.Sample).ToArray();
            pending.Clear();
            return batch;
        }
    }
    public bool OtherSession(string session){
        lock(pending)return pending.Any(x=>x.Id!=session);
    }
    public void Dispose()=>watch?.Dispose();
}

sealed record ActivityTrace(string Label,bool Inferred,Signal[] History){
    public static readonly ActivityTrace Empty=new("",false,[]);
}

sealed class ActivityEngine{
    readonly List<Signal> recent=[];
    string session="";
    DateTime cutoff;
    public ActivityTrace Trace {get;private set;}=ActivityTrace.Empty;
    public void Clear(DateTime now){
        session="";recent.Clear();cutoff=now;Trace=ActivityTrace.Empty;
    }
    public Stats Resolve(Stats data,DesktopView view,Signal[] batch,DateTime now){
        if(session!=data.Id){recent.Clear();session=data.Id;}
        var fallback=new Signal(data.Hook,data.LastHook);
        foreach(var item in batch.Append(fallback)){
            if(!ActivityInfo.Known(item.Key)||item.Utc<=cutoff||item.Utc>now||(now-item.Utc).TotalMinutes>5||recent.Contains(item))continue;
            recent.Add(item);
        }
        recent.RemoveAll(x=>(now-x.Utc).TotalMinutes>5||x.Utc>now);
        recent.Sort((a,b)=>b.Utc.CompareTo(a.Utc));
        if(recent.Count>32)recent.RemoveRange(32,recent.Count-32);
        var chosen=recent.FirstOrDefault(new Signal("",default));
        // A generic wrapper completing can follow a real edit or shell action.
        // Never go back past a session boundary or replay a superseded action.
        if(chosen.Key is "working" or "tool"){
            var specific=recent.FirstOrDefault(x=>x.Key is not ("working" or "tool"));
            if(specific.Utc!=default&&specific.Key is not ("ready" or "ended" or "thinking")&&
                (now-specific.Utc).TotalSeconds<3)chosen=specific;
        }
        var result=data with{Hook=chosen.Key,LastHook=chosen.Utc};
        var info=ActivityInfo.Current(result,now);
        bool inferred=view.Busy&&(info==null||chosen.Key=="working")&&chosen.Key is not ("ended" or "done" or "interrupted");
        if(inferred){
            result=result with{Hook="thinking",LastHook=now};
            info=ActivityInfo.Current(result,now);
        }
        Trace=new(info?.Label??(view.Busy?"Working":"Using Codex"),inferred,recent.Take(8).ToArray());
        return result;
    }
}

// Allow a short burst of different actions without spending every send slot
// on rapidly changing numbers. A deferred tick always evaluates the latest state.
sealed class ActivityPacer{
    readonly Queue<long> sent=new();
    public int Delay(long now,bool changedIcon,bool priority){
        while(sent.TryPeek(out var old)&&now-old>=20050)sent.Dequeue();
        if(sent.Count==0)return 0;
        // Keep the first transition quick. Spread the rest across the window
        // so a sequence of tools cannot use every slot in the first few seconds.
        var gap=priority?650:changedIcon?sent.Count==1?1100:4700:5000;
        long due=sent.Last()+gap;
        if(sent.Count>=5)due=Math.Max(due,sent.Peek()+20050);
        return (int)Math.Max(0,due-now);
    }
    public void Record(long now)=>sent.Enqueue(now);
}
