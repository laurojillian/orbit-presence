using System.Security.Cryptography;
namespace Orbit;
static class Upgrade{
    public static string Backups=>Path.Combine(Paths.Home,"Backups");
    public static string Previous=>Path.Combine(Backups,"OrbitPresence.previous.exe");
    public static string[] Settings()=>Directory.Exists(Backups)?Directory.GetFiles(Backups,"settings-*.json").OrderDescending(StringComparer.Ordinal).ToArray():[];
    public static void Backup(){
        if(!File.Exists(Paths.Config))return;
        Directory.CreateDirectory(Backups);
        var stamp=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff",CultureInfo.InvariantCulture);
        File.Copy(Paths.Config,Path.Combine(Backups,"settings-"+stamp+".json"));
    }
    public static void Replace(string incoming){
        Directory.CreateDirectory(Backups);
        var temp=Path.Combine(Paths.Home,"OrbitPresence."+Guid.NewGuid().ToString("N")+".tmp");
        try{
            File.Copy(incoming,temp);
            Backup();
            File.Replace(temp,Paths.Exe,Previous);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public static void Rollback()=>File.Replace(Previous,Paths.Exe,null);
    static FileStream LockCandidate(string file,ReleaseId id){
        var locked=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read);
        try{
            if(!Updates.Verify(locked,File.ReadAllBytes(Path.Combine(Updates.Staging,Updates.Signature)),id))throw new CryptographicException();
            return locked;
        }catch{locked.Dispose();throw;}
    }
    public static void StartVerified(string file,ReleaseId id){
        using var locked=LockCandidate(file,id);
        Process.Start(new ProcessStartInfo(file,"--finish-update "+Environment.ProcessId){UseShellExecute=false,WorkingDirectory=Updates.Staging});
    }
    public static int Finish(int parent){
        if(!string.Equals(Environment.ProcessPath,Path.Combine(Updates.Staging,"pending.exe"),StringComparison.OrdinalIgnoreCase))return 1;
        using var locked=LockCandidate(Environment.ProcessPath!,ReleaseId.Current);
        try{
            using var previous=Process.GetProcessById(parent);
            if(!previous.WaitForExit(30000))throw new IOException("Orbit is still running. Quit it before retrying.");
        }catch(ArgumentException){}
        return InstallAndRestart(Environment.ProcessPath!);
    }
    internal static int InstallAndRestart(string file){
        string signal=Guid.NewGuid().ToString("N");
        using var ready=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\OrbitReady-"+signal);
        bool applied=false;
        try{
            Replace(file);
            applied=true;
            using var child=Process.Start(new ProcessStartInfo(Paths.Exe,"--updated "+signal){UseShellExecute=false,WorkingDirectory=Paths.Home})!;
            for(int i=0;i<150;i++){
                if(ready.WaitOne(200))return 0;
                if(child.HasExited)throw new IOException("The new version could not start.");
            }
            if(!child.HasExited)return 0;
            throw new IOException("The new version could not start.");
        }catch{
            if(applied)Rollback();
            if(File.Exists(Paths.Exe))Process.Start(new ProcessStartInfo(Paths.Exe){UseShellExecute=false,WorkingDirectory=Paths.Home});
            throw;
        }
    }
}
