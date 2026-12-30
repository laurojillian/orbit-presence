using System.Windows;
using System.Windows.Controls;

namespace Orbit;
sealed partial class Shell{
    static readonly string[] ActivityNames=["Live Activity","Balanced","Statistics"];
    static readonly string[] ActivityButtons=["LiveChoice","BalanceChoice","StatsChoice"];
    ActivityMode activityDraft;
    void InitActivity(){
        for(int i=0;i<ActivityButtons.Length;i++){
            int index=i;
            Bind(ActivityButtons[i],()=>PickActivity((ActivityMode)index));
        }
        Bind("ShowHistory",()=>{
            var box=Get<StackPanel>("EventPanel");
            bool open=box.Visibility!=Visibility.Visible;
            box.Visibility=ShowIf(open);
            B("ShowHistory").Content=open?"History  ▴":"History  ▾";
        });
    }
    void PickActivity(ActivityMode mode){
        activityDraft=mode;
        for(int i=0;i<ActivityButtons.Length;i++)TabStyle(ActivityButtons[i],i==(int)mode);
        Set("ActivityModeHelp",mode switch{
            ActivityMode.Live=>"Keep the current Codex action and its artwork on screen while Codex is busy. Cards resume between turns.",
            ActivityMode.Balanced=>"Give actions a short lead, then rotate cards while Codex works. Adjust the lead under Smart rotation.",
            _=>"Keep cards and highlights rotating as Codex works. Approvals and completion still take priority."
        });
        Get<DockPanel>("LeadRow").Visibility=ShowIf(mode==ActivityMode.Balanced);
    }
    long nextTrace;
    internal void RenderTrace(Snapshot s,Options opts){
        bool protectedView=s.Reason!=""||agent.Paused||agent.Protection!=""||s.Desktop.Private||agent.Demo!=null;
        var trace=protectedView||!opts.Details||s.Desktop.Mode!="Codex"?ActivityTrace.Empty:agent.ActivityTrace;
        long tick=Environment.TickCount64;
        if(!dry&&!protectedView&&tick<nextTrace)return;
        nextTrace=tick+150;
        string mode=ActivityNames[(int)opts.ActivityMode];
        Set("ActivityNow",protectedView?agent.Demo!=null?"Simulator running":"Activity hidden":
            trace.Label.Length==0?mode:mode+"   ·   "+trace.Label+(trace.Inferred?" (inferred)":""));
        var ack=agent.LastSent;
        bool shared=opts.Share&&Paths.Release.Configured&&!protectedView;
        string status=protectedView?"Hidden":!shared?"Local only":ack==null?"Awaiting Discord":"Pending";
        string sync="No confirmed activity";
        if(shared&&ack!=null){
            string image=Presence.ImageKey(opts,s.Current.Icon);
            if(ack.Details==s.Current.Details&&ack.State==s.StateLine(opts)&&ack.ButtonText==string.Join(" · ",s.LimitButtons(opts))&&ack.Image==image&&ack.Timestamp==(opts.Timer?Math.Max(s.Start,0):0))
                status="In sync";
            var asset=ack.Image.Split('/').Last();
            sync=ack.Acknowledged.ToString("HH:mm:ss")+"   "+(asset==""?"Artwork off":asset);
        }
        Set("SyncStatus",status);
        Get<TextBlock>("SyncStatus").Foreground=Color(status=="In sync"?"#60E2C2":status=="Pending"?"#F7C58A":"#ACBBD3");
        Set("SyncDetails",sync);
        Set("LocalDetails",protectedView?"–":!opts.Art?"Artwork off":Theme.Local(opts,s.Current.Icon)+(opts.Animate&&opts.ActualArt.Length>0?".gif":""));
        string lines=trace.History.Length==0?"No recent events for this session.":string.Join("\n",
            trace.History.Select(x=>x.Utc.ToLocalTime().ToString("HH:mm:ss.fff")+"    "+ActivityInfo.Describe(x.Key)));
        Set("RecentEvents",lines);
    }
}
