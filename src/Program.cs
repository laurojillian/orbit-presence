using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Markup;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

namespace Orbit;

static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var english=CultureInfo.GetCultureInfo("en-US");
        CultureInfo.DefaultThreadCurrentCulture=english;
        CultureInfo.DefaultThreadCurrentUICulture=english;
        CultureInfo.CurrentCulture=CultureInfo.CurrentUICulture=english;
        if(args.Contains("--hook")){
            if(args.Contains("--test-input") && Guid.TryParse(Environment.GetEnvironmentVariable("ORBIT_FIXTURE"),out var fixture))
                Paths.Home=Path.Combine(Path.GetTempPath(),"OrbitFixture-"+fixture);
            try{HookManager.Receive(Console.OpenStandardInput());}catch{}
            return 0;
        }
        try{
            if(args.Contains("--test"))return Tests.Run(args);
            if(args is ["--finish-update",var pid]&&int.TryParse(pid,out int parent))return Upgrade.Finish(parent);
            if(args.Contains("--render"))return Tests.Render(args);
            using var unique=new Mutex(true,@"Local\OrbitPresence.Session.v1",out var first);
            using var open=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\OrbitPresence.Open.v1");
            if(!first){
                if(!args.Contains("--tray"))open.Set();
                if(!Paths.Installed&&File.Exists(Paths.Exe)&&FileVersionInfo.GetVersionInfo(Paths.Exe).ProductVersion!=FileVersionInfo.GetVersionInfo(Environment.ProcessPath!).ProductVersion)
                    Dialog.Ask(null,"Orbit is already running","Choose System → General → Quit in the running app, then open the update again.","OK",false);
                return 0;
            }
            if(!Paths.Installed){
                bool exists=File.Exists(Paths.Exe)&&File.Exists(Paths.Config);
                bool same=exists && FileVersionInfo.GetVersionInfo(Paths.Exe).ProductVersion==FileVersionInfo.GetVersionInfo(Environment.ProcessPath!).ProductVersion;
                if(!same&&!args.Contains("--install-tray")){
                    if(!Dialog.Ask(null,exists?"Update Orbit Presence?":"Install Orbit Presence?",
                        exists?"Orbit will back up your saved settings and keep your startup and hook preferences.":
                        "Orbit will start when you sign in to Windows. If Codex is installed, Orbit will register 12 hooks for you to review. You can turn off both features under System.",exists?"Update":"Install"))return 0;
                }
                if(!same&&exists){
                    unique.ReleaseMutex();
                    unique.Dispose();
                    return Upgrade.InstallAndRestart(Environment.ProcessPath!);
                }
                if(!same)Paths.Install();
                unique.ReleaseMutex();
                unique.Dispose();
                Process.Start(new ProcessStartInfo(Paths.Exe,args.Contains("--install-tray")?"--tray":""){UseShellExecute=true,WorkingDirectory=Paths.Home});
                return 0;
            }
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var o=Paths.Load();
            var agent=new Agent(o);
            var view=new Shell(agent);
            var poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(400)};
            poll.Tick+=(_,_)=>{view.UpdateTray();if(open.WaitOne(0))view.Show();};poll.Start();
            agent.Start();
            if(!args.Contains("--tray"))view.Show();
            if(args is ["--updated",var eventId]&&Guid.TryParseExact(eventId,"N",out _)&&EventWaitHandle.TryOpenExisting(@"Local\OrbitReady-"+eventId,out var done)){
                using(done)done.Set();
            }
            app.SessionEnding+=(_,_)=>view.Cleanup();
            return app.Run();
        }catch(Exception ex){
            if(args.Contains("--test")||args.Contains("--render")){File.WriteAllText(args.Last()+".error",ex.ToString());return 2;}
            if(args is ["--updated",_])return 2;
            Dialog.Error(null,ex);return 1;
        }
    }
}

sealed partial class Shell
{
    public readonly Window Window;
    readonly Agent agent;
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(80)};
    readonly Forms.NotifyIcon? tray;
    readonly Forms.ToolStripMenuItem? pauseItem;
    readonly bool dry;
    bool exiting;
    public int Page;
    readonly Dictionary<string,BitmapFrame[]> images=new();
    Options Saved=>agent.Options;
    DateTime messageEnd;
    internal void DismissNotice()=>messageEnd=DateTime.MinValue;
    int hookCount;
    public T Get<T>(string name) where T:class=>(T)Window.FindName(name);
    Button B(string name)=>Get<Button>(name);
    void Set(string name,string value){var t=Get<TextBlock>(name);if(t.Text!=value)t.Text=value;}
    CheckBox C(string id)=>Get<CheckBox>(id);
    bool On(string id)=>C(id).IsChecked==true;
    TextBox Input(string id)=>Get<TextBox>(id);
    static SolidColorBrush Color(string hex)=>new((System.Windows.Media.Color)ColorConverter.ConvertFromString(hex));
    void Bind(string id,Action callback){B(id).Click+=(_,_)=>{try{callback();}catch(Exception e){Dialog.Error(Window,e);}};}
    public Shell(Agent instance,bool render=false)
    {
        dry=render;agent=instance;
        using var txt=new StreamReader(Paths.Resource("Main.xaml.txt"));
        Window=(Window)XamlReader.Parse(txt.ReadToEnd());
        Window.MaxHeight=SystemParameters.WorkArea.Height;
        Window.MaxWidth=SystemParameters.WorkArea.Width;
        var ico=new IconBitmapDecoder(Paths.Resource("Assets.orbit.ico"),BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames.Last();
        Window.Icon=ico;Get<System.Windows.Controls.Image>("Mark").Source=ico;
        Get<System.Windows.Controls.Image>("Hero").Clip=new RectangleGeometry(new Rect(0,0,84,84),15,15);
        for(int i=0;i<11;i++){int j=i;Bind("Nav"+i,()=>Navigate(j));}
        Bind("More",()=>{ReportTab(false,false,true);Navigate(1);});Bind("Connect",()=>Navigate(3));
        Bind("Hide",Window.Hide);Bind("Save",Save);Bind("Exit",()=>Quit());
        Bind("OpenDir",()=>Launch(Paths.Home));Bind("Assets",()=>Launch(Path.Combine(Paths.Home,"Assets")));
        Bind("Privacy",()=>Launch("https://support.discord.com/hc/en-us/articles/7931156448919"));
        Bind("Pause",Toggle);Bind("Remove",Remove);
        Get<Slider>("Interval").ValueChanged+=(_,_)=>Set("Seconds",((int)Get<Slider>("Interval").Value)+" sec");
        InitEditor();InitProfiles();InitPacks();InitSimulator();InitInsights();InitZone();InitProgress();InitSeven();InitUpdates();InitActivity();Fill();Navigate(0);
        Window.Closing+=(_,a)=>{if(!exiting){a.Cancel=true;Window.Hide();}};
        Window.IsVisibleChanged+=(_,_)=>{if(Window.IsVisible){Render();if(!dry)timer.Start();}else {agent.EndDemo();timer.Stop();DefaultWrapped();ReleaseHistory();ClearAccount();}};
        timer.Tick+=(_,_)=>Render();
        if(render)return;
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("Open Orbit",null,(_,_)=>Show());
        menu.Items.Add("Analytics",null,(_,_)=>{Show();Navigate(1);});
        menu.Items.Add("Updates",null,(_,_)=>{Show();Navigate(4);SystemTab(1);});
        pauseItem=new Forms.ToolStripMenuItem("Pause",null,(_,_)=>Toggle());
        menu.Items.Add(pauseItem);
        foreach(int length in new[]{15,30,60})menu.Items.Add("Pause for "+length+" minutes",null,(_,_)=>PauseFor(length));
        menu.Opening+=(_,_)=>pauseItem.Text=agent.Paused?"Resume":"Pause";menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Quit",null,(_,_)=>Quit());
        tray=new Forms.NotifyIcon{Text="Orbit Presence",Icon=new Drawing.Icon(Paths.Resource("Assets.orbit.ico"),32,32),ContextMenuStrip=menu,Visible=true};
        StartChecks();
        tray.MouseClick+=(_,a)=>{if(a.Button==Forms.MouseButtons.Left)Show();};
    }
    static void Launch(string target)=>Process.Start(new ProcessStartInfo(target){UseShellExecute=true});
    public void Show(){
        Window.Show();if(Window.WindowState==WindowState.Minimized)Window.WindowState=WindowState.Normal;
        Window.Activate();
    }
    public void Navigate(int page){
        if(page!=Page){nextLive=0;if(!((page is 0 or 1 or 10)&&(Page is 0 or 1 or 10)))ReleaseHistory();}
        if(Page==8&&page!=8)agent.EndDemo();
        if(Page==8&&page==8&&agent.Demo!=null)return;
        if(Page!=page&&(Page==5||((Page is 0 or 1 or 10)&&page is not (0 or 1 or 10))))ClearAccount();
        if(Page==10&&page!=10)DefaultWrapped();
        if(page==10)nextProgress=0;
        Page=page;ProfileHeader();
        if(page==1){nextReport=0;profileDirty=true;}
        if(page==7)RefreshPacks();
        if(page==8){trialPack=-1;RestartSimulator();}
        var names=new[]{"Live dashboard","Analytics","Appearance","Discord","System","Presence editor","Profiles","Artwork packs","Live simulator","Privacy center","Milestones"};
        Set("Title",names[page]);
        for(int i=0;i<11;i++){
            Get<StackPanel>("Panel"+i).Visibility=i==page?Visibility.Visible:Visibility.Collapsed;
            B("Nav"+i).Background=Color(i==page?"#203940":"#101622");
            B("Nav"+i).Foreground=Color(i==page?"#6DE5CB":"#B4C0D6");
        }
        Get<ScrollViewer>("Scroll").ScrollToHome();
        Render();
    }
    void Fill(Options? restored=null)
    {
        Options o=restored??Saved;LoadSeven(o);PickActivity(o.ActivityMode);
        C("AutoUpdates").IsChecked=o.AutoUpdates;SetChannel(o.BetaUpdates);
        PickZone(ReportClock.Index(o.StatsZone));
        LoadHighlights(o.Highlights);
        var mark=Get<System.Windows.Controls.Image>("Mark");
        mark.Clip=new EllipseGeometry(new Point(20,20),20,20);
        mark.RenderTransformOrigin=new Point(.5,.5);
        var spin=new RotateTransform();
        mark.RenderTransform=spin;
        if(!dry&&o.Animate)spin.BeginAnimation(RotateTransform.AngleProperty,new System.Windows.Media.Animation.DoubleAnimation(0,360,TimeSpan.FromSeconds(24)){RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever});
        hookCount=HookManager.Count();
        C("Hooks").IsChecked=hookCount>0;C("Startup").IsChecked=Paths.Startup;
        C("ProfileStats").IsChecked=o.ProfileStats;
        C("Share").IsEnabled=Paths.Release.Configured;
        C("Share").IsChecked=Paths.Release.Configured&&o.Share;
        C("Model").IsChecked=o.Model;C("Project").IsChecked=o.Project;C("DetailedActivity").IsChecked=o.Details;
        C("Totals").IsChecked=o.Totals;C("Rotate").IsChecked=o.Rotate;C("Tokens").IsChecked=o.Tokens;
        C("TimeOn").IsChecked=o.Timer;C("Animate").IsChecked=o.Animate;C("Art").IsChecked=o.Art;
        C("Chat").IsChecked=o.Chat;C("Code").IsChecked=o.Code;
        C("Idle").IsChecked=o.Idle;C("Background").IsChecked=o.Background;
        Input("Alias").Text=o.Alias;Input("ArtUrl").Text=o.ArtUrl;
        Get<Slider>("Interval").Value=o.Interval;
        LoadPrivacy(o.Privacy);LoadProfiles(o);
        Set("ConnectionInfo",Paths.Release.Configured
            ? "Your activity will appear under "+Paths.Release.ApplicationName+" on Discord. You can turn sharing off at any time."
            : "This build supports local previews only. Discord sharing is unavailable.");
        Set("AppName",Paths.Release.ApplicationName);
    }
    void Message(string text){messageEnd=DateTime.Now.AddSeconds(8);Set("Notice",text);}
    void Save()
    {
        agent.EndDemo();
        if(!CaptureProfile())return;
        if(!PrivacyDraft().Valid()){Navigate(9);PrivacyTab(1);Message("Check the project rules.");return;}
        if(Input("PolicyTarget").Text.Trim()!=""||Input("PolicyAlias").Text.Trim()!=""){Navigate(9);PrivacyTab(1);Message("Add the pending project rule or clear its fields.");return;}
        if(GoalDraft()==null){Navigate(10);ProgressTab(3);Message("Use whole numbers. Set a target to 0 to turn it off.");return;}
        var o=ReadAll();
        if(!ProfileRouter.Valid(o)){Navigate(6);Message("Check the profile rules.");return;}
        if(o.Layout!.Error() is string error){Navigate(5);Tab(error.StartsWith("Set the hide"));Message(error);return;}
        if(!o.UrlOK){Navigate(2);Message("Enter a public HTTPS URL for your artwork folder.");return;}
        if(!dry){
            if((hookCount>0)!=On("Hooks")||On("Hooks")&&hookCount!=HookManager.Events.Length)HookManager.Set(On("Hooks"));
            if(Paths.Startup!=On("Startup"))Paths.AutoStart(On("Startup"));
            Paths.Save(o);
        }
        bool newChecks=o.AutoUpdates&&(!Saved.AutoUpdates||Saved.BetaUpdates!=o.BetaUpdates);
        agent.Options=o;agent.Refresh();
        Fill();if(Page==8)RestartSimulator();Message("Settings saved.");Render();
        if(newChecks)CheckUpdates(true);
    }
    void Toggle()
    {
        PauseFor(agent.Paused?0:-1);
    }
    void PauseFor(int minutes){
        agent.PauseFor(minutes);
        UpdateTray();Render();
    }
    public void UpdateTray(){
        var status=agent.Paused?"Orbit Presence · Paused":"Orbit Presence";
        if(tray!=null&&tray.Text!=status)tray.Text=status;
        if(pauseItem!=null)pauseItem.Text=agent.Paused?"Resume":"Pause";
    }
    void Remove()
    {
        if(!Dialog.Ask(Window,"Remove integration?","This will remove Orbit’s hooks, turn off automatic startup and quit Orbit. Your local data will be kept.","Remove and quit"))return;
        Paths.RemoveIntegration(Saved,Paths.AutoStart);
        Quit();
    }
    public void Cleanup(){exiting=true;updateTimer.Stop();updateStop.Cancel();timer.Stop();ReleaseHistory();ClearAccount();if(tray!=null){tray.Visible=false;tray.Dispose();}}
    async void Quit(){
        if(exiting)return;Cleanup();Window.Hide();await agent.Stop();Application.Current.Shutdown();
    }
    void Artwork(string asset,string targetName="Hero",bool? enabled=null,bool? animated=null)
    {
        var target=Get<System.Windows.Controls.Image>(targetName);
        if(!(enabled??Saved.Art)){target.Source=Window.Icon;return;}
        Display(asset,target,animated??Saved.Animate);
    }
    static string Duration(long seconds){var t=TimeSpan.FromSeconds(Math.Max(0,seconds));return $"{(long)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";}
    public void Render()
    {
        if(DateTime.Now>messageEnd)Set("Notice",Page==10&&progressTab==3?"Draft · Save to apply changes.":Page==8?agent.Demo!=null?"Demo on Discord · Leaving this page stops playback.":"Sample data · Local playback only.":Page is 2 or 5 or 6 or 7?"Draft · Save to apply changes.":"Orbit keeps running when you close this window.");
        Set("Status",agent.Paused?"Paused":agent.Link);
        Set("DiscordStatus",agent.Paused?"Paused":agent.Link);
        Set("DiscordArtwork",agent.Paused?"Paused":agent.ArtworkStatus);
        Set("Agent",agent.Paused?"Assistant paused":"Assistant running");
        Get<System.Windows.Shapes.Ellipse>("Lamp").Fill=Color(agent.Paused?"#E8B66B":"#60E2C2");
        B("Pause").Content=agent.Paused?"Resume":"Pause";
        Set("HookCount",hookCount<0?"Check hooks.json":hookCount+" / "+HookManager.Events.Length);
        var s=agent.Live;
        if(Page==0){UpdateAccount();UpdateHistory();RenderLive();}
        if(Page==10){UpdateAccount();UpdateHistory();RenderProgress();return;}
        if(Page==9){RenderPrivacy();return;}
        if(Page==1){
            UpdateAccount();UpdateHistory();
            if(accountTab)return;
            if(tokenTab){RenderTokens();return;}
            if(Get<StackPanel>("Dash").Visibility==Visibility.Visible){RenderReport();return;}
        }
        if(Page==6){Set("LiveProfile","Active  ·  "+agent.ActiveName);return;}
        if(Page==7){RenderPacks();return;}
        if(Page==8){RenderSimulator();return;}
        if(Page==5){RenderDraft(s);return;}
        if(s==null){Set("Details","Detecting desktop apps…");return;}
        var v=s.Desktop;var d=s.Data;var o=agent.Effective??Saved;
        Set("Reception",agent.Paused?"Paused":!Saved.Code?"Codex detection off":hookCount<1?"Not registered":agent.HookStatus);
        Set("LastHook",agent.LastEvent);
        if(Page==1){
            Set("HistSessions",d.Ok?Presence.Num(d.Sessions):"–");Set("HistToday",d.Ok?Presence.Num(d.Today):"–");
            Set("Folders",d.Ok?Presence.Num(d.Projects):"–");RenderLifetime();
            Set("Tracked",Duration(Interlocked.Read(ref agent.Seconds)));
            Set("TrackingBreakdown",TrackingDetails(agent.History.Current));
            Set("ChatTracked",Duration(Interlocked.Read(ref agent.ChatSeconds)));
            Set("CodeTracked",Duration(Interlocked.Read(ref agent.CodexSeconds)));
            bool can=v.Mode=="Codex"&&d.Id!=""&&!v.Private;
            Set("CurrentTotal",can?Presence.Num(d.Tokens):"–");
            var u=can?d.Detail:null;
            Set("Input",u==null?"–":Presence.Num(u.Input));Set("Output",u==null?"–":Presence.Num(u.Output));
            Set("Cache",u==null?"–":Presence.Num(u.Cached));Set("Reason",u==null?"–":Presence.Num(u.Reason));return;
        }
        if(Page!=0)return;
        RenderTrace(s,o);
        B("EditingProfile").Content=agent.ActiveName+"  ›";
        Artwork(Theme.Local(o,s.Current.Icon),"Hero",o.Art,o.Animate);
        Set("Details",s.Current.Details);Set("State",s.Current.State);
        var elapsed=DateTimeOffset.UtcNow.ToUnixTimeSeconds()-s.Start;
        Set("Timer",o.Timer&&s.Start>0?Duration(elapsed):"");
        Set("Position",s.Cards.Length==1?"Single card":$"Card {s.Index+1} of {s.Cards.Length}");
        var bar=Get<Border>("Progress");
        var width=(bar.Parent as Grid)!.ActualWidth;
        bar.Width=width*(s.Cards.Length==1?1.0:((s.Index+1.0)/s.Cards.Length));

        bool code=v.Mode=="Codex"&&d.Id!=""&&!v.Private;

        Set("Mode",v.Private?"Private":v.Valid?v.Mode+(v.Front?" · Foreground":" · Background"):v.Open?"Window unavailable":"–");
        Set("ModelNow",agent.Protection!=""||v.Model==""||v.Private?"–":Presence.Join(Presence.ModelName(v.Model),Presence.Friendly(v.Effort)));
        Set("ProjectNow",agent.Protection!=""||!o.Project?"Project hidden":code&&d.Project!=""?(o.Alias!=""?o.Alias:d.Project):"No named project");
        Get<Border>("ConnectHint").Visibility=!o.Share||!Paths.Release.Configured?Visibility.Visible:Visibility.Collapsed;
        Set("Hint",Paths.Release.Configured?"Activity sharing is off.":"This build supports local previews only.");
    }
}
