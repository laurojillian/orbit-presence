using System.Windows;
using System.Windows.Controls;

namespace Orbit;
static partial class Tests
{
    static void CheckHistorySharing(DesktopView desktop,Stats d,Options options){
        var v=desktop with{Mode="Codex",Open=true,Valid=true,Private=false,Front=true};
        var c=Layout.HistoryCard();
        var o=options with{Layout=new([c]),Totals=true,Tokens=true,Code=true,Share=true,ProfileStats=false};
        var end=new DateOnly(2026,4,1);
        var key=HistoryRange.Live(end,"UTC");
        Check(key.From==new DateOnly(2026,3,30),"Monthly card also covers Monday in the previous month");
        var days=new Dictionary<DateOnly,long>{{end.AddDays(-2),200},{end.AddDays(-1),400},{end,100}};
        var hours=new long[24];hours[2]=100;
        var source=new HistoryTotals(end,"UTC",[200,400,100,0,0,0,0],hours,1,3){Daily=days,From=key.From};
        var totals=CodexPeriods.From(source,end,"UTC");
        Check(totals==new CodexPeriods(100,700,100),"Today, week and month never leak into each other");
        Check(CodexPeriods.From(source with{Partial=true},end,"UTC")==null&&CodexPeriods.From(source,end.AddDays(1),"UTC")==null&&CodexPeriods.From(source,end,"Windows")==null,"Do not broadcast partial, stale or wrong-zone values");
        var stats=d with{Ok=true,TodayTokens=888,HistoryUsage=totals,Period=new(222,444,10,20,1,"",0)};
        Card? Render(Options config,Stats data)=>new Fields(v,data,config,"Coding","working",60).Render(c);
        Check(Fields.WantsHistory(o,v)&&Fields.NeedsMonth(o)&&!Fields.UsesProfile(c),"History card is independent of official profile permission");
        Check(Render(o,stats) is {Details:"Codex · 100 tokens today",State:"700 this week · 100 this month"},"Discord gets session history instead of the observed baseline");
        Check(Render(o,stats with{HistoryUsage=null})==null&&Render(o with{Totals=false},stats)==null&&Render(o with{Tokens=false},stats)==null,"No fallback or hidden tokens in Discord");
        Check(!Fields.WantsHistory(o with{Share=false},v)&&!Fields.WantsHistory(o with{Tokens=false},v)&&!Fields.WantsHistory(o,v with{Private=true})&&
            !Fields.WantsHistory(o,v with{Mode="ChatGPT"})&&!Fields.WantsHistory(o with{Layout=Layout.Preset(1)},v),"Skip background history when the card is not eligible");
        var snap=Presence.Build(v,stats,o,1,12);
        var payload=Presence.Payload(snap,o);
        Check(payload["details"]?.ToString()==Render(o,stats)?.Details&&payload["state"]?.ToString()==Render(o,stats)?.State,"History reaches the outgoing Rich Presence payload");
        var h=new Overview(end,[],new(),true);
        var week=Shell.LocalStats(h,source,key.From,end);
        Check(week is {Tokens:700,High:400,Reported:3,Average:233}&&week.HighDay==end.AddDays(-1),"Recap peak, total and average use the same local days");
        Check(Shell.LocalStats(h,source,end,end) is {Tokens:100,High:100,Reported:1},"Exclude last month's activity from the monthly recap");
        int calls=0;
        var feed=new HistoryFeed((window,token)=>{Interlocked.Increment(ref calls);return source;});
        feed.Request(false,key);
        Check(SpinWait.SpinUntil(()=>feed.Request(true,key)==source,2000)&&calls==1,"Share one background history scan across consumers");
        feed.Request(true,null);
        Check(feed.Request(false,key)==source&&calls==1,"Closing the editor leaves Discord history live");
        feed.Request(false,null);feed.Stop();
        Check(feed.Request(false,key)==null,"Stopped feed releases results");
        var a=new Agent(options with{Share=false,Layout=Layout.Classic()});
        var ui=new Shell(a,true);
        void Click(string name)=>ui.Get<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click("Nav5");Click("RotationTab");Click("AddHistory");Click("AddHistory");ui.Render();
        Check(!ui.Get<Button>("AddHistory").IsEnabled&&a.Options.Layout!.Cards.Length==6,"Adding history changes the draft once");
        Click("Save");
        Check(a.Options.Layout!.Cards.SequenceEqual(Layout.Classic().Cards.Append(c)),"Saving history preserves the other cards");
        ui.Cleanup();
    }
}
