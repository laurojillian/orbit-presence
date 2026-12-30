namespace Orbit;

// Statistics use an explicit clock. Profile dates arrive without a time or offset.
static class ReportClock
{
    internal static readonly string[] Choices=["Windows","UTC","Europe/Berlin"];
    internal static int Index(string? id)=>Math.Max(0,Array.IndexOf(Choices,id));
    internal static TimeZoneInfo Resolve(string? id)=>id switch{
        "UTC"=>TimeZoneInfo.Utc,
        "Europe/Berlin"=>TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time"),
        _=>TimeZoneInfo.Local
    };
    internal static DateTime At(this TimeZoneInfo zone,DateTimeOffset instant)=>TimeZoneInfo.ConvertTime(instant,zone).DateTime;
    internal static DateOnly DayAt(this TimeZoneInfo zone,long seconds)=>DateOnly.FromDateTime(zone.At(DateTimeOffset.FromUnixTimeSeconds(seconds)));
    internal static long StartOfDay(this TimeZoneInfo zone,DateTimeOffset now){
        var midnight=zone.At(now).Date;
        while(zone.IsInvalidTime(midnight))midnight=midnight.AddMinutes(1);
        var offset=zone.IsAmbiguousTime(midnight)?zone.GetAmbiguousTimeOffsets(midnight).Max():zone.GetUtcOffset(midnight);
        return new DateTimeOffset(midnight,offset).ToUnixTimeSeconds();
    }
    internal static TimeZoneInfo Previous(string? id){
        if(!string.IsNullOrEmpty(id))try{return TimeZoneInfo.FindSystemTimeZoneById(id);}catch(TimeZoneNotFoundException){}catch(InvalidTimeZoneException){}
        return TimeZoneInfo.Local;
    }
    internal static LogBook Move(LogBook source,TimeZoneInfo from,TimeZoneInfo to,DateTimeOffset now){
        if(from.Id==to.Id)return source with{ZoneId=to.Id};
        var result=source with{ZoneId=to.Id};
        if(source.Tracking?.Since is not DateTime since)return result;
        since=DateTime.SpecifyKind(since,DateTimeKind.Unspecified);
        if(from.IsInvalidTime(since)||from.IsAmbiguousTime(since))return result with{Tracking=source.Tracking with{Since=null}};
        var start=new DateTimeOffset(since,from.GetUtcOffset(since));
        var converted=to.At(start);
        result=result with{Tracking=source.Tracking with{Since=converted}};
        // Aggregates have no precise timestamps. Re-date only a complete,
        // unambiguous single-day history and never spread it across two days.
        var oldDate=DateOnly.FromDateTime(since);
        var newDate=DateOnly.FromDateTime(converted);
        if(source.Days.Count!=1||!source.Days.TryGetValue(oldDate,out var row)||start>now||
            since.Date!=from.At(now).Date||converted.Date!=to.At(now).Date||
            from.GetUtcOffset(start)!=from.GetUtcOffset(now)||to.GetUtcOffset(start)!=to.GetUtcOffset(now))return result;
        if(row.Hours is {Length:24} hours){
            var shift=(to.GetUtcOffset(start)-from.GetUtcOffset(start)).TotalHours;
            if(shift!=Math.Truncate(shift))return result;
            var moved=new long[24];
            for(int i=0;i<24;i++)moved[(i+(int)shift+48)%24]=hours[i];
            row=row with{Hours=moved};
        }
        return result with{Days=new(){{newDate,row}}};
    }
}

sealed partial class Analytics
{
    internal TimeZoneInfo Calendar=TimeZoneInfo.Local;
    internal string ZoneName="Windows";
    internal void SetZone(string name,DateTimeOffset now){
        if(Warning.StartsWith("History unreadable"))return;
        var zone=ReportClock.Resolve(name);
        var from=ReportClock.Previous(book.ZoneId);
        bool changing=from.Id!=zone.Id;
        if(changing||book.ZoneId==null){
            book=ReportClock.Move(book,from,zone,now);
            dirty=true;Save();
        }
        Calendar=zone;ZoneName=ReportClock.Choices[ReportClock.Index(name)];
        var date=DateOnly.FromDateTime(zone.At(now));
        var current=book.Days.GetValueOrDefault(date);
        if(changing||current?.Reading==true&&counter.Missing(date))counter.Align(date,current);
        if(changing){
            previous=visit=0;session="";history=[];available=false;nextQuery=0;
        }
        Current=new(date,history,new(book.Days),available,book.Tracking,ZoneName);
    }
}

sealed partial class Shell
{
    int zoneIndex;
    void PickZone(int index){
        zoneIndex=index;
        B("StatsZone").Content=ReportClock.Choices[index]+"  ▾";
    }
    void InitZone(){
        Bind("StatsZone",()=>Choose("StatsZone",ReportClock.Choices,zoneIndex,PickZone));
    }
}
