using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
namespace Orbit;
sealed partial class Shell{
    bool betaDraft,checking;
    BetaRelease? update;
    readonly CancellationTokenSource updateStop=new();
    readonly DispatcherTimer updateTimer=new(){Interval=TimeSpan.FromHours(24)};
    void InitUpdates(){
        Bind("GeneralTab",()=>SystemTab(0));Bind("UpdatesTab",()=>SystemTab(1));Bind("ChangeTab",()=>SystemTab(2));
        Bind("ReportBug",()=>Launch(Updates.Site+"/issues/new?template=bug_report.yml"));
        Bind("ReleasePage",()=>Launch(Updates.Site+"/releases"));
        Bind("BackupNow",()=>{
            if(dry)return;
            Upgrade.Backup();BackupLabel();Message("Saved settings backed up.");
        });
        Bind("OpenBackups",()=>{if(!dry){Directory.CreateDirectory(Upgrade.Backups);Launch(Upgrade.Backups);}});
        Bind("RestoreSettings",()=>{
            var files=Upgrade.Settings();
            if(files.Length==0)return;
            Choose("RestoreSettings",files.Select(f=>File.GetCreationTime(f).ToString("MMM d, yyyy   HH:mm:ss",CultureInfo.InvariantCulture)).ToArray(),-1,i=>RestoreBackup(files[i]));
        });
        Bind("CheckUpdate",()=>CheckUpdates(false));
        Bind("InstallUpdate",InstallUpdate);
        Bind("UpdateChannel",()=>SetChannel(!betaDraft));
        updateTimer.Tick+=(_,_)=>{if(Saved.AutoUpdates)CheckUpdates(true);};
        SystemTab(0);
    }
    void SystemTab(int index){
        string[] tabs=["GeneralTab","UpdatesTab","ChangeTab"],views=["SystemGeneral","UpdateView","ChangeView"];
        for(int i=0;i<tabs.Length;i++){TabStyle(tabs[i],index==i);Get<StackPanel>(views[i]).Visibility=ShowIf(index==i);}
        if(index==1)BackupLabel();
        Get<ScrollViewer>("Scroll").ScrollToHome();
    }
    void BackupLabel(){
        int n=dry?0:Upgrade.Settings().Length;
        B("RestoreSettings").IsEnabled=n>0;
        Set("BackupStatus",(n==0?"No backups yet.":n==1?"1 local backup.":n+" local backups.")+" Orbit backs up saved settings before each update. Restore opens a draft with Discord sharing off.");
    }
    internal void RestoreBackup(string path){
        try{
            var saved=Paths.ReadOptions(path);
            if(!dry&&!Dialog.Ask(Window,"Restore settings?","Replace the current draft with this backup? Save to apply it. Discord sharing will be off in the draft.","Restore draft"))return;
            Fill(saved with{Share=false});
            Message("Backup loaded as a draft. Review settings before saving.");
        }catch{Message("Cannot read this backup. Your saved settings are unchanged.");}
    }
    void SetChannel(bool beta){
        betaDraft=beta;
        B("UpdateChannel").Content=beta?"Beta  ↻":"Stable  ↻";
        Set("ChannelHint",beta?"Includes stable releases and public betas.":"Only stable releases newer than your installed version.");
        update=null;ShowUpdate(null);
        Set("UpdateStatus","Check GitHub Releases for a newer version.");
    }
    void ShowUpdate(BetaRelease? item){
        update=item;
        B("InstallUpdate").Visibility=ShowIf(item!=null);
        Get<TextBlock>("UpdateNotes").Visibility=ShowIf(item?.Notes.Length>0);
        Set("UpdateNotes",item?.Notes??"");
        B("UpdatesTab").Content=item==null?"Updates":"Updates  •";
    }
    void EnableChecks(bool on){
        checking=!on;
        foreach(var name in new[]{"CheckUpdate","InstallUpdate","UpdateChannel"})
            B(name).IsEnabled=on;
    }
    void StartChecks(){
        if(dry)return;
        updateTimer.Start();
        if(Saved.AutoUpdates)Window.Dispatcher.InvokeAsync(()=>CheckUpdates(true),DispatcherPriority.ApplicationIdle);
    }
    async void CheckUpdates(bool auto){
        if(checking||dry||exiting||auto&&(!Saved.AutoUpdates||betaDraft!=Saved.BetaUpdates))return;
        EnableChecks(false);
        var channel=betaDraft;
        Set("UpdateStatus","Checking GitHub Releases…");
        try{
            var item=await Updates.Check(channel,updateStop.Token);
            if(exiting||betaDraft!=channel)return;
            ShowUpdate(item);
            Set("UpdateStatus",item==null?"No newer compatible release found.  ·  "+DateTime.Now.ToString("HH:mm"):
                item.Id.Tag+" available   ·   "+(item.Size/1048576d).ToString("0.0")+" MB");
            if(item!=null&&auto){
                Message("Update available. Open System → Updates.");
                tray?.ShowBalloonTip(5000,"Orbit Presence "+item.Id.Tag,"Open System → Updates to review and install.",Forms.ToolTipIcon.Info);
            }
        }catch{
            if(!exiting){ShowUpdate(null);Set("UpdateStatus","Could not check GitHub. Try again later. Your installation is unchanged.");}
        }finally{if(!exiting)EnableChecks(true);}
    }
    async void InstallUpdate(){
        if(checking||dry||exiting||update is not {} item)return;
        if(!Dialog.Ask(Window,"Install "+item.Id.Tag+"?","Orbit will verify the download, back up saved settings and restart. Unsaved drafts will be lost.","Install and restart"))return;
        EnableChecks(false);
        try{
            Set("UpdateStatus","Preparing download…");
            Window.IsEnabled=false;
            var progress=new Progress<int>(p=>{if(checking&&!exiting)Set("UpdateStatus",p==100?"Verifying signature…":$"Downloading  ·  {p}%");});
            var file=await Updates.Stage(item,progress,updateStop.Token);
            if(exiting)return;
            Upgrade.StartVerified(file,item.Id);
            Quit();
        }catch{
            if(!exiting)Set("UpdateStatus","Download or signature verification failed. Nothing was installed.");
        }finally{if(!exiting){Window.IsEnabled=true;EnableChecks(true);}}
    }
}
