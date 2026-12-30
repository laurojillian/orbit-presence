namespace Orbit;

// A range is a snapshot of the reporting calendar, including the system zone
// behind the Windows choice. Local file cursors never enter a presence snapshot.
sealed record HistoryRange(DateOnly From,DateOnly To,string Zone,string Clock)
{
    internal static HistoryRange Full(DateOnly today,string zone)=>new(new(1970,1,1),today,zone,ReportClock.Resolve(zone).Id);
    internal static HistoryRange Live(DateOnly today,string zone,bool month=true){
        var monday=today.AddDays(-(((int)today.DayOfWeek+6)%7));
        var first=new DateOnly(today.Year,today.Month,1);
        return new(month&&first<monday?first:monday,today,zone,ReportClock.Resolve(zone).Id);
    }
}
sealed record CodexPeriods(long Today,long Week,long? Month,long? Lifetime=null)
{
    public static readonly CodexPeriods Sample=new(78500,340000,1540000,3245000);
    public static CodexPeriods? From(HistoryTotals? data,DateOnly date,string zone){
        if(data==null||data.Partial||data.Failed||data.Today!=date||data.Zone!=zone||
            data.From>date.AddDays(-(((int)date.DayOfWeek+6)%7)))return null;
        var first=new DateOnly(date.Year,date.Month,1);
        long? month=data.From<=first?data.Daily.Where(x=>x.Key>=first&&x.Key<=date).Sum(x=>x.Value):null;
        return new(data.TodayTokens,data.WeekTokens,month,data.From==new DateOnly(1970,1,1)?data.Daily.Values.Sum():null);
    }
}

// One cursor set per requested range. Coalesce identical requests, even when
// the window is open while the tray assistant is also rotating cards.
sealed class HistoryFeed
{
    sealed class Slot(HistoryRange range)
    {
        internal readonly CancellationTokenSource Cancel=new();
        internal readonly HistoryTokens Reader=new(range.To,range.Zone,range.From);
        internal Task<HistoryTotals>? Job;
        internal HistoryTotals? Result;
        internal long Next;
    }
    readonly object gate=new();
    readonly Dictionary<HistoryRange,Slot> slots=new();
    readonly HistoryRange?[] needs=new HistoryRange?[2];
    readonly Func<HistoryRange,CancellationToken,HistoryTotals>? testScan;
    internal HistoryFeed(Func<HistoryRange,CancellationToken,HistoryTotals>? scan=null){testScan=scan;}
    bool closed;
    void Release(HistoryRange key){
        if(slots.Remove(key,out var old)){old.Cancel.Cancel();old.Cancel.Dispose();}
    }
    public HistoryTotals? Request(bool ui,HistoryRange? key){
        lock(gate){
            if(closed)return null;
            int index=ui?1:0;
            var prior=needs[index];
            needs[index]=key;
            if(prior!=null&&prior!=key&&needs[1-index]!=prior)Release(prior);
            if(key==null)return null;
            if(!slots.TryGetValue(key,out var slot))slots[key]=slot=new(key);
            if(slot.Job is {IsCompleted:true} done){
                slot.Result=done.IsCompletedSuccessfully?done.Result:HistoryTotals.Unavailable(key.To,key.Zone);
                slot.Job=null;
                slot.Next=Environment.TickCount64+(key.To<DateOnly.FromDateTime(slot.Reader.ReportNow)?60000:4000);
            }
            if(slot.Job==null&&Environment.TickCount64>=slot.Next){
                var token=slot.Cancel.Token;
                slot.Job=Task.Run(()=>testScan?.Invoke(key,token)??slot.Reader.Scan(token),token);
            }
            return slot.Result;
        }
    }
    public void Stop(){
        lock(gate){
            closed=true;
            foreach(var key in slots.Keys.ToArray())Release(key);
        }
    }
}
