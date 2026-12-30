using System.Windows;
using System.Windows.Controls;

namespace Orbit;
static partial class Tests
{
    static void CheckTimeHistory(DesktopView v,Stats d,Options opts){
        var start=DateTime.Today.AddDays(-5).AddHours(9);
        var end=start.AddHours(2);
        var date=DateOnly.FromDateTime(start);
        var hours=new long[24];hours[10]=80;
        DayLog row=new(50,20,180,4,91,true,hours);
        LogBook old=new(new(){{date,row}},new(){{"project",35}});
        LogBook Migrate(DateTime? install,DateTime? written,long chat=120,long code=880)=>
            TrackingInfo.Upgrade(old,chat,code,install,written,end.AddDays(1));
        var migrated=Migrate(start,end);
        Check(migrated.Days[date] == (row with{Chat=120,Code=880,ImportedChat=100,ImportedCode=700})&&
            migrated.Projects["project"]==35&&migrated.Days[date].PeriodSeconds==200&&old.Days[date]==row,
            "Restore only missing time by mode, preserving periods, projects, tokens and measured hours");
        Check(ReferenceEquals(migrated,TrackingInfo.Upgrade(migrated,200,950,start,end,end)),"Already migrated history cannot replay");
        Check(Migrate(start,end.AddDays(1)).Days[date].Time==1000,"Later upgrades can still identify a single pre-log day");
        foreach(var x in new[]{Migrate(null,end),Migrate(start,null),Migrate(start.AddDays(-1),end),Migrate(start,start.AddSeconds(5))})
            Check(x.Tracking is {UndatedChat:100,UndatedCode:700}&&x.Days[date].Time==200,"Ambiguous legacy time stays in All time");
        Check(Migrate(start,end,10).Days[date].Time==200,"Stale counter cannot reduce dated totals or trigger inference");
        LogBook empty=new(new(),new());
        Check(TrackingInfo.Upgrade(empty,20,60,start,end,end).Days[date].Imported==80,"Upgrade before first daily entry");
        Check(TrackingInfo.Upgrade(empty,20,60,start,end.AddDays(1),end.AddDays(2)).Days.Count==0,"No invented date for multi-day balances");
        Check(TrackingInfo.Upgrade(empty,0,0,start,null,end).Tracking==new TrackingInfo(end),"Fresh tracking starts at launch");
        var dir=Path.Combine(Paths.Home,"upgrade");
        var assets=Directory.CreateDirectory(Path.Combine(dir,"Assets")).FullName;
        foreach(var name in new[]{"chat.gif","codex.gif","working.gif"}){
            string path=Path.Combine(assets,name);
            File.WriteAllText(path,"marker");File.SetCreationTime(path,start);
        }
        Directory.SetCreationTime(dir,start);Directory.SetCreationTime(assets,start);
        string counter=Path.Combine(dir,"active-seconds.txt");
        File.WriteAllText(counter,"120\n880");File.SetLastWriteTime(counter,end);
        File.WriteAllText(Path.Combine(dir,"analytics.json"),JsonSerializer.Serialize(new{old.Days,old.Projects},new JsonSerializerOptions{IgnoreReadOnlyProperties=true}));
        var history=new Analytics(dir);
        Check(history.BeginTracking(120,880,end)==(120,880)&&history.Warning==""&&history.Current.Days[date].Imported==800,"Migrate an on-disk legacy ledger without increasing lifetime");
        var next=new Analytics(dir);
        Check(next.BeginTracking(220,1580,end)==(120,880)&&next.Current.Tracking is {Estimated:true},"Restart ignores stale compatibility copy");
        var report=next.Current;
        Check(report.Csv().Contains(",50,120,880,4,91,100,700")&&next.Attach(d,date).Period is {TodaySeconds:1000,WeekSeconds:1000}&&
              WindowStats.Make(null,report,date,date).Seconds==1000,"CSV, presence and recap use the restored total once");
        var agent=new Agent(opts with{Share=false});
        agent.History.Current=report;agent.Live=Presence.Build(v,d,opts,1,0);agent.Seconds=1000;
        var shell=new Shell(agent,true);shell.Navigate(1);shell.SelectRange(0);
        string line=shell.Get<TextBlock>("TrackingSince").Text;
        Check(line.Contains("Tracking since")&&line.Contains("setup estimate")&&line.Contains("00:13:20 restored")&&
            shell.Get<TextBlock>("RunStats").Text.Contains("50s"),"Tracking since and restore labels leave average periods unchanged");
        shell.Get<Button>("DetailsTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));shell.Render();
        Check(shell.Get<TextBlock>("TrackingBreakdown").Text.Contains("already included"),"Explain the restored balance in session details");
        shell.Cleanup();
        next.Reset();
        Check(new Analytics(dir).BeginTracking(120,880,end)==(0,0),"Reset cannot resurrect old time");
    }
}
