using System.Windows;
using System.Windows.Controls;
namespace Orbit;
static partial class Tests
{
    static void CheckOfficial(DesktopView v,Stats d,Options initial){
        var opts=initial with{Layout=Layout.Preset(4),ProfileStats=true,Interval=12,ActivityMode=ActivityMode.Balanced};
        var fixture=ProfileNumbers.Sample with{Best=95,Streak=1,Turn=91000};
        var stats=d with{Official=fixture};
        Snapshot At(int n,Options? o=null)=>Presence.Build(v,stats,o??opts,1,n);
        var cards=At(12);
        Check(cards.Cards.Length==4&&cards.Current.State=="Current 1 day · Best 95 days"&&
            At(24).Current.State=="2.15B lifetime · 42.05M daily peak"&&At(36).Current.State=="25h 16m 40s"&&At(48).Index==0,"All five official statistics rotate and wrap with the configured interval");
        Check(At(15,opts with{ProfileStats=false}).Cards.Length==1&&At(15,opts with{Totals=false}).Cards.Length==1&&
            At(15,opts with{Code=false}).Reason!=""&&At(15,opts with{Tokens=false}).Cards.Length==3,"Master switch, detection, totals and token restrictions");
        Check(Presence.Build(v with{Mode="ChatGPT"},stats,opts,1,0).Cards.Length==1&&
            Presence.Build(v with{Private=true},stats,opts,1,0).Reason!=""&&Presence.Build(v,stats with{Official=null},opts,1,12).Cards.Length==1,"Profile preset skips private, unrelated and unavailable activity");
        Check(Fields.WantsProfile(opts,v)&&!Fields.WantsProfile(opts with{ProfileStats=false},v)&&!Fields.WantsProfile(opts with{Layout=Layout.Classic()},v)&&
            !Fields.WantsProfile(opts,v with{Private=true})&&!Fields.WantsProfile(opts,v with{Mode="ChatGPT"})&&
            !Fields.WantsProfile(opts with{Layout=new([Layout.OfficialCards()[1]]),Tokens=false},v),"Fetch only when a permitted card needs account data");
        var custom=new Fields(v,stats,opts,"Working","working",100);
        Check(custom.Render(new("Mix","{profile_streak}","{streak} local days")) is {Details:"1 day",State:"5 local days"},"Legacy counters keep local meaning");
        Check(new Fields(v,stats,opts with{Tokens=false},"Working","working",100).Render(new("Private","Peak {profile_peak_date}","Daily total"))==null,"Hidden token dates also disappear from line one");
        var combined=opts with{Layout=new([Layout.AllTime,Layout.OfficialCards()[1]])};
        var both=stats with{HistoryUsage=CodexPeriods.Sample};
        var rotation=Presence.Build(v,both,combined,1,0);
        Check(rotation.Cards.Length==2&&rotation.Cards.All(c=>c.State.Contains("2.15B"))&&rotation.Cards[0].State.Contains("profile tokens"),"Both stock cards share one profile lifetime");
        Check(!Fields.WantsHistory(combined,v)&&!Fields.NeedsAll(combined)&&Presence.Build(v,both with{HistoryUsage=null},combined,1,0).Cards.Length==2,"The shared profile lifetime does not require local history");
        Check(Presence.Build(v,both with{Official=null},combined,1,0).Cards.All(c=>!c.State.Contains("3.25M")),"Profile outage never switches shared totals to local");
        var localOnly=combined with{ProfileStats=false};
        Check(Fields.NeedsAll(localOnly)&&Presence.Build(v,both,localOnly,1,0).Cards is [{Details:"Codex · Local history"}],"Profile opt-out keeps the local card labeled");
        Check(Fields.ResolveAllTime(Layout.AllTime,combined with{Layout=new([Layout.AllTime,Layout.OfficialCards()[1] with{Enabled=false}])}).Details=="Codex · Local history","Disabled profile cards do not authorize a new value");
        var edited=Layout.AllTime with{State="Local {lifetime_tokens}"};
        Check(Fields.ResolveAllTime(edited,combined)==edited,"Custom lifetime templates keep their local source");
        var clock=new RotationClock();clock.Step(v,stats,opts,100);
        Check(clock.Step(v,stats,opts,112).Current==cards.Current&&clock.Step(v,stats with{Hook="waiting",LastHook=DateTime.UtcNow},opts,114).Current.Icon=="waiting"&&
            clock.Step(v,stats,opts,146).Cards.Length==1&&clock.Step(v,stats,opts,154).Current==cards.Current,"Resume interrupted streak card after a priority event");
        var payload=Presence.Payload(cards,opts).ToJsonString();
        Check(payload.Contains("95 days")&&!payload.Contains("42.05M")&&!payload.Contains("2026-")&&!payload.Contains("profile_"),"Discord payload contains only the rendered card");
        var date=new DateOnly(2026,6,9);
        var report=new AccountUsage(1,2,100,60,30,new Dictionary<DateOnly,long>{{date.AddDays(-1),60},{date.AddDays(-2),40}},DateTime.Now);
        var numbers=ProfileNumbers.From(report,date);
        Check(numbers is {Today:null,Week:60,Month:100,Last:60}&&numbers.PeakDate==date.AddDays(-1)&&numbers.LastDate==numbers.PeakDate,"Dated totals respect gaps, Monday and month boundaries");
        Check(ProfileNumbers.From(report with{Days=new Dictionary<DateOnly,long>()},date) is {Last:null,LastDate:null,PeakDate:null,Week:null},"Missing daily series keeps summary available");
        var simulation=Simulation.Build(opts with{ProfileStats=false},0,"Codex",-1);
        Check(simulation.Scenes.Length==4&&simulation.Scenes[1].Card.State=="Current 8 days · Best 34 days","Simulator uses synthetic official values even before enabling sharing");
        int calls=0;
        var feed=new ProfileFeed(_=>Interlocked.Increment(ref calls)==1?Task.FromResult(report):Task.FromException<AccountUsage>(new IOException()));
        feed.Request(false,true);feed.Request(true,true);
        Check(SpinWait.SpinUntil(()=>feed.Request(false,true).Data==report,2000)&&calls==1,"Analytics and assistant use one asynchronous read");
        feed.Request(true,false);
        Check(feed.Request(false,true).Data==report,"Closing Analytics retains the active tray subscription");
        feed.Request(false,true,true);
        Check(SpinWait.SpinUntil(()=>feed.Request(false,true) is {Loading:false,Data:null,Error.Length:>0},2000)&&calls==2,"A failed refresh discards stale account data and backs off");
        feed.Stop();
        var pending=new TaskCompletionSource<AccountUsage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var delayed=new ProfileFeed(_=>pending.Task);delayed.Request(false,true);delayed.Request(false,false);pending.TrySetResult(report);
        Check(delayed.Request(false,false).Data==null,"Withdrawn demand cannot return data");delayed.Stop();
        var a=new Agent(initial with{Share=false,Layout=Layout.Classic()});
        var ui=new Shell(a,true);
        void Click(string id)=>ui.Get<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click("Nav5");Click("RotationTab");Click("AddStats");Click("AddStats");ui.Render();
        Check(!a.Options.ProfileStats&&a.Options.Layout!.Cards.Length==6&&!ui.Get<Button>("AddStats").IsEnabled,"Append is idempotent and only changes a draft");
        ui.Get<CheckBox>("ProfileStats").IsChecked=true;Click("Save");
        Check(a.Options.ProfileStats&&a.Options.Layout!.Cards.SequenceEqual(Layout.Classic().Cards.Concat(Layout.OfficialCards())),"Save appends three cards and preserves every existing card");
        var file=new DesignFile(1,a.Options.Layout!,true,12).Encode();
        Check(!file.Contains("ProfileStats")&&!file.Contains("95 days")&&DesignFile.Decode(file).Layout.Cards.Length==9,"Layouts cannot grant permission or export resolved numbers");
        ui.Cleanup();
    }
}
