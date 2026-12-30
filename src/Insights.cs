using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;

namespace Orbit;
sealed partial class Shell
{
    readonly List<ProjectPolicy> policies=[];
    bool block=true;
    int range=2,displayedChart=1;
    int? chosenChart;
    internal void SelectChart(int index){chosenChart=index;nextReport=0;RenderReport();}
    Overview? lastReport;
    (DateOnly,SessionStart[],bool)? heatKey;
    long nextReport;
    readonly string[] ranges=["Today","This week","This month","Last 30 days","All time"];
    readonly string[] charts=["Sessions","Profile tokens","Active time","Orbit counter","Codex history"];
    static readonly string[] palette=["#242F40","#204E51","#27796E","#37AF95","#70EBD1"];
    static string Span(long seconds)=>seconds<60?seconds+"s":seconds<3600?seconds/60+"m":seconds/3600+"h "+seconds%3600/60+"m";
    static string Day(DateOnly date)=>date.ToString("MMM d, yyyy",CultureInfo.InvariantCulture);
    void InitInsights(){
        Bind("ReportRange",()=>Choose("ReportRange",ranges,range,SelectRange));
        Bind("ChartKind",()=>Choose("ChartKind",charts,displayedChart,SelectChart));
        Bind("AccountTab",()=>ReportTab(false,true));
        Bind("AccountRefresh",()=>UpdateAccount(true));
        Bind("AccountMonth",()=>Choose("AccountMonth",monthsAvailable.Select(MonthName).ToArray(),monthIndex,SelectMonth));
        Bind("OverviewTab",()=>ReportTab(false));Bind("DetailsTab",()=>ReportTab(true));ReportTab(false);
        foreach(var c in palette)Get<StackPanel>("HeatLegend").Children.Add(new Border{Background=Color(c),Width=10,Height=10,CornerRadius=new CornerRadius(2),Margin=new Thickness(1)});
        Bind("ExportData",()=>{if(accountTab)ExportProfile();else ExportData();});Bind("PrivacyExport",ExportData);
        Bind("ShieldTab",()=>PrivacyTab(0));Bind("PoliciesTab",()=>PrivacyTab(1));Bind("DataTab",()=>PrivacyTab(2));PrivacyTab(0);
        Bind("EraseStats",()=>{
            if(dry||!Dialog.Ask(Window,"Reset local statistics?","This permanently clears Orbit’s active time, project timers and daily measurements. Codex data and settings stay intact.","Reset statistics"))return;
            agent.ResetHistory();Message("Reset requested. Codex history is preserved.");
        });
        Bind("LocalFolder",()=>Launch(Paths.Home));
        Bind("PauseNow",Toggle);
        foreach(int length in new[]{15,30,60})Bind("Pause"+length,()=>PauseFor(length));
        Bind("UseProject",()=>{
            if(agent.Live is {Desktop.Mode:"Codex",Desktop.Private:false,Data.Project.Length:>0} live)Input("PolicyTarget").Text=live.Data.Project;
            else Message("No named Codex project detected.");
        });
        Bind("PolicyType",()=>{block=!block;PolicyType();});
        Bind("AddPolicy",()=>{
            string key=Input("PolicyTarget").Text.Trim();
            var rule=new ProjectPolicy(key,block?"":Input("PolicyAlias").Text.Trim(),block);
            if(!rule.Valid()){Message("Enter a project and a valid public alias, or choose Block.");return;}
            int found=policies.FindIndex(r=>r.Target.Equals(key,StringComparison.OrdinalIgnoreCase));
            if(found>=0)policies[found]=rule;
            else if(policies.Count<64)policies.Add(rule);
            else {Message("Up to 64 rules are supported.");return;}
            Input("PolicyTarget").Clear();Input("PolicyAlias").Clear();PolicyRows();
            Message("Rule added to draft. Save to apply.");
        });
    }
    void ExportData(){
        var dialog=new SaveFileDialog{Filter="CSV files (*.csv)|*.csv",FileName="Orbit-analytics-"+agent.History.Current.Today.ToString("yyyy-MM-dd")+".csv"};
        if(dialog.ShowDialog(Window)!=true)return;
        File.WriteAllText(dialog.FileName,agent.History.Current.Csv(),new UTF8Encoding(true));
        Message("All available daily totals exported.");
    }
    void TabStyle(string id,bool selected){
        B(id).Background=Color(selected?"#203940":"#151E2F");
        B(id).Foreground=Color(selected?"#60E2C2":"#ACBBD3");
    }
    void ReportTab(bool details,bool profile=false,bool tokens=false){
        tokenTab=tokens;TabStyle("TokensTab",tokens);
        Get<StackPanel>("TokenView").Visibility=ShowIf(tokens);
        B("ExportData").Visibility=ShowIf(!tokens);
        accountTab=profile;
        TabStyle("AccountTab",profile);
        B("AccountRefresh").Visibility=ShowIf(profile);
        Get<StackPanel>("AccountView").Visibility=ShowIf(profile);
        B("ExportData").IsEnabled=!profile||account?.Days.Count>0;
        B("ExportData").ToolTip=profile?"Export daily profile tokens":"Export Orbit measurements. The observed token column uses the Orbit counter.";
        profileDirty=true;
        TabStyle("OverviewTab",!details&&!profile&&!tokens);TabStyle("DetailsTab",details);
        B("ReportRange").Visibility=ShowIf(!details&&!profile);
        Get<StackPanel>("Dash").Visibility=ShowIf(!details&&!profile&&!tokens);Get<StackPanel>("AnalyticsDetail").Visibility=ShowIf(details);
        nextReport=0;
    }
    void PrivacyTab(int n){
        string[] names=["Shield","Policies","DataControls"],buttons=["ShieldTab","PoliciesTab","DataTab"];
        for(int i=0;i<3;i++){TabStyle(buttons[i],i==n);Get<StackPanel>(names[i]).Visibility=ShowIf(i==n);}
    }
    Privacy PrivacyDraft()=>new(On("Streamer"),On("AutoStream"),policies.ToArray());
    void LoadPrivacy(Privacy privacy){
        C("Streamer").IsChecked=privacy.Streamer;C("AutoStream").IsChecked=privacy.AutoStream;
        policies.Clear();policies.AddRange(privacy.Rules??[]);
        PolicyType();PolicyRows();
    }
    void PolicyType(){
        B("PolicyType").Content=block?"Block  ↻":"Alias  ↻";
        Input("PolicyAlias").Visibility=ShowIf(!block);Get<TextBlock>("BlockHint").Visibility=ShowIf(block);
        if(block)Input("PolicyAlias").Clear();
    }
    void PolicyRows(){
        Set("PolicyCount",policies.Count==0?"No project rules yet":$"Project rules  ·  {policies.Count} / 64");
        var rows=Get<StackPanel>("PolicyRows");rows.Children.Clear();
        foreach(var item in policies){
            var row=new DockPanel{Margin=new Thickness(0,4,0,4)};
            void Add(string name,Action act){
                var b=new Button{Content=name,FontSize=12,Padding=new Thickness(10,6,10,6),Margin=new Thickness(5,0,0,0)};
                b.Click+=(_,_)=>act();DockPanel.SetDock(b,Dock.Right);row.Children.Add(b);
            }
            Add("Remove",()=>{policies.Remove(item);PolicyRows();});
            Add("Edit",()=>{
                Input("PolicyTarget").Text=item.Target;block=item.Block;PolicyType();Input("PolicyAlias").Text=item.Alias;
                Message("Add again with the same project name to update.");
            });
            var labels=new StackPanel();
            labels.Children.Add(new TextBlock{Text=item.Target,FontWeight=FontWeights.SemiBold});
            labels.Children.Add(new TextBlock{Text=item.Block?"Blocked":"Public alias  ·  "+item.Alias,FontSize=12,Foreground=Color(item.Block?"#FFB2B4":"#60E2C2")});
            row.Children.Add(labels);rows.Children.Add(row);
        }
    }
    void RenderPrivacy(){
        var last=agent.LastSent;
        Get<StackPanel>("SentContent").Visibility=ShowIf(last!=null);
        Set("SentTime",last?.Acknowledged.ToString("HH:mm:ss")??"");
        Set("SentStatus",last==null?"No confirmed activity  ·  "+(agent.Paused?"Paused":agent.Link):"Playing  ·  "+Paths.Release.ApplicationName+"  ·  Last update accepted by Discord");
        Set("SentFirst",last?.Details??"");Set("SentSecond",last?.State??"");
        Set("SentClock",last is {Timestamp:>0}?"Start  ·  "+DateTimeOffset.FromUnixTimeSeconds(last.Timestamp).LocalDateTime.ToString("MMM d, HH:mm:ss"):"No timer");
        Set("SentAsset",last is {Image.Length:>0}?last.Hover+"  ·  "+last.Image:"No artwork");
        Set("StreamHint",Saved.Privacy.AutoStream?(agent.StreamDetected?"Streaming software detected. Activity is hidden.":"Monitoring OBS and Streamlabs locally."):"Checks for the running app, including when you are offline. Off by default.");
        B("PauseNow").Content=agent.Paused?"Resume":"Until resumed";
        Set("PauseInfo",agent.Paused?agent.ResumeAt>0?"Resumes at "+DateTimeOffset.FromUnixTimeSeconds(agent.ResumeAt).LocalDateTime.ToString("HH:mm"):"Paused":"");
        B("UseProject").IsEnabled=agent.Protection==""&&agent.Live is {Desktop.Mode:"Codex",Desktop.Private:false,Data.Project.Length:>0};
        Set("DataScope",agent.History.Warning!=""?agent.History.Warning:TrackingLine(agent.History.Current)+"\n"+agent.History.Current.Days.Count+" measured days  ·  "+Duration(agent.Seconds)+" total");
    }
        static void AddMetric(UniformGrid metrics,string title,string number,string note,string tip,string color){
            var content=new StackPanel();
            content.Children.Add(new TextBlock{Text=title,FontSize=11,FontWeight=FontWeights.SemiBold,Foreground=Color("#A0B1C9")});
            content.Children.Add(new TextBlock{Text=number,FontSize=number.Length>=13?18:21,FontWeight=FontWeights.SemiBold,Foreground=Color(color),Margin=new Thickness(0,5,0,0),TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis});
            content.Children.Add(new TextBlock{Text=note,FontSize=11,Foreground=Color("#AFBFD5"),Margin=new Thickness(0,3,0,0),TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis});
            metrics.Children.Add(new Border{Background=Color("#172133"),CornerRadius=new CornerRadius(12),Padding=new Thickness(12,11,8,11),Margin=new Thickness(4,0,4,0),Child=content,ToolTip=tip});
        }
    internal void SelectRange(int i){range=i;nextReport=0;UpdateHistory();if(tokenTab)RenderTokens();else RenderReport();}
    long? ProfileLifetime=>DisabledReason()==""?account?.Lifetime:null;
    void RenderLifetime(){
        var local=Ready(agent.History.Current);
        Set("HistTokens",ProfileLifetime is long total?Presence.Num(total):"–");
        Set("HistLocalTokens",local==null?"–":Presence.Num(local.Daily.Values.Sum())+(local.Partial?" (partial)":""));
        var first=local?.Daily.Keys.Min(d=>(DateOnly?)d);
        Set("HistSource","Work + Codex profile  ·  "+AccountStatus()+"\n"+
            (first.HasValue?"Local Codex history from "+Day(first.Value)+".":SourceNote()+".")+
            " Sessions and folders are local. The two token counts overlap.");
    }
    void RenderReport(){
        if(Environment.TickCount64<nextReport&&ReferenceEquals(lastReport,agent.History.Current))return;
        if(Environment.TickCount64+3200<nextReport)return;
        lastReport=agent.History.Current;
        nextReport=Environment.TickCount64+5000;
        var report=agent.History.Current;
        var today=report.Today;
        var start=range switch{0=>today,1=>report.Week,2=>report.Month,3=>today.AddDays(-29),_=>DateOnly.MinValue};
        var sessions=report.Sessions.Where(x=>x.Day>=start&&x.Day<=today).ToArray();
        var days=report.Days.Where(k=>k.Key>=start&&k.Key<=today).Select(k=>k.Value).ToArray();
        var counts=report.Sessions.GroupBy(x=>x.Day).ToDictionary(g=>g.Key,g=>g.Count());
        B("ReportRange").Content=ranges[range]+"  ▾";
        var metrics=Get<UniformGrid>("ReportMetrics");metrics.Children.Clear();
        void Metric(string title,string number,string note,string tip,string color)=>AddMetric(metrics,title,number,note,tip,color);
        bool all=range==4;
        string Since(){
            var first=report.Days.Where(x=>x.Value.Time>0).Select(x=>(DateOnly?)x.Key).Min();
            return first==null?"No readings":first>start?"From "+first.Value.ToString("MMM d",CultureInfo.InvariantCulture):"Measured";
        }
        Metric("SESSIONS",report.Available?Presence.Num(sessions.Length):"–","Codex starts","Codex sessions started in this period","#F2F6FC");
        bool isToday=range==0;
        long? profileTokens=all?ProfileLifetime:account?.Total(start,today);
        bool enabled=DisabledReason()=="";
        var history=enabled&&HistoryResult is { } data&&data.Today==today&&data.Zone==report.ZoneName?data:null;
        bool hasHistory=history is {Failed:false};
        long? tokens=hasHistory?(isToday?history!.TodayTokens:range==1?history!.WeekTokens:history!.Sum(start,today)):null;
        string coverage=!enabled?"Unavailable":history==null?"Reading…":history.Failed?"Unavailable":history.Partial?"Partial history":"Codex history";
        string tokenTip=tokens is long measured?Presence.Num(measured)+" tokens in local Codex Desktop history. Includes cached input and activity in earlier sessions."+
            (history!.Partial?" Some local records could not be counted.":""):
            !enabled?DisabledReason():history==null?"Reading local Codex history…":"Local Codex history could not be read.";
        bool showProfile=all&&profileTokens.HasValue;
        if(showProfile){
            long total=profileTokens!.Value;
            Metric("TOKENS",Presence.Short(total),"Profile lifetime",Presence.Num(total)+" lifetime tokens from the profile.","#67E8CE");
        }else Metric("TOKENS",tokens is long t?Presence.Short(t):"–",all&&hasHistory?(history!.Partial?"Partial local history":"Local history"):coverage,tokenTip,"#67E8CE");
        string calendarLine=Day(today)+"  ·  "+report.ZoneName;
        if(enabled){
            if(hasHistory){
                int activeThreads=isToday?history!.TodayThreads:range==1?history!.WeekThreads:history!.Slices.Where(x=>x.Day>=start).Select(x=>x.Session).Distinct().Count();
                calendarLine+="    ·    "+activeThreads+(activeThreads==1?" active session":" active sessions");
            }
            calendarLine+=showProfile?"    ·    Local  "+(tokens is long n?Presence.Short(n)+(history!.Partial?" (partial)":""):"–"):
                "    ·    Profile  "+(profileTokens is long p?Presence.Short(p):"–");
            if(isToday&&agent.Protection==""&&agent.Live is {Desktop.Mode:"Codex",Desktop.Private:false,Data.Ok:true,Data.Tokens:>0} live)
                calendarLine+="    ·    Selected session  "+Presence.Short(live.Data.Tokens);
        }
        Set("ReportDay",calendarLine);
        Get<TextBlock>("ReportDay").ToolTip=
            "Active sessions include older chats with new tokens. The Sessions card counts new starts. Selected session covers the whole chat."+
            (showProfile?"\n"+tokenTip:profileTokens is long pc?"\nProfile reports "+Presence.Num(pc)+" tokens for these dates.":"");
        long active=all?Interlocked.Read(ref agent.Seconds):days.Sum(x=>x.Time);
        var restored=days.Sum(x=>x.Imported);
        Set("TrackingSince",TrackingLine(report)+(restored>0?"   ·   "+Duration(restored)+" restored in this range":""));
        Get<TextBlock>("TrackingSince").ToolTip=TrackingDetails(report);
        string timeTip=all?"All tracked time since setup or reset.":"Measured foreground and response time in this range.";
        if(restored>0)timeTip+="\nIncludes "+Duration(days.Sum(x=>x.ImportedChat))+" ChatGPT and "+Duration(days.Sum(x=>x.ImportedCode))+" Codex from earlier versions.";
        Metric("ACTIVE TIME",Duration(active),all?"Since setup":restored>0?"Incl. restored":Since(),timeTip,"#B7CCFF");
        Metric("CURRENT STREAK",DayCount(account?.Current),"Best · "+DayCount(account?.Longest),
            "Work + Codex profile. Both streaks are independent of the selected period.","#F7C58A");
        Set("AccountSource",
            (!enabled?DisabledReason():showProfile?"Profile totals  ·  "+AccountStatus():history==null?"Reading Codex history…":history.Failed?"Codex history unavailable. Retrying…":
             (history.Partial?"Partial Codex history. Some records are missing.":"Tokens from Codex history. Streak from Profile.")+"   ·   "+AccountStatus()));
        int metric=chosenChart??(showProfile&&monthsAvailable.Length>0?1:4);
        displayedChart=metric;
        B("ChartKind").Content=charts[metric]+"  ▾";
        var plot=Get<UniformGrid>("Plot");plot.Children.Clear();
        int len=range is 0 or 1?7:range==2?DateTime.DaysInMonth(today.Year,today.Month):30;
        var first=range==1?report.Week:range==2?report.Month:today.AddDays(1-len);
        Set("PlotTitle",metric switch{1=>all?"Monthly profile tokens":"Daily profile tokens",2=>"Active time",3=>"Tokens observed by Orbit",4=>isToday?"Codex tokens by hour":all?"Monthly Codex tokens":"Daily Codex tokens",_=>"Codex session starts"});
        bool hourly=metric==4&&isToday;
        if(hourly){len=24;first=today;}
        bool monthly=(metric==1||metric==4)&&all;
        var axis=monthsAvailable;
        if(metric==4&&all){
            var earliest=history?.Daily.Keys.Min(d=>(DateOnly?)d)??today;
            var anchor=new DateOnly(earliest.Year,earliest.Month,1);
            axis=Enumerable.Range(0,(today.Year-anchor.Year)*12+today.Month-anchor.Month+1).Select(anchor.AddMonths).ToArray();
        }
        if(monthly){
            len=axis.Length;
            first=len==0?today:axis[0];
        }
        string Caption(DateOnly d)=>monthly?MonthName(d):Day(d);
        Set("PlotStart",hourly?"00:00":len>0?Caption(first):"");Set("PlotEnd",hourly?"23:00":len==0?"":monthly?Caption(axis[^1]):Day(first.AddDays(len-1)));
        Set("PlotHint",metric==4?(hourly?"Hourly totals · "+report.ZoneName+". Hover for exact token counts.":"Local Codex history · "+report.ZoneName+" · Hover for exact counts."):monthly?"Open Profile for daily values. Monthly totals include reported dates only.":range==0?"Last 7 days for context. Totals above cover today.":range==4?"Last 30 days. Earlier totals without daily records appear only in the summary.":"Hover over a bar for daily values. Dashes indicate missing data.");
        long? Value(DateOnly date){
            if(metric==1)return monthly?MonthTotal(date):DailyTokens(date);
            if(date>today)return null;
            if(metric==4)return !hasHistory?null:monthly?history!.Sum(date,date.AddMonths(1).AddDays(-1)):range==1?history!.Days[date.DayNumber-report.Week.DayNumber]:history!.Daily.GetValueOrDefault(date);
            var log=report.Days.GetValueOrDefault(date);
            return metric switch{3=>log?.Reading==true?log.Tokens:null,2=>log?.Time,_=>report.Available?counts.GetValueOrDefault(date):null};
        }
        var dates=hourly?Array.Empty<DateOnly>():monthly?axis:Enumerable.Range(0,len).Select(i=>first.AddDays(i)).ToArray();
        int hour=agent.History.Calendar.At(DateTimeOffset.UtcNow).Hour;
        var values=hourly?Enumerable.Range(0,24).Select(i=>hasHistory&&(i<=hour||history!.Hours[i]>0)?(long?)history!.Hours[i]:null).ToArray():dates.Select(Value).ToArray();
        Set("Peak",values.Max() is long peak?"Peak  "+(metric==2?Span(peak):Presence.Short(peak)):"No data");
        PlotTokens(plot,values,91,hourly?hour:monthly?axis.Length-1:Array.IndexOf(dates,today),i=>{
            if(hourly)return $"{i:00}:00–{i:00}:59  ·  "+(values[i] is long amount?Presence.Num(amount)+" tokens":i>hour?"Future hour":"No data");
            var date=dates[i];
            string label=values[i] is not long v?date>today?"Future date":"No data":metric==2?Span(v):Presence.Num(v)+(metric==0?" sessions":" tokens");
            return Caption(date)+"  ·  "+label;
        });
        var heatId=(today,report.Sessions,report.Available);
        if(heatKey!=heatId){
        heatKey=heatId;
        var heat=Get<UniformGrid>("Heat");heat.Children.Clear();
        var months=Get<UniformGrid>("HeatMonths");months.Children.Clear();
        var origin=report.Week.AddDays(-51*7);
        var ruler=new Grid();
        for(int i=0;i<52;i++)ruler.ColumnDefinitions.Add(new ColumnDefinition());
        for(int i=0;i<50;i++){
            var monday=origin.AddDays(i*7);var sunday=monday.AddDays(6);
            if(i>0&&sunday.AddDays(-7).Month==sunday.Month)continue;
            if(i==0&&sunday.Day>12)continue;
            var label=new TextBlock{Text=sunday.ToString("MMM"),FontSize=10,Foreground=Color("#A3B5D0"),TextWrapping=TextWrapping.NoWrap};
            Grid.SetColumn(label,i);Grid.SetColumnSpan(label,3);ruler.Children.Add(label);
        }
        months.Children.Add(ruler);
        for(int row=0;row<7;row++)for(int col=0;col<52;col++){
            var date=origin.AddDays(col*7+row);
            int num=counts.GetValueOrDefault(date);
            var cell=new Border{Margin=new Thickness(1),CornerRadius=new CornerRadius(2),Background=Color(palette[num switch{0=>0,1=>1,<=3=>2,<=6=>3,_=>4}]),
                ToolTip=Day(date)+"  ·  "+(report.Available?num+(num==1?" session":" sessions"):"No data")};
            if(date>today)cell.Opacity=.16;
            if(date==today){cell.BorderBrush=Color("#D4FFF5");cell.BorderThickness=new Thickness(1);}
            heat.Children.Add(cell);
        }
        }
        void Top(string id,IEnumerable<string> names){
            var rows=Get<StackPanel>(id);rows.Children.Clear();
            var rank=Overview.Rank(names);
            foreach(var pair in rank.Take(4)){
                var line=new DockPanel{Margin=new Thickness(0,6,0,3)};
                var count=new TextBlock{Text=Presence.Num(pair.Value),Foreground=Color("#70EBD1"),FontWeight=FontWeights.SemiBold,Margin=new Thickness(8,0,0,0)};
                DockPanel.SetDock(count,Dock.Right);line.Children.Add(count);
                line.Children.Add(new TextBlock{Text=pair.Key,ToolTip=pair.Key,FontSize=13,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis});
                rows.Children.Add(line);
                var strip=new Grid{Height=3};
                strip.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(pair.Value,GridUnitType.Star)});
                strip.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(rank[0].Value-pair.Value,GridUnitType.Star)});
                strip.Children.Add(new Border{Background=Color(id=="ModelRanks"?"#789DF8":"#3DB89F"),CornerRadius=new CornerRadius(2)});rows.Children.Add(strip);
            }
            if(rank.Length==0)rows.Children.Add(new TextBlock{Text="No named sessions in this period",FontSize=12,Foreground=Color("#A2B0CB")});
        }
        Top("ModelRanks",sessions.Select(x=>x.Model));Top("ProjectRanks",sessions.Select(x=>x.Project));
        int visits=days.Sum(x=>x.Visits);
        Set("RunTotal",visits+" periods");
        Set("RunStats",visits==0?"No active periods measured yet.":"Average  "+Span(days.Sum(x=>x.PeriodSeconds)/visits)+"     ·     Longest  "+Span(days.Max(x=>x.Longest)));
        Set("SourceInfo",agent.History.Warning!=""?agent.History.Warning:!report.Available?"Codex session history is unavailable or detection is off.":"Session starts and last recorded models come from local Codex data. Project rankings use names or folder names. Codex history includes earlier sessions. The Orbit counter and active periods start with local tracking.");
    }
}

