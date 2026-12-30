using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO.Pipes;
namespace Orbit;
static partial class Tests
{
    static void Check(bool success,string item)
    {
        if(!success)throw new Exception(item);
        passed.Add(item);
    }
    static readonly List<string> passed=new();
    public static int Run(string[] args)
    {
        string log=args.Last();
        var stats=Codex.Read();var ui=Desktop.Read();
        passed.Add($"LIVE db={stats.Ok} sessions={stats.Sessions} token={stats.Lifetime} detail={stats.Detail!=null} project={stats.Project.Length>0} ui={ui.Valid} {ui.Mode} {ui.Model} {ui.Effort}");
        Paths.Home=Path.Combine(Path.GetDirectoryName(log)!,"test-"+Guid.NewGuid().ToString("N"));
        Paths.Codex=Path.Combine(Paths.Home,"codex");
        Directory.CreateDirectory(Paths.Codex);
        var json="""{"other":42,"hooks":{"Stop":[{"hooks":[{"type":"command","command":"other"}]}]}}""";
        File.WriteAllText(Paths.Hooks,json);
        HookManager.Set(true);HookManager.Set(true);
        Check(HookManager.Count()==12,"12 registrations");
        var id=Guid.NewGuid().ToString();
        HookManager.Receive(new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(new{session_id=id,hook_event_name="PreToolUse",tool_name="apply_patch",prompt="DO NOT STORE"})));
        Check(File.ReadAllText(Path.Combine(Paths.Signals,id+".txt"))=="edit","Hook signal sanitised");
        var fixture=Guid.NewGuid();
        var start=new ProcessStartInfo(Environment.ProcessPath!,"--hook --test-input"){
            UseShellExecute=false,RedirectStandardInput=true,CreateNoWindow=true};
        start.Environment["ORBIT_FIXTURE"]=fixture.ToString();
        using(var sub=Process.Start(start)!){
            sub.StandardInput.WriteLine(JsonSerializer.Serialize(new{session_id=id,hook_event_name="UserPromptSubmit",prompt="DO NOT STORE"}));
            sub.StandardInput.Close();
            var home=Path.Combine(Path.GetTempPath(),"OrbitFixture-"+fixture);
            var signal=Path.Combine(home,"signals",id+".txt");
            Check(sub.WaitForExit(3000)&&File.Exists(signal)&&File.ReadAllText(signal)=="thinking","Windows hook process with stdin");
            File.Delete(signal);Directory.Delete(Path.Combine(home,"signals"));Directory.Delete(home);
        }
        HookManager.Set(false);
        Check(JsonNode.DeepEquals(JsonNode.Parse(json),JsonNode.Parse(File.ReadAllText(Paths.Hooks))),"Third party hooks preserved");
        Check(Desktop.ParseModel("GPT-6.3 Astra   Hoch")==("GPT-6.3 Astra","Hoch") && Desktop.ParseModel("6.2 Astra Sehr hoch")==("GPT-6.2 Astra","Sehr hoch"),"Two model layouts");
        Check(Codex.Folder(@"C:\Users\Name\Documents\Codex\2026-04-04\private")=="","Projectless chat name excluded");
        var view=new DesktopView(true,true,"Codex","GPT-6.3 Astra","Hoch",true,false,true);
        var d=new Stats(105,7145000,8,2,id,"Project X","","",214000,new(214000,200000,105000,14000,2300),true,"working",DateTime.UtcNow,HistoryUsage:new(0,0,0,7145000));
        var o=new Options{Share=true,Project=true};
        Paths.Save(o);Check(Paths.Load()==o,"Config roundtrip");
        var old=JsonNode.Parse(File.ReadAllText(Paths.Config))!.AsObject();
        old["Id"]="987654321098765432";old["ActualId"]="987654321098765432";old["ApplicationId"]="987654321098765432";
        Paths.Atomic(Paths.Config,old.ToJsonString());
        o=Paths.Load();Paths.Save(o);
        var saved=JsonNode.Parse(File.ReadAllText(Paths.Config))!.AsObject();
        Check(!saved.ContainsKey("Id")&&!saved.ContainsKey("ActualId")&&!saved.ContainsKey("ApplicationId")&&o.Share&&o.Project,"Legacy ID overrides ignored and removed on save");
        Check(!new Distribution("invalid","","Orbit").Configured&&!new Distribution("","","Orbit").Configured,"Invalid builds stay local");
        var s=Presence.Build(view,d,o,1234,0);
        Check(s.Cards.Length==5&&s.Current.State.Contains("Project X")&&Presence.Build(view,d,o,1234,15).Index==1,"Rotation");
        var redacted=Presence.Build(view,d,o with{Project=false,Model=false,Tokens=false,Totals=false},1234,0);
        Check(redacted.Cards.Length==1&&!redacted.Current.State.Contains("Project X")&&!redacted.Current.State.Contains("Astra"),"Privacy");
        Check(Presence.Build(view with{Private=true},d,o,1234,0).Reason!=""&&Presence.Build(new(),d,o,1234,0).Reason!="","Private and closed");
        var chat=Presence.Build(view with{Mode="ChatGPT"},d,o,1234,0);
        Check(chat.Cards.Length==1&&!chat.Current.State.Contains("Project X"),"No Codex data in ChatGPT");
        Check(Presence.Build(view with{Mode="ChatGPT"},d with{ChatSeconds=90},o,1234,17).Current.State.Contains("1m since setup"),"ChatGPT time rotation");
        Check(Presence.Payload(s,o with {ArtUrl="https://example.org/img"})["assets"]!["large_image"]!.ToString().EndsWith("/working.gif"),"Animated asset URL");
        foreach(var icon in new[]{"chat","codex","working","waiting","idle"}){
            var single=s with{Cards=[s.Current with{Icon=icon}],Index=0};
            string? Art(Options cfg)=>Presence.Payload(single,cfg)["assets"]?["large_image"]?.ToString();
            Check(Art(o)==Paths.Release.AssetBaseUrl.TrimEnd('/')+"/"+icon+".gif" && o.UrlOK &&
                Art(o with{Animate=false})==icon && Art(o with{Art=false})==null,
                "GIF, static and hidden artwork for "+icon);
        }
        ActivityTests(view,d,o);
        Ipc(s,o).GetAwaiter().GetResult();
        Ipc(s with{Limits=CodexLimits.Sample},o with{LimitDisplay=LimitDisplay.Both}).GetAwaiter().GetResult();
        var demo=Simulation.Build(o with{Theme=new("neon")},0,"Codex",0);
        Ipc(new Broadcast(demo,0,1234).Frame(0)!,demo.Settings,"neon-editing").GetAwaiter().GetResult();
        foreach(var pack in new[]{"supernova","blackhole","cyberpunk"})
            Ipc(s,o with{Theme=new(pack)},pack+"-working").GetAwaiter().GetResult();
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var agent=new Agent(o with{Share=false});
        agent.Live=s;
        var window=new Shell(agent);
        foreach(var i in new[]{3,2,1,4,0})window.Navigate(i);
        Check(window.Get<TextBlock>("Details").Text==s.Current.Details,"WPF tray startup and navigation");
        Check(window.Get<TextBlock>("ModelNow").Text=="GPT-6.3 Astra · High"&&
            Presence.Friendly("Sehr hoch")=="Extra High"&&Presence.ModelName("Standard")=="Default","English model and effort labels");
        Check(Presence.Num(1234567)=="1,234,567"&&
            window.Get<TextBlock>("Position").Text=="Card 1 of 5","English statistics and card counter");
        agent.Paused=true;window.Render();
        Check(window.Get<TextBlock>("Status").Text=="Paused"&&
            window.Get<Button>("Pause").Content.ToString()=="Resume","English pause and resume");
        agent.Paused=false;window.Render();
        Check(window.Window.FindName("Id")==null&&window.Window.FindName("SharedId")==null&&window.Window.FindName("Portal")==null,"No Discord ID controls");
        Check(window.Get<CheckBox>("Share").IsEnabled==Paths.Release.Configured,"Sharing availability matches build");
        window.Get<TextBox>("ArtUrl").Text="http://example.org";
        window.Get<Button>("Save").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(window.Get<TextBlock>("Notice").Text=="Enter a public HTTPS URL for your artwork folder.","Artwork validation");
        window.Cleanup();CheckEditor(view,d,o);CheckStudio(view,d,o);CheckInsights(view,d,o);CheckMilestones(view,d,o);CheckTimeHistory(view,d,o);CheckCalendar(view,d,o);CheckHistoryTokens();CheckHistorySharing(view,d,o);CheckSeven(view,d,o);CheckBeta(o);CheckActivityEngine(view,d,o);CheckLimits(view,d,o);app.Shutdown();
        File.WriteAllLines(log,passed);return 0;
    }
    static void ActivityTests(DesktopView v,Stats d,Options o){
        string Receive(string evt,string tool="",string cmd="",string other=""){
            var id=other.Length>0?other:d.Id;
            var raw=JsonSerializer.SerializeToUtf8Bytes(new{session_id=id,hook_event_name=evt,tool_name=tool,tool_input=new{command=cmd},prompt="private text",tool_response="private output"});
            HookManager.Receive(new MemoryStream(raw));
            return Signal.Read(id).Key;
        }
        foreach(var t in new (string evt,string tool,string cmd,string key,string icon)[]{
            ("UserPromptSubmit","","","thinking","thinking"),
            ("PreToolUse","apply_patch","secret patch","edit","editing"),
            ("PreToolUse","mcp__web__run","","search","searching"),
            ("PreToolUse","Bash","Get-ChildItem C:/private","command","terminal"),
            ("PreToolUse","Bash","python -m pytest -q","test","testing"),
            ("PreToolUse","Bash","dotnet test private.sln","test","testing"),
            ("PreToolUse","exec_command","npm run test:unit","test","testing"),
            ("PreToolUse","shell_command","node --inspect app.js","debug","debugging"),
            ("PreToolUse","Bash","python -m pdb private.py","debug","debugging"),
            ("PreToolUse","Bash","echo pytest debug","command","terminal"),
            ("PreToolUse","Bash","& 'C:/Program Files/tools/pytest.exe' --quiet","test","testing"),
            ("PreToolUse","Bash","py.test -q","test","testing"),
            ("PreToolUse","Bash","python_backup -m pytest","command","terminal"),
            ("PreToolUse","Bash","npm install debug","command","terminal"),
            ("PreToolUse","mcp__image_gen__imagegen","","image","image"),
            ("PreToolUse","other","","tool","working"),
            ("PostToolUse","Bash","cargo test","after-test","testing"),
            ("PostToolUse","apply_patch","","after-edit","editing"),
            ("SubagentStart","","","agents","agents"),
            ("SubagentStop","","","after-agents","agents"),
            ("PreCompact","","","compact","compact"),
            ("PostCompact","","","after-compact","compact"),
            ("PermissionRequest","","","waiting","waiting"),
            ("Stop","","","done","completed"),
            ("Interrupt","","","interrupted","idle")
        }){
            var key=Receive(t.evt,t.tool,t.cmd);
            var stat=d with{Hook=key,LastHook=DateTime.UtcNow};
            var s=Presence.Build(v,stat,o,1234,0);
            var body=Presence.Payload(s,o);
            Check(key==t.key && File.ReadAllText(Path.Combine(Paths.Signals,d.Id+".txt"))==t.key &&
                s.Current.Icon==t.icon && !body.ToJsonString().Contains("private") &&
                body["assets"]!["large_image"]!.ToString().EndsWith("/"+t.icon+".gif") &&
                Presence.Payload(s,o with{Animate=false})["assets"]!["large_image"]!.ToString()==ActivityInfo.StaticIcon(t.icon),
                t.evt+" "+t.key+" routes to "+t.icon);
        }
        Check(Receive("SessionStart")=="ready" && Receive("SessionEnd")=="ended","Session boundaries do not announce a success");
        var approval=Presence.Build(v,d with{Hook="waiting",LastHook=DateTime.UtcNow},o,1,77);
        Check(approval.Cards.Length==1 && approval.Current.Icon=="waiting","Waiting for approval suspends statistics");
        var idle=v with{Busy=false};
        var a=d with{Hook="done",LastHook=DateTime.UtcNow.AddSeconds(-14)};
        Check(Presence.Build(idle,a,o,1,77).Current.Icon=="completed" && Presence.Build(idle,a with{LastHook=DateTime.UtcNow.AddSeconds(-16)},o,1,0).Current.Icon=="codex","Completion held for 15 seconds");
        Check(Presence.Build(v,a with{Hook="after-test",LastHook=DateTime.UtcNow},o,1,89).Current.Icon=="testing" &&
            Presence.Build(v,a with{Hook="after-test"},o,1,0).Current.Icon=="working","Short actions are visible and expire");
        Check(Presence.Build(v,a,o with{Details=false},1,0).Current.Icon=="working" &&
            Presence.Build(v with{Mode="ChatGPT"},a,o,1,0).Current.Icon=="working","Detailed activity opt-out and ChatGPT isolation");
        Check(Presence.Build(v with{Private=true},a,o,1,0).Reason=="Private chat","Privacy wins over hook");
        Receive("PreToolUse","Bash","pytest");
        var other=Guid.NewGuid().ToString();
        Receive("PreToolUse","apply_patch","",other);
        Check(Signal.Read(d.Id).Key=="test"&&Signal.Read(other).Key=="edit"&&Signal.Read("../invalid").Key=="","Concurrent sessions remain isolated");
        var latest=Signal.Latest();
        Check(latest.Utc!=default && Signal.Read(d.Id).Key=="test","Reception tracked independently of the selected session");
        Check(ActivityInfo.Icons.Length==21,"21 different animations");
        foreach(var icon in Theme.Files){
            using var source=Paths.Resource("Assets."+icon+".gif");
            var decoder=new GifBitmapDecoder(source,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            if(decoder.Frames.Count!=32)throw new Exception("Invalid GIF "+icon);
        }
        Check(true,"All 189 GIFs decode with 32 frames");
    }

    static async Task Ipc(Snapshot s,Options o,string image="working"){
        var build=Paths.Release.Configured?Paths.Release:new Distribution("123456789012345678","","Orbit");
        string prefix="orbit-test-"+Guid.NewGuid().ToString("N");
        using var cts=new CancellationTokenSource(6500);
        var ct=cts.Token;
        using var server=new NamedPipeServerStream(prefix+0,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
        var srv=Task.Run(async ()=>{
            await server.WaitForConnectionAsync(ct);
            var (op,bytes)=await Rpc.Read(server,ct);
            if(op!=0||JsonNode.Parse(bytes)!["client_id"]!.ToString()!=build.ApplicationId)throw new Exception("Handshake");
            await Rpc.Write(server,3,"ping"u8.ToArray(),ct);
            if((await Rpc.Read(server,ct)).Item1!=4)throw new Exception("Ping");
            await Rpc.Write(server,1,JsonSerializer.SerializeToUtf8Bytes(new{evt="READY"}),ct);
            foreach(var isClear in new[]{false,true}){
                var reply=JsonNode.Parse((await Rpc.Read(server,ct)).Item2)!;
                var activity=reply["args"]!["activity"];
                if(reply["cmd"]!.ToString()!="SET_ACTIVITY"||isClear!=(activity==null))throw new Exception("Payload");
                if(!isClear&&(activity?["state"]?.ToString()!=s.StateLine(o)||
                    ((activity?["buttons"] as JsonArray)?.Count??0)!=s.LimitButtons(o).Length))throw new Exception("Card limits mismatch");
                if(!isClear && activity?["assets"]?["large_image"]?.ToString()!=o.ActualArt+"/"+image+".gif")throw new Exception("GIF payload");
                await Rpc.Write(server,1,JsonSerializer.SerializeToUtf8Bytes(new{nonce=reply["nonce"]!.ToString(),data=new{assets=new{large_image="mp:external/mock"}}}),ct);
            }
        });
        using var rpc=new Rpc(prefix,build);
        await rpc.Sync(s,o);
        Check(rpc.Status=="Connected to Discord","RPC mock connect, ping and publish "+image);
        Check(rpc.LastSent?.Details==s.Current.Details&&rpc.LastSent.State==s.StateLine(o)&&rpc.LastSent.ButtonText==string.Join(" · ",s.LimitButtons(o))&&rpc.LastSent.Image.EndsWith(image+".gif"),"Acknowledged activity matches sent fields");
        Check(rpc.Artwork=="GIF accepted by Discord media proxy","RPC image acknowledgement");
        await rpc.Sync(s,o with{Share=false});
        Check(rpc.LastSent==null,"Clear removes acknowledged preview");
        Check(rpc.Artwork=="No activity sent","Artwork status clears with activity");
        await srv;
        Check(rpc.Status=="Local preview","RPC mock clear");
    }
    public static int Render(string[] args)
    {
        string dest=args.Last();
        var app=new Application();
        var desktop=new DesktopView(true,true,"Codex","GPT-6","High",true,false,true);
        var stats=new Stats(127,3245000,8,4,"example","Orbit","","",48350,new(48350,41000,15000,7350),true,"edit",DateTime.UtcNow,4260,15600,78500,Period:new(340000,1540000,4200,16000,7,"GPT-6",4200),HistoryUsage:CodexPeriods.Sample);
        Agent a=new(new Options());
        a.Live=Presence.Build(desktop,stats,a.Options,DateTimeOffset.UtcNow.ToUnixTimeSeconds()-285,0);
        var today=DateOnly.FromDateTime(DateTime.Today);
        var random=new Random(42);
        var days=Enumerable.Range(0,120).ToDictionary(j=>today.AddDays(-j),j=>new DayLog(random.Next(14000,265000),920,random.Next(250,6800),3,1640,true));
        var samples=Enumerable.Range(0,364).SelectMany(j=>Enumerable.Range(0,j<5?4:random.NextDouble()<.42?0:random.Next(1,10)).Select(k=>
            new SessionStart(today.AddDays(-j),k%3==0?"GPT-6":"GPT-6 Mini",k%3==0?"Studio":"Orbit",(j+2*k)%24))).ToArray();
        var firstDate=days.Keys.Min();
        days[firstDate]=days[firstDate] with{Chat=days[firstDate].Chat+4260,Code=days[firstDate].Code+15600,ImportedChat=4260,ImportedCode=15600};
        a.History.Current=new(today,samples,days,true,new(firstDate.ToDateTime(new TimeOnly(8,15)),true));
        a.ChatSeconds=days.Values.Sum(x=>x.Chat);a.CodexSeconds=days.Values.Sum(x=>x.Code);a.Seconds=a.ChatSeconds+a.CodexSeconds;
        var shell=new Shell(a,true);var w=shell.Window;
        w.Width=1040;w.Height=744;
        var root=(FrameworkElement)w.Content;
        for(int i=0;i<60;i++){
            shell.Navigate(i>=34?1:i>=27?10:i>=24?5:i>=14?(i is 17 or 18 or >=20?1:9):i>=9?new[]{6,7,8,6,8}[i-9]:Math.Min(i,5));
            if(i>=27&&i<34){
                shell.DismissNotice();
                int kind=i==33?2:(i-27)%3;
                if(i==33)shell.RecapPeriod(true);
                var values=Enumerable.Range(0,330).Where(n=>n%11!=8).ToDictionary(j=>today.AddDays(-j),j=>(long)(250000+(j*1367237L%18000000)));
                var begin=i==33?a.History.Current.Month:a.History.Current.Week;
                shell.HistoryResult=new(today,a.History.Current.ZoneName,new long[7],new long[24],0,0){From=begin,
                    Daily=values.Where(k=>k.Key>=begin).ToDictionary(k=>k.Key,k=>k.Value+32000)};
                shell.SetAccount(new(8,34,values.Values.Sum(),values.Values.Max(),39780,values,DateTime.Today.AddHours(12)));
                shell.Get<Button>(new[]{"BadgeTab","TrendsTab","RecapTab"}[kind]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            if(shell.Page==1){
                var example=Enumerable.Range(0,320).Where(j=>j%9!=6&&j%13!=9).ToDictionary(j=>today.AddDays(-j),j=>(long)(250000+(j*1367237L%18000000)));
                if(i==34)example.Remove(today);
                shell.SetAccount(new(6,8,example.Values.Sum(),example.Values.Max(),15773,example,DateTime.Today.AddHours(12)));
            }
            if(i>=14&&i<24)shell.Get<Button>(i switch{15=>"PoliciesTab",16=>"DataTab",17=>"DetailsTab",22 or 23=>"AccountTab",18 or 20 or 21=>"OverviewTab",_=>"ShieldTab"}).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(i>=20&&i<24)shell.SelectRange(4);
            if(i>=34){
                var hours=Enumerable.Range(0,24).Select(h=>h<5||h>19?0L:(h*471793L%1837291)+380000).ToArray();
                var week=new long[7];int current=today.DayNumber-a.History.Current.Week.DayNumber;
                for(int idx=0;idx<current;idx++)week[idx]=12750000L+idx*325001;
                week[current]=hours.Sum();
                shell.HistoryResult=new(today,i==34?"Windows":"UTC",week,hours,6,9);
            }
            if(i>=35){
                a.History.Current=a.History.Current with{ZoneName="UTC"};
                a.History.ZoneName="UTC";a.History.Calendar=TimeZoneInfo.Utc;
                shell.SelectRange(i==36?1:0);
            }
            if(i==34){
                shell.Get<Button>("OverviewTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                shell.SelectRange(0);
            }
            if(i==12)((Button)shell.Get<StackPanel>("ProfileRows").Children[4]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(i==6)shell.Get<Button>("RotationTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(i==7)shell.Get<Button>("CardsTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(i==8)shell.Get<Button>("Insert").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(i==24){
                shell.Get<CheckBox>("HighlightsOn").IsChecked=true;
                shell.Get<Button>("RotationTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                shell.Get<CheckBox>("ProfileStats").IsChecked=true;
                shell.Get<Button>("AddStats").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            if(i==25)shell.Get<Button>("CardsTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(i==0||i>=37||i is 1 or 17 or 18 or 20 or 21){
                shell.HistoryResult=ExampleHistory(today,a.History.Current.ZoneName);
                var profileDays=shell.HistoryResult.Daily.ToDictionary();
                for(int offset=334;offset<365;offset++)profileDays[today.AddDays(-offset)]=17453000;
                shell.SetAccount(new(17,34,profileDays.Values.Sum(),profileDays.Values.Max(),4300,profileDays,DateTime.Today));
                if(i==0){shell.Navigate(0);shell.DismissNotice();}
                if(i is 37 or 38 or 43){
                    shell.Get<Button>("TokensTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));shell.SelectRange(2);
                }
                if(i is 39 or 40 or 41 or 42){
                    shell.Navigate(10);
                    shell.Get<Button>(i is 39 or 41?"GoalsTab":"WrappedTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    shell.DismissNotice();
                }
                if(i==44){shell.Navigate(5);shell.Get<Button>("RotationTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
            }
            if(i>=45){
                void ClickBeta(string name)=>shell.Get<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(i==45||i==46){shell.Navigate(5);ClickBeta("CardsTab");shell.Get<WrapPanel>("PresetList").Visibility=Visibility.Visible;ClickBeta("BrowsePicks");}
                else{shell.Navigate(4);ClickBeta(i==49?"ChangeTab":"UpdatesTab");}
                shell.DismissNotice();
            }
            if(i==50||i==51){
                shell.Navigate(5);
                shell.Get<Button>("RotationTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                shell.DismissNotice();
            }
            if(i==52||i==53){
                shell.Navigate(0);
                if(i==52)shell.Get<Button>("ShowHistory").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                a.ActivityTrace=new("Editing files",false,[new("edit",DateTime.UtcNow),new("after-command",DateTime.UtcNow.AddSeconds(-3)),new("command",DateTime.UtcNow.AddSeconds(-6)),new("thinking",DateTime.UtcNow.AddSeconds(-11))]);
            }
            if(i is 54 or 55){
                shell.Navigate(6);
                ((Button)shell.Get<StackPanel>("ProfileRows").Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                shell.Navigate(7);
                shell.SelectScene("editing");shell.SetSymbol("testing");
                shell.SelectScene("compact");shell.SetSymbol("terminal");
            }
            if(i>=56){
                a.Options=a.Options with{LimitDisplay=LimitDisplay.Text};
                a.Effective=a.Options;
                a.Live=a.Live! with{Limits=i==57?new CodexLimits(null,new(68,null)):CodexLimits.Sample};
                shell.PickLimits(LimitDisplay.Text,LimitWindows.Both);
                shell.Navigate(i>=58?3:0);
                if(i==56&&shell.Get<StackPanel>("EventPanel").Visibility==Visibility.Visible)
                    shell.Get<Button>("ShowHistory").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            int width=i is 57 or 59 or 55 or 51 or 53 or 46 or 48 or 38 or 41 or 42 or 7 or 13 or 18 or 19 or 21 or 23 or 26 or 30 or 31 or 32 or 34?794:1024;
            shell.Render();root.Measure(new Size(width,704));root.Arrange(new Rect(0,0,width,704));root.UpdateLayout();shell.Render();root.UpdateLayout();
            if(i==40)Shell.WritePng((BitmapSource)shell.Get<System.Windows.Controls.Image>("WrappedImage").Source,Path.Combine(dest,"wrapped.png"));
            if(i==29||i==33)Shell.WritePng((BitmapSource)shell.Get<System.Windows.Controls.Image>("RecapImage").Source,Path.Combine(dest,i==29?"recap.png":"month.png"));
            var img=new RenderTargetBitmap(width,704,96,96,PixelFormats.Pbgra32);
            img.Render(root);
            using var f=File.Create(Path.Combine(dest,"window"+i+".png"));
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));png.Save(f);
        }
        app.Shutdown();return 0;
    }
}

