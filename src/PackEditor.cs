using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Orbit;
sealed partial class Shell
{
    string scene="editing";
    readonly List<Button> tiles=[];
    readonly List<Image> thumbs=[];
    readonly List<TextBlock> ticks=[];
    readonly Dictionary<string,long> used=new();
    static string ThemeName(string pack)=>Theme.Names[Array.IndexOf(Theme.Packs,pack)];
    static string Caption(string icon)=>icon switch{"codex"=>"Codex","chat"=>"ChatGPT",_=>Simulation.Label(icon)};
    string SceneLabel(string key)=>Caption(key)+(theme.Symbol(key)==key?"":"   ·   Custom");
    internal void SelectScene(string key){scene=key;RefreshPacks();}
    internal void SetSymbol(string? icon){theme=theme.SetSymbol(scene,icon);RefreshPacks();}
    void InitPacks(){
        var colors=new[]{"#163837","#282047","#432B19","#292E37","#302151","#193238","#3D1C1D","#361529","#231938"};
        string[] descriptions=["Twin orbits","Electric arcs","Sun rays","Silver dial","Spiral stars","Single orbit","Stellar flare","Neon circuit","Accretion disk"];
        for(int i=0;i<Theme.Packs.Length;i++){
            int k=i;
            var grid=new Grid();
            var content=new StackPanel();
            var img=new Image{Width=68,Height=68,HorizontalAlignment=HorizontalAlignment.Center};
            img.Clip=new RectangleGeometry(new Rect(0,0,68,68),17,17);
            thumbs.Add(img);content.Children.Add(img);
            content.Children.Add(new TextBlock{Text=Theme.Names[i],HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,6,0,1),FontWeight=FontWeights.SemiBold});
            content.Children.Add(new TextBlock{Text=descriptions[i],HorizontalAlignment=HorizontalAlignment.Center,FontSize=12,Foreground=Color("#B4C3D7"),FontWeight=FontWeights.Normal});
            grid.Children.Add(content);
            var tick=new TextBlock{Text="✓",Foreground=Color("#66F1D2"),FontSize=18,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top};
            ticks.Add(tick);grid.Children.Add(tick);
            var button=new Button{Content=grid,Background=Color(colors[i]),Padding=new Thickness(11,10,11,11),Margin=new Thickness(5),HorizontalContentAlignment=HorizontalAlignment.Stretch};
            button.Click+=(_,_)=>{theme=theme.WithPack(Theme.Packs[k]);RefreshPacks();};
            tiles.Add(button);Get<UniformGrid>("PackGrid").Children.Add(button);
        }
        Bind("ArtScene",()=>Choose("ArtScene",Simulation.Icons.Select(SceneLabel).ToArray(),Array.IndexOf(Simulation.Icons,scene),
            i=>SelectScene(Simulation.Icons[i])));
        Bind("OverrideIcon",()=>Choose("OverrideIcon",Simulation.Icons.Select(k=>Caption(k)+(scene==k?"   ·   Default":"")).ToArray(),
            Array.IndexOf(Simulation.Icons,theme.Symbol(scene)),i=>SetSymbol(Simulation.Icons[i])));
        Bind("ClearOverride",()=>SetSymbol(null));
        Bind("ClearOverrides",()=>{theme=theme with{Overrides=null};RefreshPacks();});
    }
    void RefreshPacks(){
        lastDraft=null;
        for(int i=0;i<tiles.Count;i++){
            bool active=Theme.Packs[i]==theme.Pack;
            ticks[i].Visibility=ShowIf(active);
            tiles[i].Foreground=Color(active?"#72E3CD":"#F3F6FC");
        }
        string icon=theme.Symbol(scene);
        bool custom=scene!=icon;
        var amber=Color("#FFD085");
        var mint=Color("#60E2C2");
        B("ArtScene").Content=SceneLabel(scene)+"  ▾";
        B("ArtScene").Foreground=custom?amber:mint;
        B("OverrideIcon").Content=Caption(icon)+"  ▾";
        B("ClearOverride").IsEnabled=custom;
        Set("PackName",ThemeName(theme.Pack));
        Set("CurrentSymbol",custom?"CUSTOM SYMBOL":"PACK DEFAULT");
        Get<TextBlock>("CurrentSymbol").Foreground=custom?amber:mint;
        Set("CurrentFile",theme.Asset(scene)+".gif");
        var list=Get<WrapPanel>("CustomList");
        list.Children.Clear();
        foreach(string status in Simulation.Icons.Where(k=>theme.Symbol(k)!=k)){
            var link=new Button{Content=Caption(status)+"  →  "+Caption(theme.Symbol(status)),FontSize=12,
                Foreground=amber,Background=Color("#382F29"),Padding=new Thickness(10,6,10,6),
                Margin=new Thickness(0,6,6,0),ToolTip="Edit this symbol"};
            link.Click+=(_,_)=>SelectScene(status);
            list.Children.Add(link);
        }
        int count=list.Children.Count;
        B("ClearOverrides").Visibility=ShowIf(count>0);
        Set("OverrideTitle",count==0?"All statuses use their default symbols":count==1?"1 custom symbol":count+" custom symbols");
        Get<TextBlock>("OverrideTitle").Foreground=count>0?amber:mint;
        var opts=ReadOptions();
        Set("PackNote",!opts.Art||!opts.Animate?"Enable artwork and animations in Appearance to use these packs on Discord.":
            opts.ArtUrl!=""?"Your custom server must host the selected GIF filenames.":"All symbols follow the selected pack. Click Save to apply.");
    }
    void Display(string key,Image target,bool animate){
        if(!images.TryGetValue(key,out var frames)){
            if(images.Count>=12){var oldest=used.MinBy(k=>k.Value).Key;images.Remove(oldest);used.Remove(oldest);}
            using var file=Paths.Resource("Assets."+key+".gif");
            var decoder=new System.Windows.Media.Imaging.GifBitmapDecoder(file,System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            images[key]=frames=decoder.Frames.ToArray();
        }
        used[key]=Stopwatch.GetTimestamp();
        target.Source=frames[animate?(int)(Environment.TickCount64/80%frames.Length):0];
    }
    void RenderPacks(){
        for(int i=0;i<thumbs.Count;i++)Display(Theme.File(Theme.Packs[i],theme.Symbol(scene)),thumbs[i],true);
        Display(theme.Asset(scene),Get<Image>("CustomImage"),true);
    }
}

