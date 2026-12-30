using System.Windows;
using System.Windows.Controls;

namespace Orbit;
static partial class Tests {
    static void CheckLimits(DesktopView view,Stats data,Options o){
        static CodexLimits Read(string json){
            using var doc=JsonDocument.Parse(json);return CodexLimits.Parse(doc.RootElement);
        }
        var both=Read("""{"rateLimits":{"primary":{"usedPercent":99,"windowDurationMins":300}},"rateLimitsByLimitId":{"codex":{"limitId":"codex","primary":{"windowDurationMins":10080,"usedPercent":32},"secondary":{"windowDurationMins":300,"usedPercent":18}}}}""");
        Check(both==CodexLimits.Sample,"Prefer the Codex bucket and identify swapped quota windows by duration");
        var one=Read("""{"rateLimits":{"primary":{"usedPercent":31,"windowDurationMins":10080,"resetsAt":1234},"secondary":null}}""");
        Check(one.Five==null&&one.Week?.Percent==69&&one.Current(1233,LimitWindows.Both).Line("Testing",LimitDisplay.Text)=="Week 69% left · Testing","Weekly-only primary never produces a fake 5h value");
        Check(one.Expired(1234)&&!one.Current(1234,LimitWindows.Both).Any,"Drop expired readings at the exact reset second");
        Check(!Read("""{"rateLimitsByLimitId":{"other":{"primary":{"windowDurationMins":300,"usedPercent":90}}}}""").Any,"No unrelated quota fallback");
        Check(!Read("""{"rateLimits":{"primary":{"windowDurationMins":300,"usedPercent":-1},"secondary":{"windowDurationMins":10080,"usedPercent":101}}}""").Any,"Invalid percentages never become a valid reading");
        Check(!Read("""{"rateLimits":{"primary":{"windowDurationMins":15,"usedPercent":15},"secondary":{"windowDurationMins":300}}}""").Any,"Skip unknown windows and missing fields");
        Check(Read("""{"rateLimits":{"primary":{"windowDurationMins":300,"usedPercent":100},"secondary":{"windowDurationMins":10080,"usedPercent":0}}}""") is {Five.Percent:0,Week.Percent:100},"Zero and full allowance remain distinct from missing data");
        Check(both.Current(0,LimitWindows.Week).Five==null,"Select weekly window");
        Check(both.Current(0,LimitWindows.FiveHours).Week==null,"Select five hour window");
        var opts=o with{LimitDisplay=LimitDisplay.Text};
        var s=Presence.Build(view with{Mode="Codex",Valid=true,Open=true,Private=false},data,opts,1234,0) with{Limits=both};
        Check(s.Cards.Length>1&&Enumerable.Range(0,s.Cards.Length).All(i=>{
            var next=s with{Index=i};
            var p=Presence.Payload(next,opts);
            return p["state"]!.ToString().StartsWith("5h 82% left · Week 68% left · ")&&p["details"]!.ToString()==next.Current.Details&&p["buttons"]==null;
        }),"Pinned text on every rotated card without replacing the activity");
        foreach(var icon in new[]{"waiting","completed","flame","idle","editing","thinking"}){
            var action=s with{Cards=[new("Test event","Card text",icon)],Index=0};
            var p=Presence.Payload(action,opts);
            Check(p["state"]?.ToString()=="5h 82% left · Week 68% left · Card text"&&
                p["assets"]?["large_image"]?.ToString()==o.ActualArt+"/"+icon+".gif","Pinned percentages preserve activity artwork · "+icon);
        }
        var wide=both.Line(string.Concat(Enumerable.Repeat("🟢",50)),LimitDisplay.Text);
        Check(Encoding.UTF8.GetByteCount(wide)<=128&&wide.EndsWith("…")&&!wide.Contains('�'),"Keep both limits even with long UTF-8 states");
        foreach(var mode in new[]{LimitDisplay.Local,LimitDisplay.Off}){
            var p=Presence.Payload(s,opts with{LimitDisplay=mode});
            Check(p["state"]!.ToString()==s.Current.State&&p["buttons"]==null,"Never share limits in "+mode);
        }
        foreach(var mode in new[]{LimitDisplay.Both,LimitDisplay.Buttons}){
            var p=Presence.Payload(s,opts with{LimitDisplay=mode});
            var labels=SentActivity.From(p).ButtonText;
            Check(p["buttons"] is JsonArray a&&a.Count==2&&a.All(x=>x!["url"]!.ToString()==CodexLimits.Help&&x["label"]!.ToString().Length<=32)&&
                labels.Contains("82%")&&labels.Contains("68%")&&(p["state"]!.ToString()==s.Current.State)==(mode==LimitDisplay.Buttons),"Discord buttons and privacy preview · "+mode);
        }
        var week=s with{Limits=new(null,new(69,null))};
        Check(Presence.Payload(week,opts with{LimitDisplay=LimitDisplay.Both})["buttons"] is JsonArray {Count:1}&&week.StateLine(opts).StartsWith("Week 69% left"),"Only include reported windows in Discord payload");
        foreach(string mode in new[]{"ChatGPT","Demo · Codex","Work"}){
            var other=s with{Desktop=s.Desktop with{Mode=mode}};
            Check(other.StateLine(opts)==other.Current.State&&other.LimitButtons(opts with{LimitDisplay=LimitDisplay.Both}).Length==0,"No limits for "+mode);
        }
        Check(!(s with{Desktop=s.Desktop with{Private=true}}).VisibleLimits(opts).Any&&!(s with{Reason="Blocked project"}).VisibleLimits(opts).Any,"Private and blocked cards suppress limits");
        Check(new Options().LimitDisplay==LimitDisplay.Off&&JsonSerializer.Deserialize<Options>("{}")!.LimitDisplay==LimitDisplay.Off,"Limit sharing defaults to off");
        int calls=0;
        var feed=new LimitFeed(_=>{Interlocked.Increment(ref calls);return Task.FromResult(both);});
        Check(feed.Poll(false,0).Data==null&&calls==0,"No read while disabled");
        Check(SpinWait.SpinUntil(()=>feed.Poll(true,0).Data==both,2500)&&calls==1,"Background reads are cached");
        feed.Stop();Check(feed.Poll(true,0).Data==null&&calls==1,"Stop clears cached allowances");
        var error=new LimitFeed(_=>Task.FromException<CodexLimits>(new InvalidDataException()));
        Check(SpinWait.SpinUntil(()=>error.Poll(true,0).Status=="Unavailable",2500)&&error.Poll(true,0).Data==null,"Unavailable allowance never becomes a fake zero");
        error.Stop();
        var agent=new Agent(opts){Live=week};
        var shell=new Shell(agent,true);
        shell.Render();
        Check(shell.Get<TextBlock>("FiveLeft").Text=="Not reported"&&shell.Get<TextBlock>("WeekLeft").Text=="69%"&&
            shell.Get<TextBlock>("State").Text.StartsWith("Week 69% left"),"Dashboard shows the reported window and real presence text");
        agent.Paused=true;shell.Render();
        Check(shell.Get<StackPanel>("LimitPanel").Visibility==Visibility.Collapsed,"Pause hides allowance meters");
        agent.Paused=false;
        shell.Navigate(3);
        shell.PickLimits(LimitDisplay.Local,LimitWindows.Week);
        shell.Get<Button>("Save").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(agent.Options.LimitDisplay==LimitDisplay.Local&&agent.Options.LimitWindows==LimitWindows.Week,"Persist the local-only display and window selection");
        shell.Cleanup();
    }
}

