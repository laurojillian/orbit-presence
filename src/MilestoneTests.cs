using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Imaging;
namespace Orbit;
static partial class Tests
{
    static void CheckMilestones(DesktopView v,Stats d,Options opts){
        DateOnly end=new(2026,3,31);
        var starts=Enumerable.Range(0,500).Select(i=>new SessionStart(end.AddDays(-i/5),"M","secret",i==0?3:12)).ToArray();
        var report=new Overview(end,starts,new(),true);
        var days=Enumerable.Range(0,60).ToDictionary(j=>end.AddDays(-j),j=>j==0?400000000L:200000000L);
        var account=new AccountUsage(33,34,days.Values.Sum(),days.Values.Max(),36000,days,DateTime.Now);
        var badges=Milestones.Evaluate(account,report);
        Check(badges.Length==8&&badges.All(b=>b.Earned)&&badges.Count(b=>b.Private)==1,"Eight historical achievements including a private overnight start");
        Check(badges[0].Reached==end.AddDays(-99)&&badges[2].Reached==end.AddDays(-55)&&badges[4].Reached==end.AddDays(-30)&&badges[5].Reached==null,"Dated thresholds and unknown turn date");
        Check(Milestones.Evaluate(account with{Lifetime=days.Values.Sum()+1},report)[1] is {Earned:true,Reached:null},"Incomplete history does not invent an unlock date");
        Check(Milestones.Evaluate(null,report with{Sessions=[],Available=false}).All(b=>!b.Earned&&b.Value==null),"No unlocks from unavailable sources");
        Check(Milestones.Goal(7990000000)==10000000000&&Milestones.Goal(10000000000)==25000000000&&Milestones.Forecast(account)>0,"Forecast advances to the next lifetime goal");
        Check(Milestones.Forecast(account with{Days=new Dictionary<DateOnly,long>{{end,0}}})==null,"No forecast from one observation");
        var pairs=Milestones.Compare(account,end);
        Check(pairs[0].Delta==100&&pairs[1].Delta==50&&pairs[1].From.DayOfWeek==DayOfWeek.Monday,"Matched day and week to date");
        Check(pairs[2].To==new DateOnly(2026,3,28)&&pairs[2].PriorTo==new DateOnly(2026,2,28),"Short months use identical day counts");
        Check(Milestones.Compare(account with{Days=new Dictionary<DateOnly,long>{{end,3},{end.AddDays(-1),0}}},end)[0].Delta==null,"Zero denominator cannot generate a percent increase");
        var january=Milestones.Compare(account,new DateOnly(2027,1,1));
        Check(january[0].PriorFrom==new DateOnly(2026,12,31)&&january[1].From==new DateOnly(2026,12,28)&&
            january[2].PriorFrom==new DateOnly(2026,12,1),"Comparisons across January 1");
        var period=WindowStats.Make(account,report,end.AddDays(-2),end);
        Check(period is {Reported:3,Tokens:800000000,Average:266666666,High:400000000,Starts:15,StartHour:12,PeakHour:null},"Inclusive custom range with fallback to local start hour");
        var hours=new long[24];hours[7]=144;
        var measured=report with{Days=new(){{end,new(Code:144,Hours:hours)}}};
        Check(WindowStats.Make(account,measured,end,end).PeakHour==7,"Measured activity has priority over session starts");
        var cfg=opts with{ProfileStats=true,Rotate=true,Interval=12,Highlights=new(true,2),Layout=new([
            new("A","First","First card"),new("B","Second","Second card"),new("C","Third","Third card")])};
        var suggestions=Highlights.Build(account,report,cfg);
        Check(suggestions.Select(x=>x.Group).Distinct().Count()==4&&suggestions.Any(x=>x.Card.Icon=="confetti"&&x.Priority)
            &&suggestions.All(x=>x.Label!="Night Owl"&&!x.Card.State.Contains("secret")),"Priority cards, all four groups and no private award or project");
        Check(Highlights.Build(account,report,cfg with{Tokens=false}).All(x=>!x.Tokens)&&
            Highlights.Build(account,report,cfg with{Totals=false}).Length==0&&Highlights.Build(account,report,cfg with{ProfileStats=false}).Length==0&&
            Highlights.Build(account,report,cfg with{Highlights=new()}).Length==0,"Smart highlights honor sharing and field permissions");
        Check(Highlights.Build(account,report with{Today=end.AddDays(4)},cfg).All(x=>x.Group!=2&&x.Label!="Daily record"),"No old record alerts or stale weekly comparisons");
        var data=d with{Hook="",Suggestions=[suggestions.First(x=>x.Group==0)]};
        var clock=new RotationClock();
        var normal=v with{Front=true,Busy=false};
        Snapshot Step(long t)=>clock.Step(normal,data,cfg,t);
        Check(Step(1).Index==0&&Step(13).Index==1&&Step(25).Current.Icon=="rocket"&&Step(36).Current.Icon=="rocket"&&
            Step(37).Current.Details=="Third"&&Step(49).Index==0&&Step(61).Index==1,"Insert after two regular cards, preserve the next card and respect cooldown");
        var urgent=new RotationClock();
        Snapshot Record(long t)=>urgent.Step(normal,data with{Suggestions=suggestions},cfg,t);
        Check(Record(1).Index==0&&Record(13).Current.Icon=="confetti"&&Record(25).Current.Details=="Second","New record can preempt normal spacing");
        Check(urgent.Step(normal with{Private=true},data,cfg,30).Reason=="Private chat","Private activity cancels highlights");
        Check(Simulation.Build(cfg,Layout.Presets.Length+2,"Codex",-1).Scenes.Length==13&&Simulation.Build(cfg,Layout.Presets.Length+2,"ChatGPT",-1).Scenes.Length==0,"Thirteen synthetic artwork previews stay scoped to Codex");
        Paths.Save(cfg);
        Check(Paths.Load().Highlights==cfg.Highlights&&new HighlightSettings(Spacing:0).Valid()==false,"Smart rotation settings persist with validated spacing");
        var agent=new Agent(cfg with{Share=false});
        agent.History.Current=measured;
        var shell=new Shell(agent,true);
        void Click(string id)=>shell.Get<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click("Nav10");shell.SetAccount(account);shell.Render();
        Check(shell.Get<UniformGrid>("Badges").Children.Count==8&&shell.Get<TextBlock>("BadgeCount").Text.StartsWith("8 /"),"Eight badges appear in the collection");
        Click("TrendsTab");shell.Render();
        Check(shell.Get<UniformGrid>("TokenHeat").Children.Count>=371&&shell.Get<StackPanel>("CompareRows").Children.Count==3,"Calendar heatmap and period comparisons");
        shell.Get<TextBox>("RangeFrom").Text="2026-03-29";shell.Get<TextBox>("RangeUntil").Text="2026-03-31";
        Click("ApplyDates");shell.Render();
        Check(shell.Get<TextBlock>("RangeHelp").Text.Contains("3 reported days"),"Apply typed date boundaries");
        var localDays=days.ToDictionary(pair=>pair.Key,pair=>pair.Value/2);
        shell.HistoryResult=new(end,report.ZoneName,new long[7],new long[24],0,0){From=report.Week,Daily=localDays};
        Click("RecapTab");shell.Render();
        var image=(BitmapSource)shell.Get<Image>("RecapImage").Source;
        var file=Path.Combine(Paths.Home,"sample-recap.png");Shell.WritePng(image,file);
        using(var stream=File.OpenRead(file)){
            var decoded=new PngBitmapDecoder(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            Check(decoded.Frames[0] is {PixelWidth:1600,PixelHeight:1000},"PNG recap writes and decodes at 1600 by 1000");
        }
        Click("PrevPeriod");shell.Render();
        Check(shell.Get<Button>("NextPeriod").IsEnabled,"Browse older recaps");
        Check(shell.Get<Image>("RecapImage").Source==null&&!shell.Get<Button>("ExportRecap").IsEnabled,"A different recap period cannot export a stale image");
        shell.RecapPeriod(true);shell.Render();
        shell.HistoryResult=shell.HistoryResult with{From=new(2026,2,1),Today=new(2026,2,28)};
        Click("PrevPeriod");shell.Render();
        Check(shell.Get<TextBlock>("RecapDate").Text=="February 2026"&&shell.Get<Image>("RecapImage").Source is BitmapSource {PixelWidth:1600},
            "Month navigation renders February with its actual day count");
        agent.Paused=true;shell.Render();
        Check(shell.Get<Image>("RecapImage").Source==null&&shell.Get<UniformGrid>("Badges").Children.Count==0,"Pause clears visible milestone data");
        shell.Cleanup();
    }
}
