using System.Windows;
using System.Windows.Controls;

namespace Orbit;
sealed partial class Shell
{
    readonly string[] plans=["Current cards","All presets",..Layout.Presets,"Smart highlights"];
    readonly int[] speeds=[1,2,5,10];
    int plan,action=-1,speed,highlight=-1,trialPack=-1;
    string simApp="Codex";
    Simulation? preview;
    bool playing=true,wasLive;
    double position;
    long simTick;
    void InitSimulator(){
        Bind("SimPlan",()=>Choose("SimPlan",plans,plan,i=>{plan=i;RestartSimulator();}));
        Bind("SimApp",()=>Choose("SimApp",["Codex","ChatGPT"],simApp=="Codex"?0:1,i=>{
            simApp=i==0?"Codex":"ChatGPT";action=-1;RestartSimulator();
        }));
        Bind("SimAction",()=>{
            string[] icons=simApp=="Codex"?Simulation.Icons.Where(k=>k!="chat").ToArray():["chat","working","idle"];
            Choose("SimAction",["Auto activity",..icons.Select(Caption)],action<0?0:Array.IndexOf(icons,Simulation.Icons[action])+1,
                i=>{action=i==0?-1:Array.IndexOf(Simulation.Icons,icons[i-1]);RestartSimulator();});
        });
        Bind("SimPack",()=>Choose("SimPack",["Profile artwork",..Theme.Names],trialPack+1,i=>TryPack(i-1)));
        Bind("SimSpeed",()=>Choose("SimSpeed",speeds.Select(k=>k+"× speed").ToArray(),speed,i=>{
            speed=i;simTick=Environment.TickCount64;SpeedText();
        }));
        Bind("SimPlay",()=>{playing=!playing;simTick=Environment.TickCount64;});
        Bind("SimNext",()=>Jump(highlight+1));Bind("SimPrev",()=>Jump(highlight-1));
        Bind("Broadcast",ToggleDemo);
    }
    void SpeedText()=>B("SimSpeed").Content=speeds[speed]+"×  ▾";
    void Jump(int i){
        if(agent.Demo!=null||preview==null||preview.Scenes.Length==0)return;
        position=preview.Start((i+preview.Scenes.Length)%preview.Scenes.Length);simTick=Environment.TickCount64;
        RenderSimulator();
    }
    void TryPack(int index){
        trialPack=index;
        double before=position;
        RestartSimulator();
        if(preview!=null&&before<preview.Duration)position=before;
        RenderSimulator();
    }
    void RestartSimulator(){
        var opts=ReadOptions();
        if(trialPack>=0)opts=opts with{Theme=new(Theme.Packs[trialPack])};
        B("SimPack").Content=(trialPack<0?"Profile artwork":Theme.Names[trialPack])+"  ▾";
        preview=Simulation.Build(opts,plan,simApp,action);position=0;highlight=-1;simTick=Environment.TickCount64;
        B("SimPlan").Content=plans[plan]+"  ▾";B("SimApp").Content=simApp+"  ▾";
        B("SimAction").Content=(action<0?"Auto activity":Caption(Simulation.Icons[action]))+"  ▾";SpeedText();
        var rows=Get<StackPanel>("SimRows");rows.Children.Clear();
        for(int i=0;i<preview.Scenes.Length;i++){
            int index=i;
            var scene=preview.Scenes[i];
            var row=new DockPanel();
            var seconds=new TextBlock{Text=scene.Seconds+"s",Foreground=Color("#A8BDCF"),FontSize=11,Margin=new Thickness(5,0,0,0)};
            DockPanel.SetDock(seconds,Dock.Right);row.Children.Add(seconds);
            row.Children.Add(new TextBlock{Text=scene.Name,FontSize=13,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis});
            var button=new Button{Content=row,ToolTip=scene.Section+" · "+scene.Name,Margin=new Thickness(0,2,0,2),
                Padding=new Thickness(9,9,9,9),HorizontalContentAlignment=HorizontalAlignment.Stretch};
            button.Click+=(_,_)=>Jump(index);rows.Children.Add(button);
        }
        RenderSimulator();
    }
    void ToggleDemo(){
        if(agent.Demo!=null){StopDemo();return;}
        if(!CanDemo()||dry||preview==null)return;
        if(!Dialog.Ask(Window,"Run a live Discord demo?",
            $"Your Discord profile will show {preview.Scenes.Length} cards for {Duration(preview.Duration)} at 1× speed. This shares sample data, the chosen artwork and any literal text in your cards. Review the playlist first. Leaving this page stops the demo and restores normal activity.","Start demo"))return;
        if(!CanDemo())return;
        agent.BeginDemo(preview);
        if(agent.Demo!=null){wasLive=true;position=0;highlight=-1;RenderSimulator();}
    }
    void StopDemo(){
        agent.EndDemo();
        wasLive=false;simTick=Environment.TickCount64;
        if(Page==8&&preview!=null)RenderSimulator();
    }
    bool CanDemo()=>!agent.Paused&&Saved.Share&&Paths.Release.Configured&&agent.Link=="Connected to Discord"
        &&agent.Live is {Reason:""}&&preview is {Scenes.Length:>0,Settings.Share:true,Settings.UrlOK:true}
        &&preview.Settings.ArtUrl==Saved.ArtUrl&&(simApp=="Codex"?Saved.Code:Saved.Chat);
    void RenderSimulator(){
        if(preview==null)return;
        var demo=agent.Demo;bool live=demo!=null;
        if(wasLive&&!live){wasLive=false;position=0;simTick=Environment.TickCount64;Message("Demo ended. Normal activity controls are active.");}
        long now=Environment.TickCount64;
        bool empty=preview.Scenes.Length==0;
        if(live)position=Math.Min(demo!.Elapsed,preview.Duration-.001);
        else if(playing&&!empty)position=(position+Math.Max(0,now-simTick)*speeds[speed]/1000d)%preview.Duration;
        simTick=now;
        if(!live&&!empty&&position>=preview.Duration)position=0;
        var rows=Get<StackPanel>("SimRows");
        B("EditingProfile").IsEnabled=!live;
        rows.IsEnabled=!live;
        Get<WrapPanel>("SimChoices").IsEnabled=!live;
        Get<StackPanel>("Transport").IsEnabled=!live&&!empty;
        B("SimPlay").Content=playing?"Pause":"Play";
        B("SimSpeed").Content=live?"1×":speeds[speed]+"×  ▾";
        B("Broadcast").IsEnabled=live||CanDemo();
        B("Broadcast").Content=live?"Stop demo":"Run live Discord demo";
        if(B("Broadcast").Tag is not bool previous||previous!=live){B("Broadcast").Tag=live;B("Broadcast").Background=live?Color("#763243"):Color("#243049");}
        Set("SimMode",live?"LIVE ON DISCORD":"LOCAL PREVIEW");
        Set("DemoTitle",live?"Live demo in progress":empty?"No matching cards":"Discord demo  ·  "+Duration(preview.Duration)+" at 1×");
        Set("DemoInfo",live?"Stop or leave this page to restore normal activity.":empty?"Check the app, card fields and enabled cards.":
            CanDemo()?"Sample data and card text. Confirm before sharing.":"Requires an active, connected and visible profile with sharing on.");
        var img=Get<Image>("SimImage");
        var opts=preview.Settings;
        img.Visibility=ShowIf(!empty&&opts.Art);
        if(empty){
            foreach(var id in new[]{"SimCounter","SimFirst","SimSecond","SimTime","SimNow","SimLeft"})Set(id,"");
            Set("SimTitle","Nothing to preview");Get<Border>("SimProgress").Width=0;return;
        }
        int index=preview.At(position);
        if(index<0)index=0;
        var scene=preview.Scenes[index];
        if(highlight!=index){
            highlight=index;
            for(int i=0;i<rows.Children.Count;i++){
                var button=(Button)rows.Children[i];
                button.Background=Color(i==index?"#203F44":"#1B2639");button.Foreground=Color(i==index?"#72E3CD":"#E3EBF7");
                if(i==index&&rows.Parent is ScrollViewer scroll){
                    if(i==0)scroll.ScrollToTop();
                    else if(scroll.ActualHeight>0)scroll.ScrollToVerticalOffset(Math.Max(0,i*(button.ActualHeight+4)-scroll.ActualHeight/2));
                }
            }
        }
        Set("SimCounter",$"{index+1} / {preview.Scenes.Length}");
        Set("SimNow",scene.Section+" · "+scene.Name);
        Set("SimTitle",Paths.Release.ApplicationName);Set("SimFirst",scene.Card.Details);Set("SimSecond",scene.Card.State);
        Set("SimTime",opts.Timer?Duration(845+(long)position)+" elapsed":"");
        double passed=position-preview.Start(index);
        Set("SimLeft",Math.Ceiling(scene.Seconds-passed)+"s");
        var bar=Get<Border>("SimProgress");bar.Width=((Grid)bar.Parent).ActualWidth*Math.Clamp(passed/scene.Seconds,0,1);
        if(opts.Art)Display(Theme.Local(opts,scene.Card.Icon),img,opts.Animate);
    }
}

