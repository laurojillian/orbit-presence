namespace Orbit;
sealed partial class Shell
{
    internal HistoryTotals? HistoryResult;
    void ReleaseHistory(){
        if(dry)return;
        agent.UsageHistory.Request(true,null);
        HistoryResult=null;nextReport=nextProgress=0;
    }
    void UpdateHistory(){
        if(dry)return;
        var report=agent.History.Current;
        bool visible=Window.IsVisible&&Window.WindowState!=System.Windows.WindowState.Minimized&&DisabledReason()=="";
        HistoryRange? key=null;
        if(visible&&(Page==0||Page==1&&!accountTab||Page==10&&(progressTab==3||progressTab==4&&localWrapped)))
            key=HistoryRange.Full(report.Today,report.ZoneName);
        else if(visible&&Page==10&&progressTab==2){
            var (start,end)=RecapDates(report);
            key=new(start,end,report.ZoneName,agent.History.Calendar.Id);
        }
        var result=agent.UsageHistory.Request(true,key);
        if(ReferenceEquals(result,HistoryResult))return;
        HistoryResult=result;nextLive=0;
        nextReport=nextProgress=0;
    }
}
