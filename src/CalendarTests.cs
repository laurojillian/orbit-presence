using System.Windows.Controls;
namespace Orbit;
static partial class Tests
{
    static void CheckCalendar(DesktopView view,Stats stats,Options opts){
        var china=TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
        var utc=ReportClock.Resolve("UTC");var berlin=ReportClock.Resolve("Europe/Berlin");
        var now=new DateTimeOffset(2026,1,1,18,0,0,TimeSpan.Zero);
        long seconds=now.ToUnixTimeSeconds();
        var day=new DateOnly(2026,1,1);
        Check(china.DayAt(seconds)==day.AddDays(1)&&utc.DayAt(seconds)==day&&berlin.DayAt(seconds)==day,"Statistics calendar independent of Windows");
        Check(utc.DayAt(utc.StartOfDay(now)-1)==day.AddDays(-1)&&utc.DayAt(utc.StartOfDay(now))==day,"UTC midnight and year rollover");
        Check(berlin.StartOfDay(now)==utc.StartOfDay(now)-3600&&berlin.StartOfDay(now.AddMonths(6))==utc.StartOfDay(now.AddMonths(6))-7200,"Berlin winter and summer boundaries");
        var spring=new DateTimeOffset(2026,3,29,12,0,0,TimeSpan.Zero);
        var fall=new DateTimeOffset(2026,10,25,12,0,0,TimeSpan.Zero);
        Check(berlin.StartOfDay(spring.AddDays(1))-berlin.StartOfDay(spring)==23*3600&&
              berlin.StartOfDay(fall.AddDays(1))-berlin.StartOfDay(fall)==25*3600,"Berlin 23-hour and 25-hour calendar days");
        var hours=new long[24];hours[1]=201;hours[2]=9;
        var row=new DayLog(1200,100,300,4,91,true,hours,50,80);
        var starting=china.At(now.AddHours(-2));
        var old=new LogBook(new(){{day.AddDays(1),row}},new(){{"project",90}},new(starting,true),china.Id);
        var updated=ReportClock.Move(old,china,utc,now);
        Check(updated.Days.Count==1&&updated.Days[day] is {Chat:100,Code:300,Imported:130,Tokens:1200}&&
              updated.Days[day].Hours![17]==201&&updated.Days[day].Hours![18]==9&&updated.Tracking?.Since==utc.At(now.AddHours(-2))&&
              old.Days[day.AddDays(1)].Hours![1]==201,"Move single-day measurements across midnight including restored seconds and hours");
        Check(ReportClock.Move(updated,utc,utc,now).Days==updated.Days,"Idempotent UTC conversion");
        Check(ReportClock.Move(old,china,utc,now.AddDays(2)).Days==old.Days,"Do not reassign ambiguous old daily aggregates");
        var root=Path.Combine(Paths.Home,"calendar");Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root,"analytics.json"),JsonSerializer.Serialize(old,new JsonSerializerOptions{IgnoreReadOnlyProperties=true}));
        var tokens=Path.Combine(root,"daily-tokens.json");
        var counter=new DailyCounter(tokens);counter.Observe(800,starting);counter.Observe(2000,starting);
        var history=new Analytics(root);
        history.SetZone("UTC",now);
        Check(history.Current.Today==day&&history.Attach(stats,day) is {TodayTokens:1200,Period.TodaySeconds:400},"Migrated overview and Discord daily cards agree");
        Check(new DailyCounter(tokens).Observe(2012,utc.At(now))==1212,"Retain local token baseline when shifting the date");
        history.Observe(view,stats with{Lifetime=2012,Ok=true,Sessions=1},seconds,day,true,true);
        history.Observe(view,stats with{Lifetime=2020,Ok=true,Sessions=1},seconds+2,day,true,true);
        history.Save();
        var reloaded=new Analytics(root);
        reloaded.SetZone("UTC",now.AddSeconds(3));
        Check(reloaded.Current.Days.Count==1&&reloaded.Current.Days[day] is {Tokens:1220,Time:402,Imported:130}&&
            reloaded.Current.Days[day].Hours![18]==11,"Restart keeps the new day and observed deltas exactly once");
        var agent=new Agent(opts with{StatsZone="UTC",Share=false});
        agent.History.Current=reloaded.Current;agent.Live=Presence.Build(view,stats,opts,1,0);
        var shell=new Shell(agent,true);
        shell.HistoryResult=new(day,"UTC",new long[7],new long[24],0,0);shell.Navigate(1);shell.SelectRange(0);
        Check(shell.Get<TextBlock>("ReportDay").Text.Contains("Jan 1, 2026  ·  UTC")&&
            shell.Get<Button>("StatsZone").Content.ToString()!.Contains("UTC"),"Selected statistics zone shown in System and Today");
        shell.SetAccount(new(1,2,9000,5000,10,new Dictionary<DateOnly,long>{{day,5000}},now.LocalDateTime));shell.SelectRange(0);
        Check(shell.Get<TextBlock>("ReportDay").Text.Contains("Profile  5k")&&shell.Get<TextBlock>("AccountSource").Text.Contains("Profile"),"Show profile total separately alongside local history");
        shell.Cleanup();
    }
}
