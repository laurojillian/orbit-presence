using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace Orbit;
sealed partial class Shell
{
    void RenderTokens(){
        if(Environment.TickCount64<nextReport)return;
        nextReport=Environment.TickCount64+10000;
        B("ReportRange").Content=ranges[range]+"  ▾";
        var report=agent.History.Current;
        var end=report.Today;
        var start=range switch{0=>end,1=>report.Week,2=>report.Month,3=>end.AddDays(-29),_=>DateOnly.MinValue};
        var h=Ready(report);
        var stats=h==null?null:new TokenStats(h,start,end);
        var usage=stats?.Usage;
        Set("TokenStatus",(range==4?"Local breakdown  ·  ":"")+SourceNote()+"   ·   "+report.ZoneName+(stats==null?"":"   ·   "+Presence.Num(stats.Usage.Total)+" tokens   ·   "+stats.Sessions+" active sessions"));
        string note="Cached input and reasoning are subsets. The total follows Codex’s own counter.";
        if(usage is {Input:long input,Output:long output} u&&u.Total!=input+output)
            note+=" Reported input and output differ from the total by "+Presence.Num(Math.Abs(u.Total-input-output))+" tokens.";
        Set("PartsNote",note);
        var grid=Get<UniformGrid>("Breakdown");grid.Children.Clear();
        void Count(string name,string note,long? value,string tint)=>AddMetric(grid,name,value is long n?Presence.Short(n):"–",note,value.HasValue?Presence.Num(value.Value):"Breakdown unavailable",tint);
        Count("INPUT","Includes cache",usage?.Input,"#6CE7C8");
        Count("OUTPUT","Includes reasoning",usage?.Output,"#B6C7FF");
        Count("CACHED","Within input",usage?.Cache,"#F4F7FF");
        Count("REASONING","Within output",usage?.Reason,"#FFCC88");
        var map=Get<UniformGrid>("HourCells");map.Children.Clear();
        var peak=stats?.Map.Max()??0;
        Set("MapPeak",stats==null?"":"Peak  "+Presence.Short(peak));
        string[] names=["Mon","Tue","Wed","Thu","Fri","Sat","Sun"];
        for(int d=-1;d<7;d++)for(int hour=-1;hour<24;hour++){
            if(d<0||hour<0){
                map.Children.Add(LabelText(d>=0?names[d][..2]:hour>=0&&hour%3==0?hour.ToString("00"):"",10,"#A8BBD3"));continue;
            }
            var value=stats?.Map[d*24+hour]??0;
            int shade=value>0?(int)Math.Ceiling(4*Math.Sqrt(value/(double)peak)):0;
            map.Children.Add(new Border{CornerRadius=new CornerRadius(3),Margin=new Thickness(1),Background=Color(palette[shade]),
                ToolTip=stats==null?SourceNote():$"{names[d]}   {hour:00}:00–{hour:00}:59   ·   {Presence.Num(value)} tokens"});
        }
        var trends=Get<UniformGrid>("CurrentTrends");trends.Children.Clear();
        if(h!=null){
            foreach(var pair in TokenStats.Trends(h))
                AddMetric(trends,"VS "+pair.Name.ToUpperInvariant(),pair.Label,pair.Previous is long n?Presence.Short(n)+" prior":"Unavailable",
                    $"{pair.From:MMM d} – {pair.To:MMM d}  ·  {pair.Value:N0}\n{pair.PriorFrom:MMM d} – {pair.PriorTo:MMM d}  ·  {pair.Previous:N0}",pair.Delta<0?"#FFB585":"#6CE7C8");
            var forecast=TokenStats.Forecast(h);
            AddMetric(trends,"MONTH END",forecast is long f?Presence.Short(f):"–","Estimate","Current total plus the mean per completed day for each remaining date. Requires 3 completed days.","#B6C7FF");
        }
        void List(string id,string title,Ranking[]? values){
            var box=Get<StackPanel>(id);box.Children.Clear();
            box.Children.Add(LabelText(title,15,"#EBF4FF",true));
            if(values==null||values.Length==0){box.Children.Add(LabelText(h==null?"Unavailable":"No token activity",12,"#ACBED8"));return;}
            int i=0;
            foreach(var row in values.Take(10)){
                var line=new DockPanel{Margin=new Thickness(0,8,0,3),ToolTip=row.Name+"   ·   "+Presence.Num(row.Value)+" tokens"};
                var amount=LabelText(Presence.Short(row.Value),13,"#72E2CA",true);
                DockPanel.SetDock(amount,Dock.Right);line.Children.Add(amount);
                line.Children.Add(LabelText((++i).ToString("00")+"    "+row.Name,13,"#C5D5E9"));
                var fill=new Border{Background=Color(id=="TokenModels"?"#A5B6FF":"#57CDB7"),Height=3};
                box.Children.Add(line);box.Children.Add(fill);
                fill.RenderTransform=new System.Windows.Media.ScaleTransform(row.Value/(double)values[0].Value,1);
            }
        }
        List("TokenModels","Models",stats?.Models);
        List("TokenProjects","Projects",stats?.Projects);
        List("TopChats","Top 10 sessions   /   tokens in range",stats?.Top);
    }
}
