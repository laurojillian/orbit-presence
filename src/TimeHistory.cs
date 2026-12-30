namespace Orbit;

// Time measured before daily logging can be dated only if its whole possible
// measurement window fits in one local day. Keep unresolved time in All time.
sealed record TrackingInfo(DateTime? Since,bool Estimated=false,long UndatedChat=0,long UndatedCode=0)
{
    internal static DateTime? Installation(string root,DateTime now){
        try{
            var assets=Path.Combine(root,"Assets");
            var stamps=new List<DateTime>{Directory.GetCreationTime(root),Directory.GetCreationTime(assets)};
            foreach(string name in new[]{"chat.gif","codex.gif","working.gif"}){
                var marker=new FileInfo(Path.Combine(assets,name));
                if(!marker.Exists||marker.CreationTime>marker.LastWriteTime.AddSeconds(2))return null;
                stamps.Add(marker.CreationTime);
            }
            var start=stamps.Min();
            if(start.Year<2000||stamps.Max()>now||(stamps.Max()-start).TotalSeconds>90||stamps.Max().Date!=start.Date)return null;
            return DateTime.SpecifyKind(start,DateTimeKind.Unspecified);
        }catch{return null;}
    }
    internal static LogBook Upgrade(LogBook old,long chat,long code,DateTime? setup,DateTime? lastWrite,DateTime now){
        if(old.Tracking!=null)return old;
        var days=old.Days;
        long datedChat=days.Values.Sum(x=>x.Chat),datedCode=days.Values.Sum(x=>x.Code);
        long chatGap=Math.Max(0,chat-datedChat),codeGap=Math.Max(0,code-datedCode);
        if(days.Count==0&&chat==0&&code==0)return old with{Tracking=new(now)};
        DateOnly? first=days.Keys.Min(d=>(DateOnly?)d);
        if(setup>now||setup>lastWrite||setup.HasValue&&first<DateOnly.FromDateTime(setup.Value))setup=null;
        if(setup is DateTime start&&lastWrite is DateTime end&&end<=now&&end>=start&&chat>=datedChat&&code>=datedCode
            &&(chatGap>0||codeGap>0)){
            var date=DateOnly.FromDateTime(start);
            var prior=days.GetValueOrDefault(date,new());
            // The oldest daily entry bounds the end of legacy tracking even
            // when the user upgrades several releases later.
            var limit=end.Date==start.Date?end:start.Date.AddDays(1);
            if((first==date||first==null&&end.Date==start.Date)&&
               days.Keys.All(d=>d<=DateOnly.FromDateTime(end))&&
               (decimal)chatGap+codeGap+prior.Time<=(long)Math.Ceiling((limit-start).TotalSeconds)+2){
                days=new(days);
                days[date]=prior with{Chat=prior.Chat+chatGap,Code=prior.Code+codeGap,ImportedChat=chatGap,ImportedCode=codeGap};
                chatGap=codeGap=0;
            }
        }
        return new(days,old.Projects,new(setup,true,chatGap,codeGap));
    }
}

sealed partial class Analytics
{
    // The marker, imported seconds and undated remainder are committed together.
    // Once upgraded, the JSON ledger is authoritative. The text counter remains
    // a compatibility copy and cannot replay a reset or a migration.
    internal (long Chat,long Code) BeginTracking(long chat,long code,DateTime now){
        if(Warning!="")return (chat,code);
        if(book.Tracking==null){
            string root=Path.GetDirectoryName(file)!;
            var text=Path.Combine(root,"active-seconds.txt");
            DateTime? written=File.Exists(text)?File.GetLastWriteTime(text):null;
            book=TrackingInfo.Upgrade(book,chat,code,TrackingInfo.Installation(root,now),written,now);
            dirty=true;
            Save();
        }
        Current=new(DateOnly.FromDateTime(now),history,new(book.Days),available,book.Tracking);
        return (book.Tracking!.UndatedChat+book.Days.Values.Sum(d=>d.Chat),
                book.Tracking.UndatedCode+book.Days.Values.Sum(d=>d.Code));
    }
}
