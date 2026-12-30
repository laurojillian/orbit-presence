using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Imaging;
namespace Orbit;
static partial class Tests
{
    static HistoryTotals ExampleHistory(DateOnly today,string zone){
        var rng=new Random(948);var daily=new Dictionary<DateOnly,long>();var slices=new List<Slice>();
        var week=new long[7];var hours=new long[24];int wd=((int)today.DayOfWeek+6)%7;
        for(int i=0;i<334;i++){
            if(i>10&&rng.Next(10)<4)continue;
            var day=today.AddDays(-i);
            for(int j=0;j<20;j++){
                long n=rng.Next(15000,i==0?4200000:2100000);
                int hr=(int)(rng.NextDouble()*rng.NextDouble()*18+6);
                slices.Add(new(day,hr,i,day.ToDateTime(new TimeOnly(9,10)),j%3==0?"GPT-6 Mini":"GPT-6",
                    new[]{"Atlas","Orbit","Studio","Dashboard"}[i%4],new(n,n-14000,14000,n-26000,3200),100,100+j*1940));
                daily[day]=daily.GetValueOrDefault(day)+n;
                if(i==0)hours[hr]+=n;
                if(i<=wd)week[wd-i]+=n;
            }
        }
        var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var ticks=Enumerable.Range(0,60).Select(i=>new Tick(now-i*60,rng.Next(1000,330000))).ToArray();
        return new(today,zone,week,hours,1,wd+1){Daily=daily,From=new(1970,1,1),Slices=slices.ToArray(),Recent=ticks};
    }
    static void CheckSeven(DesktopView v,Stats d,Options o){
        var today=new DateOnly(2026,3,31);
        var h=ExampleHistory(today,"UTC");
        var report=new Overview(today,[],new(),true,ZoneName:"UTC");
        var summary=new TokenStats(h,new(1970,1,1),today);
        var total=h.Daily.Values.Sum();
        Check(summary.Usage.Total==total&&summary.Usage.Input+summary.Usage.Output==total&&summary.Usage.Cache<summary.Usage.Input&&summary.Usage.Reason<summary.Usage.Output,"Subsets do not inflate history totals");
        Check(summary.Top.Length==10&&summary.Top[0].Value==h.TodayTokens&&summary.Top[1].Value<=summary.Top[0].Value,"Top 10 current-range sessions by volume");
        Check(summary.Map.Sum()==total&&summary.Projects.Sum(p=>p.Value)==total&&summary.Models.Sum(p=>p.Value)==total,"Hours, project and model volumes reconcile");
        Check(new TokenStats(h,today,today).Usage.Total==h.TodayTokens,"Long chats scoped by date");
        Check(TokenStats.Trends(h)[2].To.Day==28&&TokenStats.Trends(h)[1].PriorFrom==report.Week.AddDays(-7),"Compare equal dates through February and matching weekdays");
        Check(TokenStats.Forecast(h)==h.Sum(report.Month,today)&&TokenStats.Forecast(h with{Partial=true})==null,"Month end and partial forecasts");
        Check(TokenStats.Minutes(h with{Recent=[new(0,20),new(1,10),new(3600,17),new(3601,19)]},3600) is {Length:60} bins&&bins.Sum()==27&&bins[59]==17&&bins[0]==10,"Rolling minute bins span midnight and exclude future events");
        var active=o with{Share=true,ProfileStats=false,Highlights=new(true,1),Local=new(true,true,true,true),Layout=Layout.Classic() with{Smart=true}};
        var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var list=SmartLocal.Build(h,report,active,now).ToArray();
        Check(list.Any(x=>x.Group==4)&&list.Any(x=>x.Group==5)&&list.Any(x=>x.Group==6)&&list.All(x=>x.Group<8),"Local record, pace and trend independent of official highlights, goals stay private");
        Check(!SmartLocal.Build(h,report,active with{Tokens=false},now).Any()&&!SmartLocal.Build(h with{Partial=true},report,active,now).Any()&&
            !SmartLocal.Build(h,report,active with{Totals=false},now).Any()&&!SmartLocal.Build(h,report,active with{Rotate=false},now).Any(),"Suppress incomplete, disabled or protected highlights");
        Check(!Profile.Examples()[1].Apply(active).Local.NeedTokens(active),"Default local permission is not inherited by custom profiles");
        var opt=active with{Local=new(Targets:true),Goals=new(0,100,200)};
        Check(SmartLocal.Build(h,report,opt,now).Count()==2,"Only explicitly enabled nonzero token targets can become cards");
        var moment=h with{Daily=new Dictionary<DateOnly,long>{{today,1200000}}};
        Check(SmartLocal.Build(moment,report,active,now).Any(x=>x.Group==7),"Monthly milestone reached on this date");
        var q=new HighlightQueue();long began=0;
        var normal=Presence.Build(v with{Mode="Codex",Front=true,Busy=false,Private=false},d with{Suggestions=[list.First(x=>x.Group==5)]},active,1,1);
        q.Step(normal,active,1,false);
        var flash=q.Step(normal with{Index=1},active,17,false);
        q.Advance(20,ref began);
        var newer=normal.Data.Suggestions![0] with{Card=new("new reading","updated","working")};
        var still=q.Step(normal with{Index=1,Data=normal.Data with{Suggestions=[newer]}},active,20,false);
        Check(flash.Current==still.Current&&flash.Current.Icon=="working"&&began==3,"A live change does not cut short the highlight or skip a regular card");
        Check(new Goals().Valid()&&!new Goals(-1).Valid()&&!new Goals(Hours:1000001).Valid(),"Validate editable goal limits");
        Check(CodexPeriods.From(h,today,"UTC")?.Lifetime==total&&Fields.NeedsAll(active),"Discord all time agrees with local history");
        Check(summary.Longest==19*1940,"Elapsed session spans use recorded endpoints");
        var agent=new Agent(active);agent.History.Current=report;agent.Live=normal;
        var ui=new Shell(agent,true){HistoryResult=h};ui.Navigate(0);
        void Click(string name)=>ui.Get<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(ui.Get<UniformGrid>("LiveStats").Children.Count==4&&ui.Get<UniformGrid>("PulseChart").Children.Count==60,"Dashboard has four metrics and 60 live minute bins");
        Click("More");ui.SelectRange(4);
        Check(ui.Get<UniformGrid>("HourCells").Children.Count==200&&ui.Get<StackPanel>("TopChats").Children.Count==21,"Token detail tab shows full weekday grid and ten session rows");
        Click("OverviewTab");ui.SelectRange(4);
        Check(ui.Get<UniformGrid>("Plot").Children.Count>=11&&((Border)ui.Get<UniformGrid>("ReportMetrics").Children[1]).ToolTip.ToString()!.Contains(Presence.Num(total)),"All time uses monthly history bars and the full local sum");
        Click("Nav10");Click("GoalsTab");ui.Render();
        Check(ui.Get<StackPanel>("GoalsList").Children.Count==5&&ui.Get<TextBlock>("GoalsPrivacy").Text=="Private goals","Five private goal editors");
        Click("WrappedTab");ui.Render();
        Check(ui.Get<Image>("WrappedImage").Source==null&&!ui.Get<Button>("WrappedSave").IsEnabled,"Unavailable profile never falls back to local history");
        var years=new Dictionary<DateOnly,long>{{new(2025,12,31),500},{new(2026,1,1),77},{new(2026,1,2),33},{new(2026,1,3),0},{new(2026,3,31),60}};
        var acct=new AccountUsage(1,3,670,500,700,years,DateTime.Now);
        var picked=Shell.ProfileYear(acct,2026);
        Check(picked.Count==3&&picked.Values.Sum()==170&&Shell.BestRun(picked.Keys)==2,"Profile years use positive dated values, never a lifetime shortcut");
        ui.SetAccount(acct);ui.Render();
        ui.Render();
        Check(ui.Get<TextBlock>("ProgressStatus").Text.StartsWith("Work + Codex profile dates"),"Profile caption survives repeated refresh ticks");
        Check(ui.Get<TextBlock>("WrappedNote").Text.Contains("170 tokens")&&ui.Get<TextBlock>("WrappedNote").Text.Contains("Lifetime   670")&&
            ui.Get<StackPanel>("WrappedProject").Visibility==Visibility.Collapsed,"Profile and lifetime totals are labeled separately and hide local project controls");
        Click("WrapLocal");ui.Render();
        Check(ui.Get<StackPanel>("WrappedProject").Visibility==Visibility.Visible&&ui.Get<Button>("WrappedSave").IsEnabled,"Local annual poster is still selectable");
        Click("GoalsTab");Click("WrappedTab");ui.Render();
        Check(ui.Get<StackPanel>("WrappedProject").Visibility==Visibility.Collapsed&&ui.Get<TextBlock>("WrappedNote").Text.Contains("Profile"),"Reopening Wrapped restores Profile");
        ui.SetAccount(acct with{Lifetime=872});ui.Render();
        Check(ui.Get<TextBlock>("WrappedNote").Text.Contains("differs")&&ui.Get<Image>("WrappedImage").Source!=null,"Missing account dates keep the reported year sum and flag summary differences");
        Check(ui.Get<Image>("WrappedImage").Source is BitmapSource {PixelWidth:1800,PixelHeight:1200}&&!ui.Get<CheckBox>("WrappedNames").IsChecked!.Value,"Wrapped export dimensions and hidden project by default");
        Click("Save");
        Check(agent.Options.Local==active.Local&&agent.Options.Goals==active.Goals,"Editor preserves the selected local categories and private goals");
        agent.Paused=true;ui.Render();
        Check(ui.Get<Image>("WrappedImage").Source==null&&ui.Get<StackPanel>("WrappedView").Visibility==Visibility.Collapsed,"Pause clears annual export");
        ui.Cleanup();
        Paths.Save(active);
        Check(Paths.Load().Local==active.Local&&Paths.Load().Goals==active.Goals,"Smart rotation 3.0 and goals settings roundtrip");
    }
}
