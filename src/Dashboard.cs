using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Orbit;
sealed partial class Shell
{
    bool tokenTab;
    long nextLive;
    readonly string[] switches=["Records","Pace","Trend","Milestones","Targets","LongSession"];
    readonly string[] goalNames=["Daily tokens","Weekly tokens","Monthly tokens","Profile streak · days","Active hours · since setup"];
    readonly TextBox[] goalFields=new TextBox[5];
    readonly TextBlock[] goalValues=new TextBlock[5];
    readonly Border[] goalBars=new Border[5];
    readonly long?[] current=new long?[4],priorValues=new long?[4];
    long changing;
    void InitSeven(){
        Bind("TokensTab",()=>ReportTab(false,false,true));
        Bind("LiveGoals",()=>{ProgressTab(3);Navigate(10);});
        string[] labels=["Daily and weekly records","Token pace · last 5 min","Week comparison","Monthly milestones","Personal token goals","Sessions over 2 hours"];
        for(int i=0;i<switches.Length;i++){
            var item=new DockPanel{Margin=new Thickness(0,5,14,5)};
            var toggle=new CheckBox();
            System.Windows.Automation.AutomationProperties.SetName(toggle,labels[i]);
            Window.RegisterName("Local"+switches[i],toggle);
            DockPanel.SetDock(toggle,Dock.Right);item.Children.Add(toggle);
            item.Children.Add(LabelText(labels[i],13,"#DAE6FE"));
            Get<UniformGrid>("LocalSwitches").Children.Add(item);
        }
        for(int i=0;i<5;i++){
            var panel=new StackPanel();
            var row=new DockPanel();
            var input=goalFields[i]=new TextBox{Width=158,FontSize=14,Padding=new Thickness(10,6,10,6),MaxLength=15,VerticalAlignment=VerticalAlignment.Center};
            input.TextChanged+=(_,_)=>nextProgress=0;
            System.Windows.Automation.AutomationProperties.SetName(input,goalNames[i]);
            DockPanel.SetDock(input,Dock.Right);row.Children.Add(input);
            var col=new StackPanel();col.Children.Add(LabelText(goalNames[i],15,"#EBF4FF",true));
            col.Children.Add(goalValues[i]=LabelText("",13,"#A6BAD6"));
            row.Children.Add(col);panel.Children.Add(row);
            var line=new Grid{Height=5,Background=Color("#28354C"),Margin=new Thickness(0,11,0,0)};
            line.Children.Add(goalBars[i]=new Border{CornerRadius=new CornerRadius(2),Background=Color(i<3?"#60DFC2":"#A7B7FF")});
            panel.Children.Add(line);
            Get<StackPanel>("GoalsList").Children.Add(new Border{Background=Color("#172133"),CornerRadius=new CornerRadius(12),
                Margin=new Thickness(0,0,0,9),Padding=new Thickness(16,11,16,11),Child=panel});
        }
        InitWrapped();
    }
    void LoadSeven(Options o){
        bool[] vals=[o.Local.Records,o.Local.Pace,o.Local.Trend,o.Local.Milestones,o.Local.Targets,o.Local.LongSession];
        for(int i=0;i<vals.Length;i++)C("Local"+switches[i]).IsChecked=vals[i];
        var goals=o.Goals.Values();
        for(int i=0;i<5;i++)goalFields[i].Text=goals[i].ToString();
        nextLive=nextProgress=0;
    }
    SmartLocal LocalDraft()=>new(On("LocalRecords"),On("LocalPace"),On("LocalTrend"),On("LocalMilestones"),On("LocalTargets"),On("LocalLongSession"));
    Goals? GoalDraft(){
        var v=new long[5];
        for(int i=0;i<5;i++)if(!long.TryParse(goalFields[i].Text.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out v[i]))return null;
        var goals=new Goals(v[0],v[1],v[2],v[3],v[4]);return goals.Valid()?goals:null;
    }
    void Fraction(Border fill,double fraction){
        var old=(fill.RenderTransform as ScaleTransform)?.ScaleX??0;
        var scale=new ScaleTransform(Math.Clamp(fraction,0,1),1);
        fill.RenderTransform=scale;
        if(!dry&&Saved.Animate&&Math.Abs(old-scale.ScaleX)>.0001)
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(old,scale.ScaleX,TimeSpan.FromMilliseconds(410)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
    }
    HistoryTotals? Ready(Overview report)=>DisabledReason()==""&&HistoryResult is {Failed:false} h&&h.Today==report.Today&&h.Zone==report.ZoneName?h:null;
    string SourceNote()=>DisabledReason()!=""?DisabledReason():HistoryResult switch{
        null=>"Reading local Codex history…",{Failed:true}=>"History unavailable",{Partial:true}=>"Partial history · Some records are missing",_=>"Local Codex history"
    };
    void DrawGoals(Overview report){
        var values=GoalDraft()?.Values();
        var h=Ready(report);
        if(h?.Partial==true)h=null;
        long?[] amounts=[h?.TodayTokens,h?.WeekTokens,h?.Sum(report.Month,report.Today),account?.Current,Interlocked.Read(ref agent.Seconds)];
        Set("GoalsPrivacy",Saved.Local.Targets?"Token goal sharing enabled":"Private goals");
        Set("GoalsInfo",values==null?"Enter whole numbers. Maximum 36,500 days or 1,000,000 hours.":SourceNote()+"   ·   "+report.ZoneName+"   ·   Enter a target on the right. Use 0 to turn a goal off.");
        for(int i=0;i<5;i++){
            long target=values?[i]??0;
            double ratio=target==0?0:(amounts[i]??0)/(double)target/(i==4?3600:1);
            string label=amounts[i] is not long n?"Unavailable":i<3?Presence.Short(n):i==3?DayCount(n):Span(n);
            goalValues[i].Text=values==null?"Check targets":target==0?"Off":amounts[i]==null?"Unavailable":label+"   ·   "+(ratio>=1?"Goal reached":Math.Floor(100*ratio)+"%");
            goalValues[i].ToolTip=amounts[i] is long x?i==4?Duration(x):Presence.Num(x):"Waiting for data";
            Fraction(goalBars[i],ratio);
        }
    }
    void RenderLive(){
        long clock=Environment.TickCount64;
        var grid=Get<UniformGrid>("LiveStats");
        if(dry||clock>=nextLive||DisabledReason()!=""&&current[0]!=null){
            nextLive=clock+4000;
            var report=agent.History.Current;var h=Ready(report);
            long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var minutes=h==null?new long[60]:TokenStats.Minutes(h,now);
            long?[] numbers=[h?.TodayTokens,h?.WeekTokens,h?.Sum(report.Month,report.Today),h==null?null:minutes[59]];
            var labels=new[]{"TODAY","THIS WEEK","THIS MONTH","TOKENS / MIN"};
            var notes=new[]{report.ZoneName,"Since Monday",report.Today.ToString("MMMM"),"Last 60 seconds"};
            grid.Children.Clear();
            for(int i=0;i<4;i++){
                long? n=numbers[i];priorValues[i]=current[i];current[i]=n;
                AddMetric(grid,labels[i],n.HasValue?Presence.Short(n.Value):"–",notes[i],n is long v?Presence.Num(v)+" tokens":SourceNote(),
                    i==0?"#6BE6C6":i==3?"#ABBFFF":"#F3F7FC");
            }
            changing=clock;
            PlotTokens(Get<UniformGrid>("PulseChart"),minutes.Select(n=>h==null?null:(long?)n).ToArray(),67,59,
                i=>h==null?SourceNote():$"{60-i}–{59-i} min ago   ·   {Presence.Num(minutes[i])} tokens");
            Set("LiveRate",h==null?"":"Peak   "+Presence.Short(minutes.Max())+" / min");
            Set("LiveNote",SourceNote()+(h==null?"":"   ·   "+Presence.Short(minutes.Sum())+" tokens in the last hour"));
            Set("LiveStreak",account?.Current is long streak?DayCount(streak)+" · Profile streak":"Profile streak  –");
            var next=Milestones.Evaluate(account,report).Where(b=>!b.Private&&!b.Earned&&b.Value!=null).OrderByDescending(b=>b.Ratio).FirstOrDefault();
            Set("LiveAward",DisabledReason()!=""?DisabledReason():next==null?"Achievements  ·  Milestones":"Next   ·   "+next.Name+"   "+Math.Floor(next.Ratio*100)+"%");
            var best=h?.Daily.Where(x=>x.Key<report.Today).Select(x=>x.Value).DefaultIfEmpty().Max()??0;
            var today=h?.TodayTokens??0;
            Set("LiveBest",best==0||h?.Partial!=false?"Daily record unavailable":today>best?"New local daily record   ·   "+Presence.Short(today):"Daily best   ·   "+Presence.Short(best)+"   /   "+Math.Floor(100d*today/best)+"%");
            Fraction(Get<Border>("BestFill"),best==0||h?.Partial!=false?0:today/(double)best);
        }
        if(changing==0)return;
        double t=!Saved.Animate||dry?1:Math.Clamp((clock-changing)/420d,0,1);
        for(int i=0;i<4;i++)if(priorValues[i] is long old&&current[i] is long value&&old!=value){
            var label=(TextBlock)((StackPanel)((Border)grid.Children[i]).Child).Children[1];
            label.Text=Presence.Short(value-(long)((value-old)*Math.Pow(1-t,3)));
        }
        if(t>=1)changing=0;
    }
}
