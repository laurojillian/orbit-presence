using System.Windows;
using System.Windows.Controls;

namespace Orbit;
static partial class Tests{
    static void CheckActivityEngine(DesktopView v,Stats d,Options o){
        var at=DateTime.UtcNow;
        var engine=new ActivityEngine();
        var busy=v with{Busy=true,Mode="Codex",Valid=true,Private=false};
        var idle=busy with{Busy=false};
        var data=d with{Hook="",LastHook=default,Id=Guid.NewGuid().ToString(),HistoryUsage=CodexPeriods.Sample};
        var edit=new Signal("after-edit",at);
        var wrapper=new Signal("working",at.AddMilliseconds(120));
        var selected=engine.Resolve(data,busy,[edit,wrapper],at.AddMilliseconds(140));
        Check(selected.Hook=="after-edit"&&engine.Trace.History.Length==2,"A generic wrapper cannot immediately mask an edit");
        var thinking=engine.Resolve(data,busy,[],at.AddSeconds(3));
        Check(thinking.Hook=="thinking"&&engine.Trace.Inferred,"Busy desktop after an edit infers thinking");
        Check(engine.Resolve(data,idle,[],at.AddSeconds(5)).Hook!="thinking"&&!engine.Trace.Inferred,"No inferred thinking on a quiet desktop");
        var cmd=new Signal("command",at.AddSeconds(6));
        Check(engine.Resolve(data,busy,[cmd],at.AddSeconds(6)).Hook=="command","Concrete activity promptly replaces inferred status");
        var wait=new Signal("waiting",at.AddSeconds(7));
        Check(engine.Resolve(data,busy,[wait],at.AddSeconds(7)).Hook=="waiting","Approval takes priority");
        Check(engine.Resolve(data,busy,[new("done",at.AddSeconds(8))],at.AddSeconds(8)).Hook=="done","Completion ends an action");
        Check(engine.Resolve(data with{Id="other"},idle,[],at.AddSeconds(9)).Hook==""&&engine.Trace.History.Length==0,"Session switch clears activity history");
        engine.Clear(at.AddSeconds(10));
        Check(engine.Resolve(data,idle,[edit],at.AddSeconds(11)).Hook==""&&engine.Trace.History.Length==0,"Privacy cutoff drops old actions");
        var batch=Enumerable.Range(12,20).Select(i=>new Signal("test",at.AddSeconds(i))).ToArray();
        engine.Resolve(data,idle,batch,at.AddSeconds(32));
        Check(engine.Trace.History.Length==8&&engine.Trace.History[0]==batch.Last(),"Recent events stay bounded and ordered");
        var options=o with{ActivityMode=ActivityMode.Live,Interval=12,Layout=Layout.Classic(),Rotate=true,Details=true};
        Snapshot During(ActivityMode mode){
            var clock=new RotationClock();var cfg=options with{ActivityMode=mode};
            clock.Step(busy,data with{Hook="edit",LastHook=DateTime.UtcNow},cfg,10);
            return clock.Step(busy,data with{Hook="command",LastHook=DateTime.UtcNow},cfg,23);
        }
        Check(During(ActivityMode.Live) is {Cards.Length:1,Current.Icon:"terminal"},"Live Activity pins new actions through rotation boundaries");
        Check(During(ActivityMode.Balanced) is {Cards.Length:>1,Index:1},"Balanced rotates after the introduction");
        var stats=options with{ActivityMode=ActivityMode.Statistics};
        var running=data with{Hook="edit",LastHook=DateTime.UtcNow};
        Check(new RotationClock().Step(busy,running,stats,50).Cards.Length>1,"Statistics skips the intro");
        foreach(var mode in Enum.GetValues<ActivityMode>()){
            var settings=options with{ActivityMode=mode};
            var clock=new RotationClock();
            Check(clock.Step(busy,running with{Hook="waiting"},settings,51).Current.Icon=="waiting"&&
                clock.Step(busy,running with{Hook="done"},settings,52).Current.Icon=="completed"&&
                clock.Step(busy with{Private=true},running,settings,53).Reason=="Private chat","Privacy and interruptions · "+mode);
        }
        var hold=new RotationClock();
        hold.Step(idle,data,options,100);
        hold.Step(busy,running,options,115);
        Check(hold.Step(idle,data,options,146).Index==1,"Live resumes the previously interrupted statistic");
        Check(OptionsDefault()&&Profile.Examples().All(p=>p.Apply(stats).ActivityMode==ActivityMode.Statistics),"Legacy settings default to Live and profiles retain the chosen mode");
        static bool OptionsDefault()=>JsonSerializer.Deserialize<Options>("{}")!.ActivityMode==ActivityMode.Live;
        var gate=new ActivityPacer();
        gate.Record(100);
        Check(gate.Delay(100,true,false)==1100&&gate.Delay(1250,true,false)==0&&gate.Delay(1250,false,false)>0&&gate.Delay(760,true,true)==0,"Faster distinct artwork with priority and duplicate pacing");
        long due=100;
        for(int i=1;i<5;i++){due+=gate.Delay(due,true,false);gate.Record(due);}
        Check(gate.Delay(due,true,true)>0&&gate.Delay(due,true,false)<=5000&&gate.Delay(20150,true,false)==0,"Burst budget spreads tool changes across the rolling window");
        using var fired=new ManualResetEventSlim();
        using var inbox=new HookInbox(()=>fired.Set());
        var id=Guid.Parse(data.Id);
        HookInbox.Publish(id,"command");HookInbox.Publish(id,"after-command");HookInbox.Publish(Guid.NewGuid(),"working");
        Check(fired.Wait(1800),"Real filesystem notification wakes the activity loop");
        var arrivals=new List<Signal>();
        bool complete=SpinWait.SpinUntil(()=>{arrivals.AddRange(inbox.Drain(data.Id));return arrivals.Count>=2;},1800);
        Check(complete&&arrivals.Select(x=>x.Key).SequenceEqual(["command","after-command"])&&Signal.Read(data.Id).Key=="after-command","Two fast atomically replaced hooks reach only the selected session");
        var agent=new Agent(options);
        var shell=new Shell(agent,true);
        void Click(string name)=>shell.Get<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click("Nav5");Click("RotationTab");
        foreach(var mode in new[]{ActivityMode.Balanced,ActivityMode.Statistics,ActivityMode.Live}){
            Click(mode==ActivityMode.Live?"LiveChoice":mode==ActivityMode.Balanced?"BalanceChoice":"StatsChoice");
            Click("Save");Check(agent.Options.ActivityMode==mode,"Save activity preference · "+mode);
        }
        agent.ActivityTrace=engine.Trace;agent.Live=During(ActivityMode.Live);
        Click("Nav0");Click("ShowHistory");shell.Render();
        Check(shell.Get<TextBlock>("RecentEvents").Text.Contains("Running tests"),"Dashboard shows recent categories");
        agent.Paused=true;shell.Render();
        Check(!shell.Get<TextBlock>("RecentEvents").Text.Contains("Running tests")&&shell.Get<TextBlock>("SyncStatus").Text=="Hidden","Pause hides the activity monitor");
        shell.Cleanup();
    }
}
