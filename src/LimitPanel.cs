using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Orbit;
sealed partial class Shell{
    static readonly string[] LimitModes=["Off","Dashboard only","Pinned text","Link buttons","Text + buttons"];
    static readonly string[] WindowsToShow=["Both windows","5-hour only","Weekly only"];
    LimitDisplay limitDraft;
    LimitWindows windowDraft;

    void InitLimits(){
        Bind("LimitSettings",()=>Navigate(3));
        Bind("LimitMode",()=>Choose("LimitMode",LimitModes,(int)limitDraft,i=>PickLimits((LimitDisplay)i,windowDraft)));
        Bind("LimitWindow",()=>Choose("LimitWindow",WindowsToShow,(int)windowDraft,i=>PickLimits(limitDraft,(LimitWindows)i)));
    }
    internal void PickLimits(LimitDisplay mode,LimitWindows windows){
        limitDraft=mode;windowDraft=windows;
        B("LimitMode").Content=LimitModes[(int)mode]+"  ▾";
        B("LimitWindow").Content=WindowsToShow[(int)windows]+"  ▾";
        Get<StackPanel>("LimitChoices").Visibility=ShowIf(mode!=LimitDisplay.Off);
        string info=mode switch{
            LimitDisplay.Off=>"Show your remaining 5-hour and weekly allowances. Orbit only checks limits when this option is enabled.",
            LimitDisplay.Local=>"Show remaining percentages in Orbit only. No limit values go to Discord.",
            LimitDisplay.Text=>"Pin remaining percentages to the start of every Codex card’s second line. Longer card text may be shortened.",
            LimitDisplay.Buttons=>"Keep both card lines intact. Only other viewers see the buttons. They open OpenAI’s public Codex pricing page.",
            _=>"Pin remaining percentages to every Codex card and add buttons for other viewers. Buttons open OpenAI’s public Codex pricing page."
        };
        Set("LimitHelp",info);
        var sample=CodexLimits.Sample.Current(0,windows);
        Set("LimitSample",mode==LimitDisplay.Local?string.Join(" · ",sample.Labels())+"   /   Local only":sample.Line("GPT-6 · High",mode));
        string[] labels=sample.Buttons(mode);
        Set("ButtonSample",string.Join("     ",labels.Select(s=>"↗  "+s)));
        Get<TextBlock>("ButtonSample").Visibility=ShowIf(labels.Length!=0);
    }
    void RenderLimits(Snapshot? snap,Options opts){
        bool show=snap!=null&&CodexLimits.Enabled(snap,opts)&&!agent.Paused&&agent.Protection==""&&agent.Demo==null;
        Get<StackPanel>("LimitPanel").Visibility=ShowIf(show);
        if(!show)return;
        var limits=snap!.VisibleLimits(opts);
        string status=snap.LimitStatus==""?"Not reported":snap.LimitStatus;
        Get<UniformGrid>("LimitTiles").Columns=opts.LimitWindows==LimitWindows.Both?2:1;
        void Meter(string key,Remaining? reading,bool visible){
            var box=Get<Border>(key+"Tile");
            box.Visibility=ShowIf(visible);
            Set(key+"Left",reading==null?status:reading.Percent+"%");
            var track=Get<Grid>(key+"Track");
            Get<Border>(key+"Fill").Width=track.ActualWidth*(reading?.Percent??0)/100d;
            box.ToolTip=reading?.Reset is long reset?"Resets "+DateTimeOffset.FromUnixTimeSeconds(reset).LocalDateTime.ToString("MMM d, HH:mm")+" · Windows time":
                reading!=null?"Remaining allowance reported by Codex":status=="Not reported"?"Codex did not report this window. It stays off Discord.":status;
        }
        Meter("Five",limits.Five,opts.LimitWindows!=LimitWindows.Week);
        Meter("Week",limits.Week,opts.LimitWindows!=LimitWindows.FiveHours);
        string label=!opts.Share||!Paths.Release.Configured||opts.LimitDisplay==LimitDisplay.Local?"Local only":LimitModes[(int)opts.LimitDisplay];
        Set("LimitCaption",!limits.Any?status=="Updating…"?"Checking Codex limits…":"No current values to share":
            label+"  ·  "+(opts.LimitWindows==LimitWindows.Both&&(limits.Five==null||limits.Week==null)?"Codex reported one window":"Remaining Codex allowance"));
    }
}

