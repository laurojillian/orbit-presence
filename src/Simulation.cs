namespace Orbit;

sealed record Scene(string Section,string Name,Card Card,int Seconds);
sealed record Simulation(Options Settings,string App,Scene[] Scenes)
{
    internal static readonly string[] Icons=["editing","thinking","testing","debugging","image","agents","searching","terminal","compact","working","completed","waiting","idle","codex","chat","trophy","flame","rocket","diamond","star","confetti"];
    internal static readonly string[] Labels=["Editing files","Thinking","Running tests","Debugging","Generating an image","Running an agent","Searching the web","Running a command","Compacting context","Working","Response complete","Waiting for approval","Idle","Using Codex","Using ChatGPT","Trophy","Streak flame","Launch","Diamond","Pulse star","Confetti"];
    public static string Label(string key)=>Labels[Array.IndexOf(Icons,key)];
    public int Duration=>Scenes.Sum(x=>x.Seconds);
    public int Start(int index)=>Scenes.Take(index).Sum(x=>x.Seconds);
    public int At(double elapsed){
        if(elapsed<0)return -1;
        for(int i=0;i<Scenes.Length;i++){
            elapsed-=Scenes[i].Seconds;
            if(elapsed<0)return i;
        }
        return -1;
    }
    public static Simulation Build(Options opts,int plan,string app,int action){
        // No real session, alias, profile name, local project or hook input enters the demo.
        var settings=opts with{ProfileStats=true,Alias="",Profiles=null,FixedProfile=-1};
        var view=new DesktopView(true,true,app,"GPT-6","High",true,false,true);
        var stats=new Stats(127,3245000,8,4,"example","Orbit Demo","","",48350,new(48350,41000,15000,7350),true,"",default,4260,15600,78500,Period:new(340000,1540000,4200,16000,7,"GPT-6",4200),Official:ProfileNumbers.Sample,HistoryUsage:CodexPeriods.Sample);
        List<Scene> frames=[];
        if(plan==Layout.Presets.Length+2){
            if(app=="Codex"&&settings.Totals&&settings.Code){
                foreach(var h in Highlights.Examples()){
                    if(h.Tokens&&!settings.Tokens||h.Group==9&&!settings.Timer)continue;
                    frames.Add(new("Smart rotation",h.Label,h.Card,settings.Interval));
                }
            }
            return new(settings,app,frames.ToArray());
        }
        var list=plan==1?Enumerable.Range(0,Layout.Presets.Length).ToArray():new[]{plan-2};
        int elapsed=0;
        foreach(int n in list){
            var layout=n<0?settings.Layout??Presence.Default:Layout.Preset(n);
            string section=n<0?"Current cards":Layout.Presets[n];
            if(layout.Error()!=null)continue;
            foreach(var t in layout.Cards){
                if(!t.Enabled)continue;
                int index=action<0?frames.Count%Icons.Length:action;
                string icon=Icons[index];
                if(app=="ChatGPT")icon=action<0?new[]{"working","chat","idle"}[frames.Count%3]:icon is "chat" or "idle" or "working"?icon:"working";
                else if(icon=="chat")icon="codex";
                if(!opts.Details&&icon is not ("idle" or "chat" or "codex"))icon="working";
                var activity=icon switch{
                    "chat" or "codex"=>"Using "+app,
                    "working" when app=="ChatGPT"=>"ChatGPT · Responding",
                    _=>app+" · "+Label(icon)
                };
                var fields=new Fields(view,stats,settings,activity,icon,845+elapsed);
                if(fields.Render(t) is not Card c)continue;
                int duration=plan==1?20:t.Seconds>0?t.Seconds:settings.Interval;
                frames.Add(new(section,t.Name,c,duration));elapsed+=duration;
            }
        }
        return new(settings,app,frames.ToArray());
    }
}

sealed record Broadcast(Simulation Tour,long Tick,long Start)
{
    public double Elapsed=>Math.Max(0,Environment.TickCount64-Tick)/1000d;
    public Snapshot? Frame(double elapsed){
        int index=Tour.At(elapsed);
        if(index<0)return null;
        var scene=Tour.Scenes[index];
        return new(new(true,true,"Demo · "+scene.Section+" · "+Tour.App,Valid:true),new(),[scene.Card],0,Start,"");
    }
}

