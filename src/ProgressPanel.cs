using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Orbit;
sealed partial class Shell
{
    readonly string[] progressTabs=["Badge","Trends","Recap","Goals","Wrapped"];
    readonly List<(Image Target,string File,bool Animate)> medals=[];
    readonly Button[] delayButtons=new Button[4];
    int[] delays=new int[4];
    int spacing,progressTab,heatYear,offset;
    bool monthly;
    long nextProgress;
    DateOnly from,until;
    static string Iso(DateOnly d)=>d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    static string WaitLabel(int n)=>n==0?"Off":n+" min";
    HighlightSettings HighlightDraft()=>new(On("HighlightsOn"),spacing,delays[0],delays[1],delays[2],delays[3]);
    void LoadHighlights(HighlightSettings cfg){
        C("HighlightsOn").IsChecked=cfg.Enabled;spacing=cfg.Spacing;delays=cfg.Delays();
        RefreshHighlightLabels();
    }
    void RefreshHighlightLabels(){
        B("Spacing").Content=spacing+(spacing==1?" card":" cards")+"  ▾";
        for(int i=0;i<4;i++)delayButtons[i].Content=WaitLabel(delays[i])+"  ▾";
        Set("HighlightHint",!On("HighlightsOn")?"Off · Preview sample cards in Live simulator → Smart highlights.":
            !On("Smart")||!On("Rotate")||!On("Totals")||!On("Code")?"Enable action priority, card rotation, totals and Codex detection.":
            !On("ProfileStats")?"Profile cards are off. Local cards use separate permissions.":"Codex only · Recap, Wrapped and private badges stay local.");
    }
    void InitProgress(){
        Bind("Spacing",()=>Choose("Spacing",Enumerable.Range(1,10).Select(n=>n+(n==1?" card":" cards")).ToArray(),spacing-1,i=>{spacing=i+1;RefreshHighlightLabels();}));
        var labels=new[]{"Progress","Records","Weekly trend","Achievements"};
        for(int i=0;i<4;i++){
            int index=i;
            var panel=new DockPanel{Margin=new Thickness(4,4,5,4)};
            var b=delayButtons[i]=new Button{Padding=new Thickness(9,5,9,5),FontSize=12,MinWidth=82};
            string id="Delay"+i;Window.RegisterName(id,b);
            b.Click+=(_,_)=>Choose(id,HighlightSettings.Minutes.Select(WaitLabel).ToArray(),Array.IndexOf(HighlightSettings.Minutes,delays[index]),k=>{delays[index]=HighlightSettings.Minutes[k];RefreshHighlightLabels();});
            DockPanel.SetDock(b,Dock.Right);panel.Children.Add(b);
            panel.Children.Add(new TextBlock{Text=labels[i],FontSize=13,VerticalAlignment=VerticalAlignment.Center});
            Get<UniformGrid>("HighlightRows").Children.Add(panel);
        }
        for(int i=0;i<progressTabs.Length;i++){int index=i;Bind(progressTabs[i]+"Tab",()=>ProgressTab(index));}
        Bind("MoreInsights",()=>{ProgressTab(1);Navigate(10);});
        Bind("ProgressSync",()=>{UpdateAccount(true);nextProgress=0;});
        Bind("ApplyDates",()=>{
            if(!DateOnly.TryParseExact(Input("RangeFrom").Text.Trim(),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var a)||
               !DateOnly.TryParseExact(Input("RangeUntil").Text.Trim(),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var b)||
               a>b||a.Year<2||b>agent.History.Current.Today){
                Message("Use YYYY-MM-DD. Check the date order and avoid future dates.");return;
            }
            SetDates(a,b);
        });
        Bind("RangeQuick",()=>Choose("RangeQuick",["Last 7 days","Last 30 days","This month","All history"],-1,i=>{
            var h=agent.History.Current;
            var start=i switch{0=>h.Today.AddDays(-6),1=>h.Today.AddDays(-29),2=>h.Month,_=>Earliest(h)};
            SetDates(start,h.Today);
        }));
        Bind("HeatBack",()=>{heatYear--;nextProgress=0;});
        Bind("HeatNext",()=>{heatYear++;nextProgress=0;});
        Bind("PeriodKind",()=>Choose("PeriodKind",["Weekly","Monthly"],monthly?1:0,i=>RecapPeriod(i==1)));
        Bind("PrevPeriod",()=>{offset++;nextProgress=0;});
        Bind("NextPeriod",()=>{offset=Math.Max(offset-1,0);nextProgress=0;});
        Bind("ExportRecap",ExportRecap);
        ProgressTab(0);
    }
    internal void RecapPeriod(bool useMonth){monthly=useMonth;offset=0;nextProgress=0;}
    DateOnly Earliest(Overview h)=>h.Sessions.Select(x=>x.Day).Concat(h.Days.Keys).Concat(account?.Days.Keys??[]).Append(h.Today).Min();
    void SetDates(DateOnly start,DateOnly end){
        from=start;until=end;heatYear=end.Year;nextProgress=0;
        Input("RangeFrom").Text=Iso(from);Input("RangeUntil").Text=Iso(until);
    }
    void ProgressTab(int tab){
        for(int i=0;i<progressTabs.Length;i++){
            TabStyle(progressTabs[i]+"Tab",i==tab);
            Get<StackPanel>(progressTabs[i]+"View").Visibility=ShowIf(i==tab);
        }
        if(tab!=4)DefaultWrapped();
        progressTab=tab;nextProgress=0;Get<ScrollViewer>("Scroll").ScrollToHome();
    }
    void ClearProgress(){
        Get<Image>("WrappedImage").Source=null;
        medals.Clear();Get<Image>("RecapImage").Source=null;nextProgress=0;
        Get<UniformGrid>("Badges").Children.Clear();Get<UniformGrid>("TokenHeat").Children.Clear();
        Get<UniformGrid>("RangeTotals").Children.Clear();Get<StackPanel>("CompareRows").Children.Clear();
        foreach(string name in new[]{"GoalTitle","GoalNote","GoalPercent","Records","BadgeCount","CompareLabel","HeatHint","RangeHelp"})Set(name,"");
    }
    void RenderProgress(){
        var h=agent.History.Current;
        if(from==default)SetDates(h.Today.AddDays(-29),h.Today);
        B("ProgressSync").IsEnabled=!dry&&!loading&&DisabledReason()=="";
        Set("ProgressStatus",AccountStatus()+"  ·  Work + Codex profile and local Orbit measurements");
        bool blocked=DisabledReason()!="";
        foreach(var name in progressTabs)Get<StackPanel>(name+"View").Visibility=ShowIf(!blocked&&name==progressTabs[progressTab]);
        if(blocked)return;
        if(progressTab==3)Set("ProgressStatus","Draft targets   ·   Save to apply   ·   Streak from Profile, time measured by Orbit");
        if(progressTab==4)Set("ProgressStatus",localWrapped?"Local Codex history   ·   "+h.ZoneName+"   ·   Private preview":
            "Work + Codex profile dates   ·   "+AccountStatus()+"   ·   Private preview");
        if(progressTab==2)Set("ProgressStatus","Tokens from local Codex history   ·   Streak and achievements use Profile when available");
        if(nextProgress<=Environment.TickCount64){
            nextProgress=Environment.TickCount64+30000;
            if(progressTab==3)DrawGoals(h);
            if(progressTab==4&&!savingWrapped)DrawWrapped(h);
            if(progressTab==0)DrawBadges(h);
            if(progressTab==1)DrawInsights(h);
            if(progressTab==2&&!savingRecap)DrawRecap(h);
        }
        if(progressTab!=0)return;
        var rail=Get<Grid>("GoalRail");
        Get<Border>("GoalBar").Width=rail.ActualWidth*(rail.Tag is double value?value:0);
        foreach(var item in medals)Display(item.File,item.Target,item.Animate&&Saved.Animate);
    }
    static TextBlock LabelText(string title,int size,string color,bool bold=false)=>new(){Text=title,FontSize=size,Foreground=Color(color),
        FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap};
    void DrawBadges(Overview h){
        var badges=Milestones.Evaluate(account,h);
        Set("BadgeCount",badges.Count(b=>b.Earned)+" / "+badges.Length+" unlocked");
        var list=Get<UniformGrid>("Badges");list.Children.Clear();medals.Clear();
        var theme=Saved.Theme;
        var goal=Get<Image>("GoalArt");goal.Clip=new EllipseGeometry(new Point(39,39),39,39);
        medals.Add((goal,theme.Asset("rocket"),true));
        long? lifetime=account?.Lifetime;
        var target=Milestones.Goal(lifetime??0);
        double fraction=(lifetime??0)/(double)target;
        Get<Grid>("GoalRail").Tag=fraction;
        Set("GoalTitle",lifetime==null?"Next milestone":$"Road to {Presence.Short(target)} tokens");
        Set("GoalPercent",lifetime==null?"":(Math.Floor(fraction*1000)/10).ToString("0.#")+"%");
        var eta=account==null?null:Milestones.Forecast(account);
        Set("GoalNote",lifetime==null?AccountStatus():Presence.Short(lifetime.Value)+" lifetime  ·  "+Presence.Short(target-lifetime.Value)+" left"+
            (eta!=null?"  ·  ~"+eta+" more reported days":""));
        Get<TextBlock>("GoalNote").ToolTip="Estimate based on the average of reported days in the last 30 profile dates. Requires three readings.";
        foreach(var b in badges){
            var row=new DockPanel();
            var img=new Image{Width=54,Height=54,Opacity=b.Earned?1:.48,Margin=new Thickness(0,0,10,0),Clip=new EllipseGeometry(new Point(27,27),27,27)};
            medals.Add((img,theme.Asset(b.Icon),b.Earned));row.Children.Add(img);
            var col=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            col.Children.Add(LabelText(b.Name,14,b.Earned?"#FAFBFF":"#BDC8DE",true));
            col.Children.Add(LabelText(b.Goal,12,"#ACBCD5"));
            col.Children.Add(LabelText(b.Progress,12,b.Earned?"#66E2C1":"#95B9FE",true));
            if(!b.Earned){
                var track=new Grid{Height=3,Background=Color("#354158"),Margin=new Thickness(0,4,0,0)};
                track.ColumnDefinitions.Add(new(){Width=new GridLength(b.Ratio,GridUnitType.Star)});
                track.ColumnDefinitions.Add(new(){Width=new GridLength(1-b.Ratio,GridUnitType.Star)});
                track.Children.Add(new Border{Background=Color("#8CA4FB")});col.Children.Add(track);
            }
            row.Children.Add(col);
            list.Children.Add(new Border{Child=row,Background=Color(b.Earned?"#172437":"#141C2B"),CornerRadius=new CornerRadius(12),
                Margin=new Thickness(4),Padding=new Thickness(10,9,8,9),ToolTip=b.Goal+"  ·  "+(b.Earned&&b.Reached!=null?Day(b.Reached.Value):b.Progress)});
        }
    }
    void DrawInsights(Overview h){
        var stats=WindowStats.Make(account,h,from,until);
        string Num(long? n)=>n==null?"–":Presence.Short(n.Value);
        Set("RangeHelp",$"{Day(from)} – {Day(until)}  ·  {stats.Reported} reported days  ·  YYYY-MM-DD");
        var tiles=Get<UniformGrid>("RangeTotals");tiles.Children.Clear();
        AddMetric(tiles,"TOKENS",Num(stats.Tokens),"Reported days",stats.Tokens is long n?Presence.Num(n):"No readings","#64E4C5");
        AddMetric(tiles,"DAILY AVERAGE",Num(stats.Average),"Per reported day","Missing readings are excluded","#A4B8FF");
        AddMetric(tiles,"DAILY PEAK",Num(stats.High),stats.HighDay is DateOnly peak?Day(peak):"No readings","Peak within selected dates","#F7C58A");
        heatYear=Math.Clamp(heatYear,2,h.Today.Year);
        B("HeatBack").IsEnabled=heatYear>2&&heatYear>Math.Min(from.Year,Earliest(h).Year);
        B("HeatNext").IsEnabled=heatYear<h.Today.Year;
        Set("HeatYear",heatYear.ToString());
        var first=new DateOnly(heatYear,1,1);
        var origin=first.AddDays(-((int)first.DayOfWeek+6)%7);
        var grid=Get<UniformGrid>("TokenHeat");grid.Children.Clear();
        var ruler=Get<Grid>("TokenMonths");ruler.Children.Clear();ruler.ColumnDefinitions.Clear();
        grid.Columns=(new DateOnly(heatYear,12,31).DayNumber-origin.DayNumber)/7+1;
        for(int i=0;i<grid.Columns;i++)ruler.ColumnDefinitions.Add(new());
        for(int m=1;m<=12;m++){
            var month=new DateOnly(heatYear,m,1);
            var tick=LabelText(month.ToString("MMM"),10,"#A3B5D0");
            Grid.SetColumn(tick,(month.DayNumber-origin.DayNumber)/7);Grid.SetColumnSpan(tick,4);ruler.Children.Add(tick);
        }
        var high=Math.Max(1L,account?.Days.Values.DefaultIfEmpty().Max()??1);
        for(int row=0;row<7;row++)for(int col=0;col<grid.Columns;col++){
            var date=origin.AddDays(col*7+row);
            var tokens=DailyTokens(date);
            int level=tokens is >0?Math.Clamp((int)Math.Ceiling(4*Math.Sqrt(tokens.Value/(double)high)),1,4):0;
            var cell=new Border{Margin=new Thickness(1),CornerRadius=new CornerRadius(2),Background=Color(tokens==0?"#445169":palette[level]),
                Opacity=date.Year!=heatYear||date>h.Today?.10:date<from||date>until?.48:1,
                ToolTip=Day(date)+"  ·  "+(tokens!=null?Presence.Num(tokens.Value)+" tokens":"No reading")};
            grid.Children.Add(cell);
        }
        Set("HeatHint","Monday first · Brighter greens show higher usage. Dates outside the range are dimmed.");
        var rows=Get<StackPanel>("CompareRows");rows.Children.Clear();
        var end=account?.Days.Keys.Where(d=>d<=until).Max(d=>(DateOnly?)d);
        Set("CompareLabel",end is DateOnly d?"Comparisons through "+Day(d):"Waiting for profile dates");
        if(account!=null&&end is DateOnly anchor&&anchor.Year>1){
            foreach(var diff in Milestones.Compare(account,anchor)){
                var line=new UniformGrid{Columns=4,Margin=new Thickness(0,4,0,4),
                    ToolTip=$"{Day(diff.From)} – {Day(diff.To)} · {diff.Readings} readings\n{Day(diff.PriorFrom)} – {Day(diff.PriorTo)} · {diff.PriorReadings} readings"};
                line.Children.Add(LabelText(diff.Name,13,"#F2F6FC",true));
                line.Children.Add(LabelText(Num(diff.Value),13,"#DFEAFA"));
                line.Children.Add(LabelText("vs "+Num(diff.Previous),13,"#A7B9D2"));
                var delta=LabelText(diff.Label,13,diff.Delta<0?"#FFB798":"#63E5C5",true);delta.HorizontalAlignment=HorizontalAlignment.Right;
                line.Children.Add(delta);rows.Children.Add(line);
            }
        }
        var record=account?.Days.Where(v=>v.Value==account.Peak).Min(v=>(DateOnly?)v.Key);
        var best=h.Sessions.GroupBy(s=>s.Day).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key).FirstOrDefault();
        Set("Records","All-time daily record  ·  "+Num(account?.Peak)+" tokens"+(record.HasValue?" on "+Day(record.Value):"")+
            (best!=null&&h.Available?"\nMost session starts  ·  "+best.Count()+" on "+Day(best.Key):""));
    }
}
