using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Orbit;
sealed partial class Shell
{
    readonly List<Profile> profiles=[];
    readonly Dictionary<Profile,DesignFile> initial=new(ReferenceEqualityComparer.Instance);
    int editProfile,pin=-1;
    Theme theme=new();
    string scope="Both";
    static Visibility ShowIf(bool value)=>value?Visibility.Visible:Visibility.Collapsed;
    void Choose(string target,string[] choices,int current,Action<int> choose){
        var items=new StackPanel();
        var popup=new Popup{PlacementTarget=B(target),Placement=PlacementMode.Bottom,AllowsTransparency=true,StaysOpen=false,VerticalOffset=4,
            Child=new Border{Background=Color("#162030"),Padding=new Thickness(5),CornerRadius=new CornerRadius(10),BorderBrush=Color("#37465A"),
                BorderThickness=new Thickness(1),Child=new ScrollViewer{MaxHeight=342,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=items}}};
        popup.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape)popup.IsOpen=false;};
        for(int i=0;i<choices.Length;i++){
            int k=i;
            var option=new Button{Content=choices[i],MinWidth=144,HorizontalContentAlignment=HorizontalAlignment.Left,
                Style=(Style)Window.FindResource(typeof(Button)),FontSize=13,Background=Color(i==current?"#214442":"#162030"),
                Foreground=Color(i==current?"#60E2C2":"#DCE5F5"),Padding=new Thickness(11,8,11,8)};
            option.Click+=(_,_)=>{popup.IsOpen=false;choose(k);};
            items.Children.Add(option);
        }
        popup.IsOpen=true;
    }
    void InitProfiles(){
        Bind("EditingProfile",()=>{
            if(Page==0){Navigate(6);return;}
            Choose("EditingProfile",profiles.Select(p=>p.Name).ToArray(),editProfile,i=>{
                if(!CaptureProfile())return;
                ShowProfile(i);
                if(Page==8){trialPack=-1;RestartSimulator();}
            });
        });
        Bind("PinProfile",()=>Choose("PinProfile",["Automatic",..profiles.Select(p=>"Use "+p.Name)],pin+1,i=>{pin=i-1;ProfileRows();}));
        Bind("RuleApp",()=>Choose("RuleApp",Layout.Scopes,Array.IndexOf(Layout.Scopes,scope),i=>{scope=Layout.Scopes[i];ScopeText();}));
        Bind("AddProfile",()=>{
            if(!CaptureProfile()||profiles.Count>=17)return;
            int k=1;while(profiles.Any(p=>p.Name.Equals("Profile "+k,StringComparison.OrdinalIgnoreCase)))k++;
            var p=profiles[editProfile] with{Name="Profile "+k,Rule=new(),Enabled=false,Hide=false};
            profiles.Add(p);initial[p]=p.Design;ShowProfile(profiles.Count-1);Input("RuleName").Focus();Input("RuleName").SelectAll();
        });
        Bind("DropProfile",()=>{
            if(editProfile==0||!dry&&!Dialog.Ask(Window,"Remove profile?","This removes the selected profile from the draft. Click Save to apply the change.","Remove"))return;
            initial.Remove(profiles[editProfile]);profiles.RemoveAt(editProfile);
            if(pin==editProfile)pin=-1;else if(pin>editProfile)pin--;
            ShowProfile(0);
        });
        Bind("UpProfile",()=>MoveProfile(-1));Bind("DownProfile",()=>MoveProfile(1));
        Bind("ProfileCards",()=>OpenSection(5));Bind("ProfilePacks",()=>OpenSection(7));
        Bind("ProfileFields",()=>OpenSection(2));Bind("ProfilePreview",()=>OpenSection(8));
        void OpenSection(int page){if(CaptureProfile())Navigate(page);}
        C("RuleOn").Click+=(_,_)=>ProfileRows();
        C("RuleHide").Click+=(_,_)=>ProfileRows();
    }
    void MoveProfile(int delta){
        int next=editProfile+delta;
        if(!CaptureProfile()||editProfile==0||next<=0||next>=profiles.Count)return;
        (profiles[editProfile],profiles[next])=(profiles[next],profiles[editProfile]);
        if(pin==editProfile)pin=next;else if(pin==next)pin=editProfile;
        ShowProfile(next);
    }
    void LoadProfiles(Options o){
        profiles.Clear();initial.Clear();
        profiles.Add(new("Default",new(),new(1,o.Layout??Presence.Default,o.Rotate,o.Interval),o.Theme,
            Model:o.Model,Details:o.Details,Project:o.Project,Tokens:o.Tokens,Totals:o.Totals,Timer:o.Timer,Art:o.Art,Animate:o.Animate,Alias:o.Alias));
        profiles.AddRange(o.Profiles??Profile.Examples());
        foreach(var p in profiles)initial[p]=p.Design;
        pin=o.FixedProfile;ShowProfile(Math.Min(editProfile,profiles.Count-1));
    }
    void ScopeText()=>B("RuleApp").Content=(scope=="Both"?"Both apps":scope)+"  ▾";
    void ShowProfile(int index){
        if(editProfile!=index)selected=0;
        editProfile=index;var p=profiles[index];var r=p.Rule;
        scope=r.App;ScopeText();theme=p.Theme;lastDraft=null;
        Get<StackPanel>("ProfileRule").Visibility=ShowIf(index>0);
        Get<StackPanel>("DefaultInfo").Visibility=ShowIf(index==0);
        Input("RuleName").Text=p.Name;Input("RuleProject").Text=r.Project;
        Input("RuleFrom").Text=r.From;Input("RuleTo").Text=r.To;Input("RuleMin").Text=r.Minutes.ToString();
        C("RuleOn").IsChecked=p.Enabled;C("RuleHide").IsChecked=p.Hide;
        C("Model").IsChecked=p.Model;C("Project").IsChecked=p.Project;C("DetailedActivity").IsChecked=p.Details;
        C("Totals").IsChecked=p.Totals;C("Rotate").IsChecked=p.Design.Rotate;C("Tokens").IsChecked=p.Tokens;
        C("TimeOn").IsChecked=p.Timer;C("Art").IsChecked=p.Art;C("Animate").IsChecked=p.Animate;
        Input("Alias").Text=p.Alias;Get<Slider>("Interval").Value=p.Design.Interval;
        Set("ProfilePrivacy",index==0?"Default sets the maximum visibility for all profiles.":"Default privacy limits and any default project alias still apply.");
        LoadEditor(p.Design.Layout);ProfileRows();RefreshPacks();
    }
    void ProfileRows(){
        if(profiles.Count==0)return;
        var list=Get<StackPanel>("ProfileRows");list.Children.Clear();
        for(int i=0;i<profiles.Count;i++){
            int k=i;var p=profiles[i];bool pick=i==editProfile;
            var row=new DockPanel();
            string name=pick?Input("RuleName").Text:p.Name;
            bool enabled=pick?On("RuleOn"):p.Enabled,hidden=pick?On("RuleHide"):p.Hide;
            var hint=new TextBlock{Text=i==0?"Base":!enabled?"Off":hidden?"Hide":"On",FontSize=11,Margin=new Thickness(5,0,0,0),Foreground=Color(hidden&&enabled?"#FFB6AD":enabled?"#64E7C5":"#9AABC5")};
            DockPanel.SetDock(hint,Dock.Right);row.Children.Add(hint);
            row.Children.Add(new TextBlock{Text=name,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=13});
            var b=new Button{Content=row,ToolTip=name,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(10,10,10,10),
                Margin=new Thickness(0,2,0,2),Background=Color(pick?"#203F44":"#1B2639"),Foreground=Color(pick?"#72E3CD":"#E3EBF7")};
            b.Click+=(_,_)=>{if(CaptureProfile())ShowProfile(k);};
            list.Children.Add(b);
        }
        B("AddProfile").IsEnabled=profiles.Count<17;B("DropProfile").IsEnabled=editProfile>0;
        B("UpProfile").IsEnabled=editProfile>1;B("DownProfile").IsEnabled=editProfile>0&&editProfile<profiles.Count-1;
        B("PinProfile").Content=pin<0?"Automatic  ▾":"Use "+profiles[pin].Name+"  ▾";
        Set("MatchNote",pin<0?"Automatic switching follows enabled rules.":"Manual selection ignores normal rules.");
        ProfileHeader();
    }
    void ProfileHeader(){
        B("EditingProfile").IsEnabled=agent.Demo==null;
        B("EditingProfile").Visibility=ShowIf(Page is 0 or 2 or 5 or 7 or 8);
        B("EditingProfile").Content=Page==0?agent.ActiveName+"  ›":profiles[editProfile].Name+"  ▾";
        B("EditingProfile").ToolTip=Page==0?"Active profile":"Choose which profile to edit";
    }
    Profile Edited(){
        int min=int.TryParse(Input("RuleMin").Text.Trim(),out int m)?m:-1;
        string name=Input("RuleName").Text.Trim();
        Rule rule=new(scope,Input("RuleProject").Text.Trim(),min,Input("RuleFrom").Text.Trim(),Input("RuleTo").Text.Trim());
        return new(name,rule,Design(),theme,On("RuleOn"),On("RuleHide"),On("Model"),On("DetailedActivity"),On("Project"),
            On("Tokens"),On("Totals"),On("TimeOn"),On("Art"),On("Animate"),Codex.Clean(Input("Alias").Text.Trim()));
    }
    bool CaptureProfile(){
        var next=Edited();
        if(next.Design.Layout.Error() is string error){Navigate(5);Tab(error.StartsWith("Set the hide"));Message(error);return false;}
        if(editProfile>0&&(!next.Valid()||profiles.Where((_,i)=>i!=editProfile).Any(p=>StringComparer.OrdinalIgnoreCase.Equals(p.Name,next.Name)))){
            Navigate(6);Message(!next.Rule.Valid()?"Use 0–1440 minutes and two different HH:mm times, or leave both times blank.":"Choose a unique profile name.");return false;
        }
        var previous=profiles[editProfile];
        initial[next]=initial[previous];initial.Remove(previous);profiles[editProfile]=next;
        ProfileRows();return true;
    }
    Options ReadAll(){
        var root=profiles[0].Apply(new Options{Project=true});
        return root with{ActivityMode=activityDraft,AutoUpdates=On("AutoUpdates"),BetaUpdates=betaDraft,StatsZone=ReportClock.Choices[zoneIndex],Privacy=PrivacyDraft(),Profiles=profiles.Skip(1).ToArray(),FixedProfile=pin,
            Local=LocalDraft(),Goals=GoalDraft()??Saved.Goals,Highlights=HighlightDraft(),ProfileStats=On("ProfileStats"),Share=Paths.Release.Configured&&On("Share"),ArtUrl=Input("ArtUrl").Text.Trim(),
            Chat=On("Chat"),Code=On("Code"),Idle=On("Idle"),Background=On("Background")};
    }
    Options ReadOptions(){
        var o=ReadAll();
        var p=Edited();
        if(editProfile==0)return p.Apply(new Options{Project=true}) with{Local=o.Local,Goals=o.Goals,StatsZone=o.StatsZone,Highlights=o.Highlights,ProfileStats=o.ProfileStats,Share=o.Share,Chat=o.Chat,Code=o.Code,ArtUrl=o.ArtUrl,Idle=o.Idle,Background=o.Background};
        return p.Apply(o);
    }
}

