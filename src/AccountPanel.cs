using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;

namespace Orbit;
sealed partial class Shell
{
    AccountUsage? account;
    bool loading;
    bool accountTab,profileDirty=true;
    string failure="";
    DateOnly[] monthsAvailable=[];
    int monthIndex;
    static string DayCount(long? n)=>n==null?"–":Presence.Num(n.Value)+(n==1?" day":" days");
    static string MonthName(DateOnly m)=>m.ToString("MMMM yyyy",CultureInfo.InvariantCulture);
    long? DailyTokens(DateOnly d)=>account!=null&&account.Days.TryGetValue(d,out long n)?n:null;
    long? MonthTotal(DateOnly m)=>account?.Total(m,new DateOnly(m.Year,m.Month,DateTime.DaysInMonth(m.Year,m.Month)));
    string DisabledReason()=>!Saved.Code?"Codex detection off":agent.Paused?"Paused":
        Saved.Privacy.Streamer||Saved.Privacy.AutoStream&&agent.StreamDetected?"Streamer mode":"";
    string AccountStatus(){
        if(DisabledReason() is {Length:>0} block)return block;
        if(loading)return "Syncing profile…";
        if(account==null)return failure==""?"Profile unavailable":failure;
        return (failure==""?"Synced ":"Last sync ")+agent.History.Calendar.At(new DateTimeOffset(account.ReadAt)).ToString("MMM d, HH:mm",CultureInfo.InvariantCulture)+" "+agent.History.ZoneName;
    }
    void ClearAccount(){
        C("WrappedNames").IsChecked=false;ClearProgress();agent.Feed.Request(true,false);loading=false;failure="";
        SetAccount(null);
        if(!dry&&Window.IsLoaded){
            DrawAccount();
            Get<UniformGrid>("Plot").Children.Clear();
            Get<UniformGrid>("ReportMetrics").Children.Clear();
        }
    }
    internal void SetAccount(AccountUsage? value){
        var selected=monthsAvailable.Length>0&&monthIndex!=monthsAvailable.Length-1?monthsAvailable[monthIndex]:(DateOnly?)null;
        account=value;nextProgress=0;nextReport=0;profileDirty=true;monthsAvailable=[];monthIndex=0;
        if(value?.Days.Count>0){
            var start=value.Days.Keys.Min();var end=value.Days.Keys.Max();
            var first=new DateOnly(start.Year,start.Month,1);
            int length=(end.Year-first.Year)*12+end.Month-first.Month+1;
            monthsAvailable=length<=600?Enumerable.Range(0,length).Select(first.AddMonths).ToArray():
                value.Days.Keys.Select(d=>new DateOnly(d.Year,d.Month,1)).Distinct().Order().ToArray();
            monthIndex=selected!=null&&Array.IndexOf(monthsAvailable,selected.Value) is int ix&&ix>=0?ix:monthsAvailable.Length-1;
        }
    }
    void UpdateAccount(bool refresh=false){
        var disabled=DisabledReason();
        if(disabled!=""){
            if(account!=null||loading||failure!=disabled){ClearAccount();failure=disabled;profileDirty=true;}
        }else if(!dry&&Window.IsVisible&&Window.WindowState!=WindowState.Minimized){
            var state=agent.Feed.Request(true,true,refresh);
            if(!ReferenceEquals(state.Data,account)||state.Loading!=loading||state.Error!=failure){
                loading=state.Loading;failure=state.Error;SetAccount(state.Data);
            }
        }
        if(Page==1&&accountTab&&profileDirty)DrawAccount();
    }
    void ExportProfile(){
        if(account is not {Days.Count:>0} data||DisabledReason()!="")return;
        var dialog=new SaveFileDialog{Filter="CSV files (*.csv)|*.csv",FileName="Orbit-profile-"+agent.History.Current.Today.ToString("yyyy-MM-dd")+".csv"};
        if(dialog.ShowDialog(Window)!=true||account!=data||DisabledReason()!="")return;
        File.WriteAllText(dialog.FileName,data.Csv(),new UTF8Encoding(true));
        Message("Profile token history exported.");
    }
    static void PlotTokens(UniformGrid plot,long?[] values,int height,int selected,Func<int,string> caption,
        Action<int>? pick=null,Action<string>? hover=null){
        plot.Children.Clear();
        double peak=Math.Max(1L,values.Max()??0);
        for(int i=0;i<values.Length;i++){
            int index=i;
            var v=values[i];
            string text=caption(i);
            var col=new Grid{ToolTip=text,Background=System.Windows.Media.Brushes.Transparent};
            if(pick!=null){
                col.Cursor=System.Windows.Input.Cursors.Hand;
                col.MouseLeftButtonUp+=(_,_)=>pick(index);
            }
            if(hover!=null){
                col.MouseEnter+=(_,_)=>hover(text);
                col.MouseLeave+=(_,_)=>hover("");
            }
            var bar=new Border{VerticalAlignment=VerticalAlignment.Bottom,Height=v==null?1:Math.Max(3,(height-3)*(double)v.Value/peak),
                MaxWidth=46,Margin=new Thickness(values.Length>55?.5:2,0,values.Length>55?.5:2,0),CornerRadius=new CornerRadius(3,3,0,0),
                Background=Color(v==null?"#384A63":v==0?"#496275":i==selected?"#A4B8FF":"#57D7BB")};
            col.Children.Add(bar);plot.Children.Add(col);
        }
    }
    void SelectMonth(int index){
        if(index<0||index>=monthsAvailable.Length)return;
        monthIndex=index;DrawAccount();
    }
    void DrawAccount(){
        profileDirty=false;
        Set("AccountSync",AccountStatus());
        B("AccountRefresh").IsEnabled=!dry&&!loading&&DisabledReason()=="";
        bool hasDays=monthsAvailable.Length>0;
        B("ExportData").IsEnabled=!accountTab||hasDays;
        var runs=Get<UniformGrid>("AccountRuns");runs.Children.Clear();
        var totals=Get<UniformGrid>("AccountTotals");totals.Children.Clear();
        string Number(long? n)=>n is long v?Presence.Num(v):"–";
        var a=account;
        AddMetric(runs,"CURRENT STREAK",DayCount(a?.Current),"Work + Codex","Current streak from the profile","#67E8CE");
        AddMetric(runs,"LONGEST STREAK",DayCount(a?.Longest),"Personal best","Longest streak from the profile","#F7C58A");
        AddMetric(runs,"LONGEST TURN",a?.Turn is long t?$"{t/3600:00}:{t/60%60:00}:{t%60:00}":"–","Hours · min · sec","Longest running turn in the profile","#B7CCFF");
        AddMetric(totals,"LIFETIME TOKENS",Number(a?.Lifetime),"All time","Lifetime total from the profile","#F2F6FC");
        var best=a?.Days.Where(x=>x.Value==a.Peak).Select(x=>(DateOnly?)x.Key).Min();
        AddMetric(totals,"PEAK DAILY TOKENS",Number(a?.Peak),best.HasValue?Day(best.Value):"Single day","Highest daily total from the profile","#67E8CE");
        Get<StackPanel>("AccountHistory").Visibility=ShowIf(hasDays);
        string hint=hasDays?"":a!=null?"The profile returned no daily readings.":DisabledReason()!=""?"Profile sync is disabled.":
            loading?"Reading the signed-in Codex profile…":"Open the latest Codex desktop app, sign in and click Refresh.";
        Get<TextBlock>("AccountHint").Visibility=ShowIf(hint!="");Set("AccountHint",hint);
        var daily=Get<UniformGrid>("AccountDays");var monthly=Get<UniformGrid>("AccountMonths");
        if(!hasDays||a==null){
            daily.Children.Clear();monthly.Children.Clear();
            foreach(string field in new[]{"AccountDayInfo","AccountStart","AccountEnd","AccountCoverage","MonthStart","MonthEnd"})Set(field,"");
            B("AccountMonth").Content="";
            return;
        }
        var month=monthsAvailable[monthIndex];
        B("AccountMonth").Content=MonthName(month)+"  ▾";
        int length=DateTime.DaysInMonth(month.Year,month.Month);
        var values=Enumerable.Range(0,length).Select(i=>DailyTokens(month.AddDays(i))).ToArray();
        string summary=Number(MonthTotal(month))+" tokens  ·  "+values.Count(x=>x.HasValue)+" reported days";
        Set("AccountDayInfo",summary);
        string Label(long? v)=>v.HasValue?Number(v)+" tokens":"No reading";
        PlotTokens(daily,values,91,Array.FindIndex(values,x=>x==values.Max()),i=>Day(month.AddDays(i))+"  ·  "+Label(values[i]),
            hover:text=>Set("AccountDayInfo",text==""?summary:text));
        Set("AccountStart",Day(month));Set("AccountEnd",Day(month.AddDays(length-1)));
        Set("AccountCoverage",Day(a.Days.Keys.Min())+" – "+Day(a.Days.Keys.Max()));
        var sums=monthsAvailable.Select(MonthTotal).ToArray();
        PlotTokens(monthly,sums,70,monthIndex,i=>MonthName(monthsAvailable[i])+"  ·  "+Label(sums[i]),SelectMonth);
        Set("MonthStart",MonthName(monthsAvailable[0]));Set("MonthEnd",MonthName(monthsAvailable[^1]));
    }
}
