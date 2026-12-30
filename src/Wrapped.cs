using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Orbit;
sealed partial class Shell
{
    readonly string[] wrappedLooks=["Aurora","Afterglow","Ultraviolet"];
    int wrappedYear,wrappedStyle;
    bool savingWrapped,localWrapped;
    void DefaultWrapped(){
        localWrapped=false;
        C("WrappedNames").IsChecked=false;
        Get<Image>("WrappedImage").Source=null;
        nextProgress=0;
    }
    void SwitchWrapped(bool local){
        if(localWrapped==local)return;
        DefaultWrapped();
        localWrapped=local;
        UpdateHistory();
        RenderProgress();
    }
    internal static Dictionary<DateOnly,long> ProfileYear(AccountUsage? data,int year)=>
        data?.Days.Where(p=>p.Key.Year==year&&p.Value>0).ToDictionary()??new();
    internal static int BestRun(IEnumerable<DateOnly> dates){
        int best=0,run=0,last=-2;
        foreach(var date in dates.Order()){
            run=date.DayNumber==last+1?run+1:1;
            best=Math.Max(best,run);last=date.DayNumber;
        }
        return best;
    }
    void InitWrapped(){
        Bind("WrapProfile",()=>SwitchWrapped(false));
        Bind("WrapLocal",()=>SwitchWrapped(true));
        Bind("WrappedYear",()=>{
            var r=agent.History.Current;
            var years=(localWrapped?HistoryResult?.Daily.Keys:account?.Days.Keys)?.Select(d=>d.Year)
                .Append(r.Today.Year).Distinct().OrderDescending().ToArray()??[r.Today.Year];
            Choose("WrappedYear",years.Select(y=>y.ToString()).ToArray(),Array.IndexOf(years,wrappedYear),i=>{wrappedYear=years[i];nextProgress=0;RenderProgress();});
        });
        Bind("WrappedStyle",()=>Choose("WrappedStyle",wrappedLooks,wrappedStyle,i=>{wrappedStyle=i;nextProgress=0;RenderProgress();}));
        C("WrappedNames").Click+=(_,_)=>{nextProgress=0;RenderProgress();};
        Bind("WrappedSave",()=>{
            if(DisabledReason()!=""||Get<Image>("WrappedImage").Source is not BitmapSource image)return;
            var dlg=new SaveFileDialog{Filter="PNG image (*.png)|*.png",FileName=$"Orbit-Wrapped-{wrappedYear}-{(localWrapped?"Local":"Profile")}-{wrappedLooks[wrappedStyle]}.png"};
            savingWrapped=true;
            try{
                if(dlg.ShowDialog(Window)!=true||DisabledReason()!=""||!ReferenceEquals(image,Get<Image>("WrappedImage").Source))return;
                WritePng(image,dlg.FileName);Message("Wrapped saved locally.");
            }finally{savingWrapped=false;}
        });
    }
    void DrawWrapped(Overview report){
        TabStyle("WrapProfile",!localWrapped);
        TabStyle("WrapLocal",localWrapped);
        Get<StackPanel>("WrappedProject").Visibility=ShowIf(localWrapped);
        int current=localWrapped?report.Today.Year:Math.Max(report.Today.Year,account?.Days.Keys.Select(d=>d.Year).DefaultIfEmpty().Max()??0);
        if(wrappedYear==0||wrappedYear>current)wrappedYear=current;
        B("WrappedYear").Content=wrappedYear+"  ▾";
        B("WrappedStyle").Content=wrappedLooks[wrappedStyle]+"  ▾";
        if(!localWrapped){
            var dates=ProfileYear(account,wrappedYear);
            var picture=Get<Image>("WrappedImage");
            B("WrappedSave").IsEnabled=dates.Count>0;
            picture.Source=dates.Count==0?null:WrappedPoster(null,report,account,wrappedYear,wrappedStyle,false);
            string caption=account==null?loading?"Reading your Work + Codex profile…":"Profile unavailable. Refresh or switch to Local.":
                dates.Count==0?"No positive profile readings for this year. Select another year or switch to Local.":
                $"Profile {wrappedYear}   {Presence.Num(dates.Values.Sum())} tokens   ·   {dates.Count} active days";
            if(account?.Lifetime is long total){
                caption+="   ·   Lifetime   "+Presence.Num(total);
                if(account.Days.Values.Sum(v=>(decimal)v)!=total)caption+="   ·   Daily history differs from the lifetime summary.";
            }
            Set("WrappedNote",caption);
            return;
        }
        var h=Ready(report);
        bool hasData=h!=null&&h.Daily.Keys.Any(d=>d.Year==wrappedYear);
        B("WrappedSave").IsEnabled=hasData;
        Get<Image>("WrappedImage").Source=hasData?WrappedPoster(h!,report,account,wrappedYear,wrappedStyle,On("WrappedNames")):null;
        Set("WrappedNote",!hasData?h==null?SourceNote():"No local token activity in this year.":
            (h!.Partial?"Partial history. ":"")+"1800 × 1200 PNG. Includes private session totals and the top model. "+
            (On("WrappedNames")?"Project name included. Review before sharing.":"Project name hidden."));
    }
    internal static BitmapSource WrappedPoster(HistoryTotals? h,Overview report,AccountUsage? profile,int year,int style,bool reveal){
        var start=new DateOnly(year,1,1);
        var end=year==report.Today.Year?report.Today:new DateOnly(year,12,31);
        var stats=h==null?null:new TokenStats(h,start,end);
        var days=h==null?ProfileYear(profile,year):h.Daily.Where(x=>x.Key>=start&&x.Key<=end&&x.Value>0).ToDictionary();
        if(days.Count==0)throw new InvalidOperationException("No token activity for this year.");
        if(h==null)end=days.Keys.Max();
        var peak=days.OrderByDescending(x=>x.Value).ThenBy(x=>x.Key).FirstOrDefault();
        var months=Enumerable.Range(1,12).Select(m=>days.Where(p=>p.Key.Month==m).Sum(p=>p.Value)).ToArray();
        int high=Array.IndexOf(months,months.Max());
        var runs=h==null?0:report.Days.Where(x=>x.Key>=start&&x.Key<=end).Select(x=>x.Value.Longest).DefaultIfEmpty().Max();
        var badges=Milestones.Evaluate(profile,h==null?new Overview(end,[],new(),false):report).Where(b=>b.Earned&&!b.Private&&b.Reached?.Year==year&&(h!=null||b.Tokens||b.Name=="Unstoppable")).Select(x=>x.Name).ToArray();
        string project=stats?.Projects.FirstOrDefault(x=>x.Name!="Unassigned")?.Name??"Unassigned";
        var (bg,panel,key,alt)=style switch{
            1=>("#1B0F1C","#33202D","#FFB660","#FF6977"),
            2=>("#0E0A24","#211C41","#B6A1FF","#F677D1"),
            _=>("#081324","#13253B","#5DE9C5","#8FAFFF")};
        const string white="#F3F7FF",muted="#B5C2D9";
        var scene=new DrawingVisual();
        using(var dc=scene.RenderOpen()){
            void Txt(string value,double x,double y,double size,string color=white,bool bold=false,double width=1650){
                var font=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
                var text=new FormattedText(value,CultureInfo.GetCultureInfo("en-US"),FlowDirection.LeftToRight,font,size,Color(color),1);
                if(text.Width>width)text.SetFontSize(size*width/text.Width);
                dc.DrawText(text,new Point(x,y));
            }
            void Box(double x,double y,double w,double height,double r,string color)=>dc.DrawRoundedRectangle(Color(color),null,new Rect(x,y,w,height),r,r);
            void Ring(double x,double y,double a,double b,double angle,string color,double width){
                dc.PushTransform(new RotateTransform(angle,x,y));
                dc.DrawEllipse(null,new Pen(Color(color),width),new Point(x,y),a,b);
                dc.Pop();
            }
            void Dot(double x,double y,double r,string color)=>dc.DrawEllipse(Color(color),null,new Point(x,y),r,r);
            Box(0,0,1800,1200,0,bg);
            var random=new Random(731);
            for(int i=0;i<190;i++)Dot(random.Next(920,1800),random.Next(390),random.NextDouble()*1.7+.3,i%4==0?key:"#5B5B83");
            const int cx=1474,cy=197;
            dc.DrawEllipse(new RadialGradientBrush(Color(key).Color,Color("#00"+bg[1..]).Color),null,new Point(cx,cy),320,260);
            int tilt=style switch{1=>21,2=>-38,_=>-19};
            for(int i=0;i<7;i++)Ring(cx,cy,177+i*22,73+i*3,tilt,"#60"+alt[1..],2);
            dc.DrawEllipse(new LinearGradientBrush(Color(key).Color,Color(alt).Color,65),null,new Point(cx,cy),137,137);
            if(style==2)Dot(cx-18,cy-12,112,bg);
            if(style==1)for(int j=0;j<44;j++)Dot(cx+Math.Cos(j*Math.PI/22)*154,cy+Math.Sin(j*Math.PI/22)*154,3,key);
            Ring(cx,cy,250,81,tilt,white,4);
            Dot(cx+250*Math.Cos(tilt*Math.PI/180),cy+250*Math.Sin(tilt*Math.PI/180),14,key);
            Ring(95,81,23,23,0,key,7);Dot(95,81,10,white);Dot(115,61,8,alt);
            Txt("Orbit Wrapped",141,52,40,white,true);
            Txt(year.ToString(),455,53,40,key,true);
            string through="THROUGH "+end.ToString("MMM d").ToUpperInvariant();
            string originLine=h==null?"WORK + CODEX PROFILE TOKENS     /     "+through:
                "LOCAL CODEX TOKENS     /     "+(end.Month==12&&end.Day==31?"FULL YEAR":through)+"     /     "+h.Zone+(h.Partial?"     /     PARTIAL":"");
            Txt(originLine,76,145,26,alt,true,1030);
            Txt(Presence.Num(days.Values.Sum()),67,169,114,white,true,1070);
            int activeMonths=months.Count(v=>v>0);
            string detail=stats==null?activeMonths+(activeMonths==1?" active month":" active months"):
                stats.Sessions+(stats.Sessions==1?" session with usage":" sessions with usage");
            Txt(DayCount(days.Count).Replace(" day"," active day")+"     /     "+detail+"     /     "+badges.Length+
                (badges.Length==1?" dated achievement":" dated achievements"),77,318,30,key,false,1100);
            void Metric(int i,string title,string value,string note){
                int x=74+417*i;
                Box(x,403,399,157,24,panel);Txt(title,x+24,423,21,muted,true,346);
                Txt(value,x+22,451,40,i%2==0?key:white,true,350);Txt(note,x+24,510,22,muted,false,348);
            }
            Metric(0,"TOP MONTH",start.AddMonths(high).ToString("MMMM"),Presence.Num(months[high])+" tokens");
            Metric(1,"DAILY RECORD",peak.Key.ToString("MMM d"),Presence.Num(peak.Value)+" tokens");
            if(stats==null){
                Metric(2,"BEST STREAK",DayCount(BestRun(days.Keys)),"Consecutive days this year");
                Metric(3,"DAILY AVERAGE",Presence.Short(days.Values.Sum()/days.Count),"Tokens per active day");
                Txt("Work + Codex    /    Reported profile dates",510,602,24,muted,false,1210);
            }else{
            Metric(2,"TOP MODEL",stats.Models.FirstOrDefault()?.Name??"–","By token volume");
            Metric(3,"LONGEST SESSION",stats.Longest>0?Duration(stats.Longest):"–","Elapsed, including breaks");
            Txt("Longest active period    /    "+(runs>0?Duration(runs):"Unmeasured")+
                (reveal?"        ·        Top named project    /    "+project:""),510,602,24,muted,false,1210);
            }
            Txt("Monthly tokens",75,598,30,white,true);
            for(int i=0;i<12;i++){
                double height=months[i]==0?0:139*months[i]/(double)months.Max();
                int x=76+i*139;
                bool future=i>=end.Month;
                Box(x,828-Math.Max(4,height),120,Math.Max(4,height),6,future?panel:high==i?alt:months[i]==0?"#445475":key);
                if(months[i]>0)Txt(Presence.Short(months[i]),x,795-height,22,white,true,122);
                Txt(start.AddMonths(i).ToString("MMM"),x,838,21,muted);
            }
            var origin=start.AddDays(-(((int)start.DayOfWeek+6)%7));
            int cols=(new DateOnly(year,12,31).DayNumber-origin.DayNumber)/7+1;
            double step=1656d/cols;
            Txt("Daily activity",75,887,28,white,true);Txt("Less",1440,891,22,muted);Txt("More",1660,891,22,muted);
            void Cell(double x,double y,double ratio){
                Box(x,y,step-4,17,4,panel);
                if(ratio>0){dc.PushOpacity(.2+.8*Math.Sqrt(ratio));Box(x,y,step-4,17,4,key);dc.Pop();}
            }
            for(int j=0;j<5;j++)Cell(1498+j*step,899,j/4d);
            for(int offset=0;offset<=end.DayNumber-start.DayNumber;offset++){
                var day=start.AddDays(offset);
                int n=day.DayNumber-origin.DayNumber;
                Cell(76+n/7*step,947+n%7*21,days.GetValueOrDefault(day)/(double)Math.Max(1,peak.Value));
            }
            Txt(badges.Length==0?"No dated public achievements":"Unlocked    /    "+string.Join("    ·    ",badges),75,1125,25,alt,true,1645);
        }
        var image=new RenderTargetBitmap(1800,1200,96,96,PixelFormats.Pbgra32);
        image.Render(scene);image.Freeze();return image;
    }
}
