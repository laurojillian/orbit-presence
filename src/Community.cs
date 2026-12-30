using System.Windows;
using System.Windows.Controls;

namespace Orbit;
sealed record Pick(string Name,string About,string Access,DesignFile File);
static class Community{
    static Template Work()=>new("Activity","{activity}","{app} desktop");
    static DesignFile Pack(int seconds,params Template[] cards)=>new(1,new Layout(cards),true,seconds);
    public static readonly Pick[] Picks=[
        new("Quiet focus","A simple activity and session clock for shared screens.","Activity and elapsed time",Pack(25,
            Work(),new("Focus","Focus session","{app} · {elapsed}"))),
        new("Build log","Follow a coding session from the first edit to the current token count.","Model, reasoning and session tokens",Pack(16,
            new("Working","{activity}","{model} · {reasoning}"),
            new("Session","Codex · Session","{session_tokens} tokens · {elapsed}","Codex"),
            new("Breakdown","Codex · Usage","{input_tokens} in · {output_tokens} out","Codex"))),
        new("Weekly pulse","Rotate through activity, locally measured time and Codex history.","Local time and history, including private session totals",Pack(20,
            Work(),new("Focus time","{app} · Time","{today_time} today · {weekly_time} this week"),
            Layout.HistoryCard())),
        new("Record book","Combine current activity with account records from Work + Codex.","Official profile permission, totals and tokens",Pack(18,
            [Work(),..Layout.OfficialCards()]))
    ];
    public static Scene[] Samples(Pick pick)=>Simulation.Build(new Options{Layout=pick.File.Layout,Interval=pick.File.Interval},0,"Codex",-1).Scenes;
}
sealed partial class Shell{
    int pickIndex,exampleIndex;
    void InitCommunity(){
        Bind("BrowsePicks",()=>{SelectPick(0);Get<StackPanel>("Picks").Visibility=Visibility.Visible;});
        Bind("ClosePicks",HidePicks);
        Bind("NextExample",()=>{exampleIndex++;ShowExample();});
        Bind("UsePick",()=>{var p=Community.Picks[pickIndex];ReplaceDesign(p.File,"Load "+p.Name+"?");});
        Bind("SavePick",()=>{
            if(dry)return;
            var p=Community.Picks[pickIndex];
            var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Orbit layout (*.json)|*.json",FileName="Orbit-"+p.Name.Replace(' ','-')+".json"};
            if(dialog.ShowDialog(Window)==true)File.WriteAllText(dialog.FileName,p.File.Encode());
        });
        var row=Get<WrapPanel>("PickButtons");
        foreach(var p in Community.Picks){
            int index=row.Children.Count;
            var button=new Button{Content=p.Name,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,0,6,6),FontSize=13};
            button.Click+=(_,_)=>SelectPick(index);
            row.Children.Add(button);
        }
    }
    void HidePicks()=>Get<StackPanel>("Picks").Visibility=Visibility.Collapsed;
    void SelectPick(int index){
        pickIndex=index;exampleIndex=0;
        var p=Community.Picks[index];
        int i=0;
        foreach(Button b in Get<WrapPanel>("PickButtons").Children){
            bool active=i++==index;
            b.Background=Color(active?"#203940":"#243049");b.Foreground=Color(active?"#60E2C2":"#C3D0E3");
        }
        Set("PickAbout",p.About);
        Set("PickAccess",p.Access+"  ·  "+p.File.Interval+"s per card");
        ShowExample();
    }
    void ShowExample(){
        var examples=Community.Samples(Community.Picks[pickIndex]);
        exampleIndex%=examples.Length;
        var c=examples[exampleIndex].Card;
        Set("PickLineA",c.Details);Set("PickLineB",c.State);
        B("NextExample").Content=$"{exampleIndex+1} / {examples.Length}   ›";
    }
}
