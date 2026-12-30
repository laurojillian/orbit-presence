using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace Orbit;

static partial class Tests
{
    static void CheckStudio(DesktopView v,Stats d,Options o){
        var all=Profile.Examples().Select(p=>p with{Enabled=true}).ToArray();
        var cfg=o with{Profiles=all};
        var day=new DateTime(2026,1,1,12,0,0);
        ProfileRouter router=new();
        Check(ProfileRouter.Valid(cfg)&&router.Pick(o,v,d,0,day)==null,"Legacy settings keep the default profile");
        Check(router.Pick(cfg,v,d,0,day)?.Name=="Developer"&&router.Pick(cfg,v,d,1799,day)?.Name=="Developer","Codex profile initially active");
        Check(router.Pick(cfg,v,d,1800,day)?.Name=="Statistics","Session threshold at 30 minutes");
        Check(router.Pick(cfg,v,d with{Id="second"},1801,day)?.Name=="Developer","Threshold resets for a new session");
        Check(router.Pick(cfg,v with{Mode="ChatGPT"},d,1810,day)?.Name=="Casual","ChatGPT profile");
        Check(router.Pick(cfg,v,d,1820,day.AddHours(10))?.Name=="Night Shift"&&
            router.Pick(cfg,v,d,1821,day.AddHours(17))?.Name=="Night Shift"&&
            router.Pick(cfg,v,d,1822,day.AddHours(18))?.Name=="Developer","Overnight rule and exact end");
        Check(router.Pick(cfg with{FixedProfile=0},v,d,1825,day)==null&&router.Pick(cfg with{FixedProfile=3},v,d,1826,day)?.Name=="Statistics","Pin default or named profile");
        var hidden=router.Pick(cfg with{FixedProfile=4},v,d with{Project="PRIVATE"},1830,day);
        Check(hidden?.Hide==true&&!hidden.Apply(o).Share,"Hidden project overrides manual selection");
        Check(router.Pick(cfg,v,new Stats(),1831,day)?.Hide==true,"Private rule with unavailable session fails closed");
        var pathRule=new Rule(Project:@"C:\Workspace\Notes");
        Check(pathRule.Matches(v,d with{WorkingDirectory=@"\\?\C:\workspace\notes\docs"},0,day)&&
            !pathRule.Matches(v,d with{WorkingDirectory=@"C:\Workspace\Notes2"},0,day),"Folder match includes descendants only");
        Check(!new Rule(From:"24:00",To:"01:00").Valid()&&!new Rule(From:"11:22").Valid()&&!new Rule(Minutes:-1).Valid(),"Validate rule times and durations");
        Check(!ProfileRouter.Valid(cfg with{Profiles=[all[0],all[0]]})&&!ProfileRouter.Valid(cfg with{FixedProfile=7}),"Reject duplicates and invalid profile selections");
        var masked=all[3].Apply(o with{Project=false,Model=false,Tokens=false,Totals=false,Timer=false,Art=false,Details=false});
        Check(!masked.Project&&!masked.Model&&!masked.Tokens&&!masked.Totals&&!masked.Timer&&!masked.Art&&!masked.Details,"Default privacy caps every profile");
        Check((all[3] with{Alias="Specific"}).Apply(o with{Alias="Global"}).Alias=="Global","Default alias takes priority");
        Check(Theme.Files.Distinct().Count()==189&&Simulation.Icons.Order().SequenceEqual(ActivityInfo.Icons.Order()),"Nine packs cover every activity");
        var t=new Theme("neon").SetSymbol("working","thinking");
        Check(t.Valid()&&t.Asset("working")=="neon-thinking"&&t.Asset("chat")=="neon-chat"&&t.SetSymbol("working",null).Asset("working")=="neon-working","Per-status symbols use the active pack");
        Check(!new Theme("missing").Valid()&&!t.SetSymbol("editing","../other").Valid(),"Reject unknown artwork");
        var snap=Presence.Build(v,d with{Hook="working",LastHook=DateTime.UtcNow},o,1,0);
        string? Url(Options options)=>Presence.Payload(snap,options)["assets"]?["large_image"]?.ToString();
        Check(Url(o with{Theme=t})==o.ActualArt+"/neon-thinking.gif"&&Url(o with{Theme=t,Animate=false})=="working"&&Url(o with{Theme=t,Art=false})==null,"Animated, static and hidden Discord assets");
        Paths.Save(cfg with{Theme=t,FixedProfile=4});
        var saved=Paths.Load();
        Check(saved.FixedProfile==4&&saved.Profiles?.Length==5&&saved.Theme.Asset("working")=="neon-thinking"&&saved.Profiles[3].Design.Layout.Cards.Length==3,"Profile settings persist with custom artwork");
        var old=new Theme("original",new(){{"thinking","neon-debugging"},{"editing","editing"},{"working","testing"}});
        Check(old.Asset("thinking")=="thinking"&&old.Asset("debugging")=="debugging","Legacy foreign GIF cannot appear in the preview or presence");
        Paths.Save(cfg with{Theme=old,Profiles=[all[3] with{Theme=new("neon",new(){{"thinking","debugging"}})}]});
        var migrated=Paths.Load();
        Check(migrated.Theme.Overrides?.Count==1&&migrated.Theme.Asset("working")=="testing"&&
            migrated.Profiles![0].Theme.Overrides==null&&migrated.Share==cfg.Share,"Legacy cleanup covers the default and named profiles");
        foreach(var pack in Theme.Packs){
            var chosen=old.WithPack(pack);
            var active=o with{Theme=chosen,Animate=true,Art=true};
            Check(Simulation.Icons.All(k=>{
                string expected=Theme.File(pack,k=="working"?"testing":k);
                return Theme.Local(active,k)==expected&&Presence.ImageKey(active,k)==o.ActualArt+"/"+expected+".gif";
            }),"Preview and Discord use the same pack for every activity · "+pack);
        }
        Check(t.WithPack("original").WithPack("solar").Asset("working")=="solar-thinking"&&
            t.SetSymbol("working","working").Overrides==null,"Changing packs keeps the symbol and choosing the default resets it");
        var tour=Simulation.Build(cfg with{Alias="SHOULD NOT APPEAR"},1,"Codex",-1);
        Check(tour.Duration==380&&tour.Scenes.Length==19&&tour.At(19.9)==0&&tour.At(20)==1&&tour.At(380)==-1,"Five-preset tour and card boundaries");
        Check(tour.Scenes.Select(x=>x.Section).Distinct().Count()==5&&tour.Scenes.All(x=>!x.Card.State.Contains("SHOULD NOT APPEAR")),"Five presets with sample data only");
        Check(Simulation.Build(all[3].Apply(o),0,"Codex",3).Duration==47,"Developer playback follows card durations");
        Check(Simulation.Build(o,0,"ChatGPT",-1).Scenes.Length==2&&Simulation.Build(masked,0,"Codex",-1).Scenes.Length==1,"Simulation respects app and privacy filters");
        var demo=new Broadcast(tour,0,1);
        Check(demo.Frame(121)!.Current==tour.Scenes[6].Card&&demo.Frame(380)==null&&demo.Frame(-1)==null,"Broadcast frame selection and automatic end");
        var agent=new Agent(o with{Share=false});
        agent.BeginDemo(tour);
        Check(agent.Demo==null,"Sharing disabled blocks broadcast");
        agent.Options=o;agent.Paused=true;agent.BeginDemo(tour);
        Check(agent.Demo==null,"Paused assistant blocks broadcast");
        agent.Paused=false;agent.BeginDemo(tour);
        Check(agent.Demo!=null,"Explicit demo can start without changing layout");
        agent.EndDemo();Check(agent.Demo==null,"Demo cancellation");
        agent.Options=o with{Share=false};agent.Live=snap;
        var shell=new Shell(agent,true);
        void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void ButtonByName(string key)=>Click(shell.Get<Button>(key));
        void SelectProfile(int i)=>Click((Button)shell.Get<StackPanel>("ProfileRows").Children[i]);
        ButtonByName("Nav7");shell.SelectScene("thinking");shell.SetSymbol("testing");
        var customList=shell.Get<WrapPanel>("CustomList");
        Check(customList.Children.Count==1&&shell.Get<Button>("ArtScene").Content.ToString()!.Contains("Custom")&&
            shell.Get<TextBlock>("CurrentFile").Text=="testing.gif","Custom activity is marked in the menu and summary");
        Click((Button)shell.Get<UniformGrid>("PackGrid").Children[1]);
        Check(shell.Get<TextBlock>("CurrentFile").Text=="neon-testing.gif","Changing packs refreshes the assigned artwork");
        shell.SelectScene("editing");shell.SetSymbol("searching");
        Click((Button)customList.Children[1]);
        Check(shell.Get<TextBlock>("CurrentFile").Text=="neon-testing.gif","Custom symbol shortcut opens the correct status");
        ButtonByName("ClearOverride");
        Check(customList.Children.Count==1&&shell.Get<TextBlock>("CurrentFile").Text=="neon-thinking.gif"&&
            !shell.Get<Button>("ClearOverride").IsEnabled,"Reset one symbol without clearing other assignments");
        ButtonByName("ClearOverrides");Click((Button)shell.Get<UniformGrid>("PackGrid").Children[0]);
        Check(customList.Children.Count==0&&shell.Get<TextBlock>("CurrentFile").Text=="thinking.gif","Reset all restores the pack defaults");
        ButtonByName("Nav6");SelectProfile(4);shell.Get<CheckBox>("RuleOn").IsChecked=true;
        ButtonByName("ProfilePacks");
        Click((Button)shell.Get<UniformGrid>("PackGrid").Children[4]);
        ButtonByName("Nav5");shell.Get<TextBox>("LineA").Text="Custom {activity}";
        ButtonByName("Nav6");SelectProfile(0);ButtonByName("ProfileCards");
        Check(shell.Get<TextBox>("LineA").Text=="{activity}"&&agent.Options.Profiles==null,"Switching drafts preserves the default");
        ButtonByName("Nav6");SelectProfile(4);ButtonByName("Save");
        var dev=agent.Options.Profiles![3];
        Check(dev.Enabled&&dev.Theme.Pack=="cosmic"&&dev.Design.Layout.Cards[0].Details=="Custom {activity}"&&agent.Options.Theme.Pack=="original","Apply per-profile cards and artwork");
        ButtonByName("ProfilePreview");shell.Render();
        Check(shell.Get<StackPanel>("SimRows").Children.Count==3&&shell.Get<TextBlock>("SimFirst").Text.StartsWith("Custom")&&!shell.Get<Button>("Broadcast").IsEnabled,"Local preview of a custom profile");
        ButtonByName("SimNext");shell.Render();
        Check(shell.Get<TextBlock>("SimCounter").Text=="2 / 3","Simulator next card");
        ButtonByName("SimPrev");ButtonByName("SimPlay");shell.Render();
        Check(shell.Get<TextBlock>("SimCounter").Text=="1 / 3"&&shell.Get<Button>("SimPlay").Content.ToString()=="Play","Simulator pause and previous");
        ButtonByName("Nav6");ButtonByName("AddProfile");shell.Get<TextBox>("RuleName").Text="Developer";ButtonByName("Save");
        Check(agent.Options.Profiles.Length==5,"Invalid profile does not overwrite settings");
        shell.Get<TextBox>("RuleName").Text="New profile";ButtonByName("UpProfile");ButtonByName("Save");
        Check(agent.Options.Profiles[4].Name=="New profile","Add and reorder a profile");
        ButtonByName("DropProfile");ButtonByName("Save");
        Check(agent.Options.Profiles.Length==5,"Remove a profile");
        shell.Cleanup();
    }
}
