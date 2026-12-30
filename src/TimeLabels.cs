namespace Orbit;
sealed partial class Shell
{
    static string TrackingLine(Overview report){
        if(report.Tracking?.Since is DateTime first)
            return "Tracking since "+first.ToString("MMM d, yyyy · HH:mm",CultureInfo.InvariantCulture)+" "+report.ZoneName+(report.Tracking.Estimated?" (setup estimate)":"");
        var dated=report.Days.Where(d=>d.Value.Time>0).Min(d=>(DateOnly?)d.Key);
        return dated.HasValue?"Tracking since at least "+Day(dated.Value):"Tracking since · Start unavailable";
    }
    string TrackingDetails(Overview report){
        var info=report.Tracking;
        var lines=new List<string>{TrackingLine(report)};
        string Date(DateOnly? d)=>d.HasValue?Day(d.Value):"Unavailable";
        DateOnly? First(Func<DayLog,bool> match)=>report.Days.Where(d=>match(d.Value)).Min(d=>(DateOnly?)d.Key);
        var imported=report.Days.Values.Sum(d=>d.Imported);
        if(imported>0)lines.Add("Restored  ·  "+Duration(imported)+" on "+Date(First(d=>d.Imported>0))+"  ·  already included in totals");
        if(info!=null&&info.UndatedChat+info.UndatedCode>0)
            lines.Add("All time only  ·  "+Duration(info.UndatedChat+info.UndatedCode)+" without a reliable date");
        lines.Add("First local session  ·  "+Date(report.Available?report.Sessions.Min(s=>(DateOnly?)s.Day):null));
        lines.Add("First profile token reading  ·  "+Date(account?.Days.Keys.Min(d=>(DateOnly?)d)));
        lines.Add("First active period  ·  "+Date(First(d=>d.Visits>0)));
        var firstHour=First(d=>d.Hours is {Length:24} hours&&hours.Any(s=>s>0));
        int hour=firstHour.HasValue?Array.FindIndex(report.Days[firstHour.Value].Hours!,x=>x>0):-1;
        lines.Add("First measured hour  ·  "+Date(firstHour)+(hour>=0?$" · {hour:00}:00–{hour:00}:59":""));
        return string.Join("\n",lines);
    }
}
