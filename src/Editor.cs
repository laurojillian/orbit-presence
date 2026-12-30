using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;

namespace Orbit;

sealed partial class Shell
{
    readonly List<Template> edits=[];
    int selected,sample;
    bool binding;
    string line="LineA";
    int Value(string name)=>(int)Get<Slider>(name).Value;
    Layout Draft()=>new(edits.ToArray(),On("Smart"),Value("IdleMinutes"),Value("HideMinutes"),Value("LeadSeconds"));
    DesignFile Design()=>new(1,Draft(),On("Rotate"),Value("Interval"));
    void InitEditor(){
        Bind("CardsTab",()=>Tab(false));Bind("RotationTab",()=>Tab(true));Tab(false);
        void Flip(string name){
            var box=Get<WrapPanel>(name);
            box.Visibility=box.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
        }
        Bind("AddStats",AppendOfficialCards);
        Bind("AddHistory",()=>{
            if(edits.Count>=16||HasHistoryCard())return;
            edits.Add(Layout.HistoryCard());SelectCard(edits.Count-1);ProfileTiming();
            Message("Token card added to the draft. Save to apply.");
        });
        Bind("OfficialFields",()=>{
            var fields=ProfileNumbers.Tips.ToArray();
            Choose("OfficialFields",fields.Select(p=>p.Value).ToArray(),-1,i=>InsertField(fields[i].Key));
        });
        Bind("Presets",()=>{HidePicks();Flip("PresetList");});
        var browse=new Button{Name="BrowsePicks",Content="Community  ›",Foreground=Color("#60E2C2"),Margin=new Thickness(0,0,6,5),Padding=new Thickness(10,6,10,6),FontSize=12};
        Window.RegisterName("BrowsePicks",browse);
        Get<WrapPanel>("PresetList").Children.Add(browse);
        InitCommunity();
        Bind("Insert",()=>Flip("FieldButtons"));
        Bind("Import",ImportLayout);Bind("Export",ExportLayout);
        Bind("Revert",()=>ReplaceDesign(initial[profiles[editProfile]],"Restore saved layout?"));
        Bind("Sample",()=>{sample=(sample+1)%3;RenderDraft(agent.Live);});
        Bind("Scope",()=>{
            var c=edits[selected];
            edits[selected]=c with{Scope=Layout.Scopes[(Array.IndexOf(Layout.Scopes,c.Scope)+1)%3]};
            ScopeLabel();Rows();
        });
        Bind("AddCard",()=>{
            if(edits.Count==16)return;
            edits.Add(new("New card","{activity}","{model} · {elapsed}"));
            SelectCard(edits.Count-1);Input("CardName").Focus();Input("CardName").SelectAll();
        });
        Bind("DeleteCard",()=>{if(edits.Count>1){edits.RemoveAt(selected);SelectCard(Math.Min(selected,edits.Count-1));}});
        Bind("MoveUp",()=>MoveCard(selected,selected-1));Bind("MoveDown",()=>MoveCard(selected,selected+1));
        foreach(string name in new[]{"CardName","LineA","LineB"}){
            Input(name).TextChanged+=(_,_)=>Edit(name=="CardName");
            if(name!="CardName")Input(name).GotKeyboardFocus+=(_,_)=>{line=name;TargetLabel();};
        }
        C("CardOn").Checked+=(_,_)=>Edit(true);C("CardOn").Unchecked+=(_,_)=>Edit(true);
        Get<Slider>("CardLength").ValueChanged+=(_,_)=>Edit(true);
        C("Smart").Checked+=(_,_)=>Timing();C("Smart").Unchecked+=(_,_)=>Timing();
        foreach(var name in new[]{"LeadSeconds","IdleMinutes","HideMinutes"})
            Get<Slider>(name).ValueChanged+=(_,_)=>Timing();
        void Chip(string panel,string label,Action action){
            var chip=new Button{Content=label,Margin=new Thickness(0,0,5,5),Padding=new Thickness(9,6,9,6),FontSize=12};
            chip.Click+=(_,_)=>action();Get<WrapPanel>(panel).Children.Add(chip);
        }
        foreach(string name in Layout.Presets)Chip("PresetList",name,()=>{
            ReplaceDesign(new(1,Layout.Preset(Array.IndexOf(Layout.Presets,name)),true,15),"Load "+name+"?");
        });
        foreach(string key in Fields.Keys.Where(k=>!ProfileNumbers.Tips.ContainsKey(k)))
            Chip("FieldButtons","{"+key+"}",()=>InsertField(key));
    }
    void InsertField(string key){
        var box=Input(line);var pos=box.SelectionStart;
        if(box.Text.Length-box.SelectionLength+key.Length+2>box.MaxLength){Message("This line is full.");return;}
        box.SelectedText="{"+key+"}";box.Focus();box.Select(pos+key.Length+2,0);
    }
    Template[] MissingOfficial()=>Layout.OfficialCards().Where(c=>!edits.Any(e=>e.Details==c.Details&&e.State==c.State)).ToArray();
    void AppendOfficialCards(){
        var add=MissingOfficial();
        if(add.Length==0||edits.Count+add.Length>16)return;
        int first=edits.Count;
        edits.AddRange(add);SelectCard(first);
        Message("Cards added to the draft. Review sharing before saving.");
    }
    bool HasHistoryCard()=>edits.Any(c=>c.Details==Layout.HistoryCard().Details&&c.State==Layout.HistoryCard().State);
    void ProfileTiming(){
        bool added=HasHistoryCard();
        B("AddHistory").IsEnabled=!added&&edits.Count<16;
        B("AddHistory").Content=added?"Card added":edits.Count>=16?"No free slots":"+ Add token card";
        Set("HistoryCardInfo","Shows today's, weekly and monthly tokens from this PC, including earlier and private sessions. Requires token counts and totals.");
        RefreshHighlightLabels();
        var add=MissingOfficial();
        B("AddStats").IsEnabled=add.Length>0&&edits.Count+add.Length<=16;
        string status=add.Length==0?"Profile cards added":edits.Count+add.Length>16?"Free up card slots":$"Adds {add.Length} Codex card"+(add.Length==1?"":"s");
        if(!On("ProfileStats"))status+="  ·  Sharing off";
        else if(!On("Code")||!On("Totals"))status+="  ·  Check detection and totals";
        else if(!On("Rotate"))status+="  ·  Rotation off";
        else if(!On("Tokens"))status+="  ·  Tokens hidden";
        Set("ProfileRotationInfo",status);
    }
    void Tab(bool rotation){
        HidePicks();
        Get<Grid>("CardsPane").Visibility=rotation?Visibility.Collapsed:Visibility.Visible;
        Get<StackPanel>("RotationPane").Visibility=rotation?Visibility.Visible:Visibility.Collapsed;
        foreach(var id in new[]{"CardsTab","RotationTab"}){
            bool chosen=rotation==(id=="RotationTab");
            B(id).Foreground=Color(chosen?"#60E2C2":"#ACBBD3");
            B(id).Background=Color(chosen?"#203940":"#151E2F");
        }
    }
    void Timing(){
        int idle=Value("IdleMinutes"),hide=Value("HideMinutes");
        Set("LeadSecondsLabel",Value("LeadSeconds")+" sec");
        Set("IdleMinutesLabel",idle==0?"Immediately":idle+" min");
        Set("HideMinutesLabel",hide==0?"Never":hide+" min");
        var pane=Get<StackPanel>("Timing");
        pane.IsEnabled=On("Smart");pane.Opacity=pane.IsEnabled?1:0.5;
    }
    void LoadEditor(Layout layout){
        HidePicks();
        edits.Clear();edits.AddRange(layout.Cards);
        C("Smart").IsChecked=layout.Smart;
        Get<Slider>("LeadSeconds").Value=layout.LeadSeconds;
        Get<Slider>("IdleMinutes").Value=layout.IdleMinutes;
        Get<Slider>("HideMinutes").Value=layout.HideMinutes;
        Set("Seconds",Value("Interval")+" sec");
        Timing();SelectCard(Math.Min(selected,edits.Count-1));
    }
    void TargetLabel()=>Set("InsertTarget",line=="LineA"?"Into first line":"Into second line");
    void ScopeLabel()=>B("Scope").Content=(edits[selected].Scope=="Both"?"Both apps":edits[selected].Scope)+"  ↻";
    void SelectCard(int index){
        binding=true;
        selected=index;var c=edits[index];
        Input("CardName").Text=c.Name;Input("LineA").Text=c.Details;Input("LineB").Text=c.State;
        C("CardOn").IsChecked=c.Enabled;
        Get<Slider>("CardLength").Value=c.Seconds==0?11:c.Seconds;
        line="LineA";ScopeLabel();TargetLabel();binding=false;Rows();
    }
    void Edit(bool redraw){
        if(binding||edits.Count==0)return;
        var sec=Value("CardLength");
        edits[selected]=new(Input("CardName").Text,Input("LineA").Text,Input("LineB").Text,
            edits[selected].Scope,sec==11?0:sec,On("CardOn"));
        if(redraw)Rows();
    }
    void MoveCard(int from,int to){
        if(from==to||to<0||to>=edits.Count)return;
        var item=edits[from];edits.RemoveAt(from);edits.Insert(to,item);SelectCard(to);
    }
    int dragIndex=-1;
    void Rows(){
        var rows=Get<StackPanel>("CardRows");rows.Children.Clear();
        B("MoveUp").IsEnabled=selected>0;B("MoveDown").IsEnabled=selected<edits.Count-1;
        B("AddCard").IsEnabled=edits.Count<16;B("DeleteCard").IsEnabled=edits.Count>1;
        Set("CardCount","CARDS  /  "+edits.Count);
        int sec=edits[selected].Seconds;
        Set("CardTime",sec>0?sec+" sec":"Default");
        for(int i=0;i<edits.Count;i++){
            int index=i;var c=edits[i];bool pick=i==selected;
            var row=new DockPanel();
            void Label(string text,Dock side,string color,int size){
                var label=new TextBlock{Text=text,Foreground=Color(color),FontSize=size,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis};
                DockPanel.SetDock(label,side);row.Children.Add(label);
            }
            Label("⠿  ",Dock.Left,pick?"#60E2C2":"#7287A2",13);
            Label(!c.Enabled?"  Off":c.Seconds==0?"":"  "+c.Seconds+"s",Dock.Right,"#A0B2CB",11);
            Label(c.Name,Dock.Left,pick?"#72E3CD":"#DCE5F5",13);
            var b=new Button{Content=row,Padding=new Thickness(8,10,8,10),Background=Color(pick?"#203F44":"#1B2639"),
                Opacity=c.Enabled||pick?1:0.6,HorizontalContentAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(0,2,0,2),
                ToolTip=c.Name+" · "+c.Scope,AllowDrop=true};
            b.Click+=(_,_)=>SelectCard(index);
            Point? down=null;
            b.PreviewMouseLeftButtonDown+=(_,e)=>down=e.GetPosition(b);
            b.PreviewMouseLeftButtonUp+=(_,_)=>down=null;
            b.PreviewMouseMove+=(_,e)=>{
                if(!b.IsMouseCaptured||down==null||e.LeftButton!=MouseButtonState.Pressed||(e.GetPosition(b)-down.Value).Length<7)return;
                down=null;b.ReleaseMouseCapture();dragIndex=index;
                try{DragDrop.DoDragDrop(b,new DataObject("Orbit.Card",index),DragDropEffects.Move);}
                finally{dragIndex=-1;}
            };
            b.DragOver+=(_,e)=>{e.Effects=dragIndex<0?DragDropEffects.None:DragDropEffects.Move;e.Handled=true;};
            b.Drop+=(_,e)=>{if(dragIndex>=0){MoveCard(dragIndex,index);e.Handled=true;}};
            rows.Children.Add(b);
            if(pick)b.Loaded+=(_,_)=>b.BringIntoView();
        }
    }
    void ReplaceDesign(DesignFile file,string title){
        if(!dry&&!Dialog.Ask(Window,title,"This replaces the cards and rotation in your draft. Review both lines before saving. Your sharing settings stay the same.","Load draft"))return;
        C("Rotate").IsChecked=file.Rotate;Get<Slider>("Interval").Value=file.Interval;
        selected=0;LoadEditor(file.Layout);Tab(false);
        Get<WrapPanel>("PresetList").Visibility=Visibility.Collapsed;
        Message("Draft loaded. Review the text before saving.");
    }
    void ImportLayout(){
        var dialog=new OpenFileDialog{Filter="Orbit layout (*.json)|*.json"};
        if(dialog.ShowDialog(Window)!=true)return;
        DesignFile file;
        try{
            if(new FileInfo(dialog.FileName).Length>65536)throw new InvalidDataException();
            file=DesignFile.Decode(File.ReadAllText(dialog.FileName));
        }catch(Exception e)when(e is JsonException or InvalidDataException or IOException or UnauthorizedAccessException){
            Message("Cannot read this layout. Choose a valid Orbit JSON file.");return;
        }
        ReplaceDesign(file,"Import layout?");
    }
    void ExportLayout(){
        var file=Design();
        if(file.Layout.Error() is string error){Message(error);return;}
        var dialog=new SaveFileDialog{Filter="Orbit layout (*.json)|*.json",FileName="Orbit-layout.json"};
        if(dialog.ShowDialog(Window)==true){File.WriteAllText(dialog.FileName,file.Encode());Message("Layout exported with your custom text.");}
    }
    (Template,int,Snapshot?,bool,long)? lastDraft;
    string draftIcon="idle";
    void RenderDraft(Snapshot? live){
        if(edits.Count==0)return;
        if(Get<Grid>("CardsPane").Visibility!=Visibility.Visible){
            agent.Feed.Request(true,false);agent.UsageHistory.Request(true,null);ProfileTiming();return;
        }
        var c=edits[selected];
        var key=(c,sample,live,agent.Paused,DateTime.UtcNow.Ticks/TimeSpan.TicksPerSecond);
        if(lastDraft==key){
            Artwork(draftIcon,"DraftIcon",On("Art"),On("Animate"));return;
        }
        lastDraft=key;
        var o=ReadOptions();
        if(sample!=2)o=o with{ProfileStats=true};
        bool code=sample==0;
        var view=new DesktopView(true,true,code?"Codex":"ChatGPT","GPT-6","High",true,false,true);
        var stats=new Stats(127,3245000,8,4,"example","Orbit","","",48350,new(48350,41000,15000,7350),true,"edit",DateTime.UtcNow,4260,15600,78500,Period:new(340000,1540000,4200,16000,7,"GPT-6",4200),Official:ProfileNumbers.Sample,HistoryUsage:CodexPeriods.Sample);
        long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds(),start=now-845;
        bool unavailable=sample==2&&(live==null||live.Reason!=""||agent.Paused||live.Desktop.Private);
        if(sample==2&&!unavailable){
            view=live!.Desktop;stats=live.Data;start=live.Start;
            unavailable=PrivacyDraft().Resolve(view,stats,o,agent.StreamDetected,out var safe)!=""||editProfile>0&&On("RuleHide");
            o=safe;
        }
        c=Fields.ResolveAllTime(c,o);
        bool autoLifetime=c!=edits[selected]&&Fields.UsesProfile(c);
        bool wants=sample==2&&!unavailable&&Fields.UsesProfile(c)&&DisabledReason()==""&&o.ProfileStats&&o.Code&&o.Totals;
        var state=agent.Feed.Request(true,wants&&!dry&&Window.IsVisible);
        bool wantsLocal=sample==2&&!unavailable&&Fields.UsesHistory(c)&&DisabledReason()==""&&view.Mode=="Codex"&&o.Code&&o.Tokens&&o.Totals;
        var report=agent.History.Current;
        var local=agent.UsageHistory.Request(true,wantsLocal&&!dry&&Window.IsVisible&&Window.WindowState!=WindowState.Minimized?
            Fields.NeedsAll(c)?HistoryRange.Full(report.Today,report.ZoneName):HistoryRange.Live(report.Today,report.ZoneName,c.Details.Contains("{monthly_tokens}")||c.State.Contains("{monthly_tokens}")):null);
        if(sample==2)stats=stats with{HistoryUsage=CodexPeriods.From(local,report.Today,report.ZoneName),Official=state.Data!=null&&wants?ProfileNumbers.From(state.Data,agent.History.Current.Today):null};
        var baseCard=Presence.Build(view,stats,o with{Layout=Layout.Preset(1),Rotate=false},start,0,now:now);
        var icon=baseCard.Current.Icon;
        var fields=new Fields(view,stats,o,baseCard.Current.Details,icon,now-start);
        var card=fields.Render(c);
        B("OfficialFields").ToolTip=On("ProfileStats")?"Insert an official Work + Codex field":"Enable official profile stats in Rotation for live use";

        B("Sample").Content=(sample==2?"Live":view.Mode+" sample")+"  ↻";
        Set("DraftApp",Paths.Release.ApplicationName+(!c.Enabled?"  ·  Disabled":autoLifetime?"  ·  Profile total":Fields.UsesProfile(c)&&!On("ProfileStats")&&sample!=2?"  ·  Sample only":""));
        bool invalid=!Fields.Valid(c.Details)||!Fields.Valid(c.State);
        string reason=unavailable?"No current activity":invalid?"Check your placeholders":baseCard.Reason!=""?baseCard.Reason:
            c.Scope!="Both"&&c.Scope!=view.Mode?"Card is for "+c.Scope:
            sample==2&&Fields.UsesProfile(c)&&!o.ProfileStats?"Enable profile stats in Rotation":
            wantsLocal&&local==null?"Reading Codex history…":wantsLocal&&local is {Failed:true} or {Partial:true}?"Incomplete Codex history":
            wants&&state.Loading&&state.Data==null?"Syncing profile…":card==null?"Missing text or data":"";
        string a=reason==""?card!.Details:reason;
        string b=reason==""?card!.State:invalid?"Use Insert field to choose a field.":"Check the sample and Appearance settings.";
        Set("DraftFirst",a);Set("DraftSecond",b);
        Get<TextBlock>("DraftFirst").ToolTip=a;Get<TextBlock>("DraftSecond").ToolTip=b;
        var img=Get<System.Windows.Controls.Image>("DraftIcon");
        img.Visibility=o.Art?Visibility.Visible:Visibility.Collapsed;
        draftIcon=Theme.Local(o,unavailable?"idle":icon);
        Artwork(draftIcon,"DraftIcon",o.Art,o.Animate);
    }
}
