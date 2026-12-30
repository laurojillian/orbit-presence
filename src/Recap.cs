using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Orbit;
sealed partial class Shell
{
    bool savingRecap;
    DateOnly recapStart;
    (DateOnly Start,DateOnly End) RecapDates(Overview h){
        var start=monthly?h.Month.AddMonths(-offset):h.Week.AddDays(-7*offset);
        var end=monthly?start.AddMonths(1).AddDays(-1):start.AddDays(6);
        return (start,end>h.Today?h.Today:end);
    }
    internal static WindowStats LocalStats(Overview h,HistoryTotals history,DateOnly start,DateOnly end){
        var stats=WindowStats.Make(null,h,start,end);
        var rows=history.Daily.Where(x=>x.Key>=start&&x.Key<=end&&x.Value>0).OrderByDescending(x=>x.Value).ThenBy(x=>x.Key).ToArray();
        return stats with{Tokens=rows.Sum(x=>x.Value),Reported=rows.Length,
            HighDay=rows.Length>0?rows[0].Key:null,High=rows.Length>0?rows[0].Value:null};
    }
    void DrawRecap(Overview h){
        var (start,end)=RecapDates(h);
        recapStart=start;
        B("NextPeriod").IsEnabled=offset>0;
        B("PrevPeriod").IsEnabled=start>Earliest(h);
        B("PeriodKind").Content=(monthly?"Monthly":"Weekly")+"  ▾";
        Set("RecapDate",monthly?MonthName(start):$"{start:MMM d} – {end:MMM d, yyyy}");
        var history=HistoryResult;
        if(history==null||history.Zone!=h.ZoneName||history.From!=start||history.Today!=end||history.Failed){
            B("ExportRecap").IsEnabled=false;
            Get<Image>("RecapImage").Source=null;
            Set("RecapNote",history?.Failed==true?"Codex history unavailable. Check your local files or refresh.":"Reading local Codex history…");
            return;
        }
        var stats=LocalStats(h,history,start,end);
        bool hasData=stats.Reported>0||stats.Starts>0||stats.Seconds>0;
        B("ExportRecap").IsEnabled=hasData;
        Get<Image>("RecapImage").Source=hasData?RecapImageFor(account,h,stats,monthly,history):null;
        Set("RecapNote",!hasData?"No local Codex activity found for this period. Try an earlier date.":
            (history.Partial?"Partial history. Some sessions could not be counted. ":"Local Codex history · "+h.ZoneName+" · ")+
            "1600 × 1000 PNG. Includes private session totals. Review before sharing.");
    }
    void ExportRecap(){
        if(DisabledReason()!=""||Get<Image>("RecapImage").Source is not BitmapSource image)return;
        var dialog=new SaveFileDialog{Filter="PNG image (*.png)|*.png",FileName="Orbit-Recap-"+(monthly?"month-":"week-")+Iso(recapStart)+".png"};
        savingRecap=true;
        try{
            if(dialog.ShowDialog(Window)!=true||DisabledReason()!=""||!ReferenceEquals(image,Get<Image>("RecapImage").Source))return;
        }finally{savingRecap=false;}
        WritePng(image,dialog.FileName);
        Message("Recap saved locally.");
    }
    internal static void WritePng(BitmapSource image,string path){
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
        using var output=File.Create(path);encoder.Save(output);
    }
    internal static BitmapSource RecapImageFor(AccountUsage? account,Overview h,WindowStats stats,bool monthly,HistoryTotals history){
        const string white="#F4F8FF",muted="#A8BBD3",mint="#6BE7C7",blue="#A6B8FF",amber="#FFCC88";
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            void Txt(string value,double x,double y,double size,string color=white,bool bold=false,double width=1400){
                var font=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
                var text=new FormattedText(value,CultureInfo.GetCultureInfo("en-US"),FlowDirection.LeftToRight,font,size,Color(color),1);
                if(text.Width>width)text.SetFontSize(size*width/text.Width);
                dc.DrawText(text,new Point(x,y));
            }
            void Box(double x,double y,double w,double height,double r,string color)=>dc.DrawRoundedRectangle(Color(color),null,new Rect(x,y,w,height),r,r);
            void Ball(double x,double y,double radius,string color)=>dc.DrawEllipse(Color(color),null,new Point(x,y),radius,radius);
            void Ring(double x,double y,double a,double b,double theta,string color,double width){
                dc.PushTransform(new RotateTransform(theta,x,y));
                dc.DrawEllipse(null,new Pen(Color(color),width),new Point(x,y),a,b);
                dc.Pop();
            }
            dc.DrawRectangle(new LinearGradientBrush(Color("#0B1122").Color,Color("#132538").Color,28),null,new Rect(0,0,1600,1000));
            var random=new Random(87);
            for(int i=0;i<145;i++)Ball(60+random.Next(1500),random.Next(420),random.NextDouble()*1.8+.4,"#536789");
            var center=new Point(1309,209);
            dc.DrawEllipse(new RadialGradientBrush(Color("#4EA49E").Color,Color("#00234151").Color),null,center,322,300);
            for(int i=0;i<4;i++)Ring(1309,209,187+i*37,65+13*i,-28,"#37526C",2);
            Ring(1309,209,254,89,29,"#6F98E4",4);
            Ring(1309,209,224,78,-28,mint,4);
            Ball(1309,209,110,"#0E2034");
            dc.DrawEllipse(new LinearGradientBrush(Color(mint).Color,Color("#516CCC").Color,55),null,center,95,95);
            Ring(1309,209,122,122,0,"#507888",2);
            Ball(1111,316,14,mint);Ball(1506,318,11,blue);Ball(1457,75,8,amber);
            Ring(98,81,24,24,0,mint,8);Ball(98,81,10,white);Ball(119,59,8,blue);
            Txt("Orbit Recap",146,52,40,white,true);
            string period=monthly?MonthName(stats.From):$"{stats.From:MMM d} – {stats.To:MMM d, yyyy}";
            Txt((monthly?"MONTHLY":"WEEKLY")+"     /     "+period.ToUpperInvariant(),76,145,27,blue,true);
            Txt(stats.Tokens is long n?Presence.Num(n):"–",67,172,111,white,true,1000);
            Txt($"Codex history    /    {stats.Reported} active "+(stats.Reported==1?"day":"days")+"    /    "+h.ZoneName+(history.Partial?"    /    Partial":""),78,319,31,mint,false,990);
            var days=Enumerable.Range(0,stats.To.DayNumber-stats.From.DayNumber+1).Select(i=>stats.From.AddDays(i)).ToArray();
            long? Tokens(DateOnly day)=>history.Daily.TryGetValue(day,out long val)?val:null;
            int run=0,best=0;
            foreach(var day in days){run=Tokens(day)>0?run+1:0;best=Math.Max(best,run);}
            void Metric(int i,string title,string value,string color){
                int x=74+i*368;
                Box(x,403,347,142,24,"#1C3047");
                Txt(title,x+24,423,23,muted,true,303);
                Txt(value,x+22,459,44,color,true,302);
            }
            Metric(0,"SESSION STARTS",stats.Starts is int starts?Presence.Num(starts):"–",white);
            bool current=stats.To==h.Today&&account?.Current!=null;
            Metric(1,current?"PROFILE STREAK":"BEST LOCAL RUN",current?DayCount(account?.Current):stats.Reported>0?DayCount(best):"–",amber);
            Metric(2,stats.PeakHour!=null?"PEAK ACTIVE HOUR":"TOP START HOUR",stats.HourLabel,blue);
            Metric(3,"MEASURED TIME",stats.Seconds>0?Span(stats.Seconds):"–",mint);
            Txt("Daily Codex tokens",76,585,32,white,true);
            Txt(stats.High is long high&&stats.HighDay is DateOnly dayHigh?$"Peak   {Presence.Num(high)}    /    {dayHigh:MMM d}":"No local readings",874,586,28,blue,true,646);
            double step=1442d/days.Length;
            for(int i=0;i<days.Length;i++){
                var val=Tokens(days[i]);double height=val.HasValue?Math.Max(7,146d*val.Value/Math.Max(1L,stats.High??1)):3;
                double x=80+step*(i+.5),width=Math.Min(118,step*.73);
                Box(x-width*.5,799-height,width,height,Math.Min(8,height/2),val==null?"#47617B":days[i]==stats.HighDay?blue:mint);
                if(!monthly||i%3==0)Txt(days[i].ToString(monthly?"dd":"ddd"),x-(monthly?14:22),813,23,muted);
            }
            var unlocked=Milestones.Evaluate(account,h).Where(b=>!b.Private&&b.Earned&&b.Reached>=stats.From&&b.Reached<=stats.To).ToArray();
            Box(74,880,1451,2,1,"#345067");
            if(unlocked.Length>0){
                Txt("UNLOCKED",76,917,24,amber,true);
                Txt(string.Join("   /   ",unlocked.Select(b=>b.Name)),266,911,29,white,true,1240);
            }else{
                Txt("DAILY AVERAGE",76,917,24,mint,true);
                Txt(stats.Average is long avg?Presence.Num(avg)+" tokens per active day":"No local readings",322,911,29,white,true);
            }
        }
        var image=new RenderTargetBitmap(1600,1000,96,96,PixelFormats.Pbgra32);
        image.Render(visual);image.Freeze();return image;
    }
}
