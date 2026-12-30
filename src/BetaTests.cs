using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
namespace Orbit;
static partial class Tests{
    static void CheckBeta(Options original){
        foreach(var pick in Community.Picks){
            var file=pick.File;
            var encoded=file.Encode();
            Check(file.Layout.Error()==null&&DesignFile.Decode(encoded).Encode()==encoded&&
                !encoded.Contains("Share")&&!encoded.Contains("Alias")&&!encoded.Contains("Project X"),"Portable community preset · "+pick.Name);
            Check(Community.Samples(pick).Length==file.Layout.Cards.Length,"Full sample sequence · "+pick.Name);
        }
        var agent=new Agent(original with{Share=false,ProfileStats=false,Tokens=false,Project=false});
        var ui=new Shell(agent,true);
        void Click(string name)=>ui.Get<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click("Nav5");Click("Presets");Click("BrowsePicks");
        string first=ui.Get<TextBlock>("PickLineA").Text;
        Click("NextExample");
        Check(first!=""&&ui.Get<TextBlock>("PickLineA").Text!=first&&ui.Get<StackPanel>("Picks").Visibility==Visibility.Visible,"Gallery previews sample data");
        ((Button)ui.Get<WrapPanel>("PickButtons").Children[3]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click("UsePick");
        Check(agent.Options.Layout==original.Layout&&!agent.Options.Share,"Loading only changes a draft");
        Click("Nav4");Click("UpdatesTab");Click("UpdateChannel");ui.Get<CheckBox>("AutoUpdates").IsChecked=true;Click("Save");
        Check(!agent.Options.BetaUpdates&&agent.Options.AutoUpdates&&!agent.Options.Share&&!agent.Options.Project&&!agent.Options.ProfileStats&&!agent.Options.Tokens&&
            agent.Options.Layout!.Cards.Length==4,"Channel, daily checks and gallery preserve sharing permissions");
        Click("ChangeTab");Check(ui.Get<StackPanel>("ChangeView").Visibility==Visibility.Visible,"Changelog is accessible");
        Check(ReleaseId.Parse("v0.9.3")!.Newer(ReleaseId.Current)&&ReleaseId.Parse("v0.9.0-beta.10")!.Newer(ReleaseId.Parse("v0.9.0-beta.9")!)&&
              !ReleaseId.Current.Newer(ReleaseId.Current)&&ReleaseId.Parse("v0.9.0/other")==null&&ReleaseId.Parse("v0.9.0-beta.0")==null,"Stable outranks beta and numeric releases sort safely");
        string Entry(string tag,bool beta,bool draft=false,bool sig=true)=>JsonSerializer.Serialize(new{tag_name=tag,prerelease=beta,draft,body="notes",
            assets=new[]{new{name=Updates.Binary,state="uploaded",size=500},new{name=Updates.Signature,state="uploaded",size=sig?384:0}}});
        var feed="["+string.Join(",",Entry("v0.8.0",false),Entry("v0.9.4-beta.3",true),Entry("v0.9.3",false),Entry("v0.9.0-beta.4",true),
            Entry("v2.0.0",false,true),Entry("v2.1.0",false,false,false),Entry("v2.2.0-beta.1",false))+"]";
        Check(Updates.Select(feed,false)?.Id.Tag=="v0.9.3"&&Updates.Select(feed,true)?.Id.Tag=="v0.9.4-beta.3","Ignore drafts, channel mismatches and missing signatures");
        Check(Updates.Select("[]",true)==null&&Updates.Select("["+Entry("v0.7.2",false)+"]",false)==null,"No downgrade or phantom release");
        using var rsa=RSA.Create(3072);
        var pub=Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());
        byte[] content=[12,13,14];
        var message=Encoding.ASCII.GetBytes("OrbitPresence\n"+ReleaseId.CurrentTag+"\n"+Convert.ToHexString(SHA256.HashData(content))+"\n");
        var sig=rsa.SignData(message,HashAlgorithmName.SHA256,RSASignaturePadding.Pss);
        Check(Updates.Verify(new MemoryStream(content),sig,ReleaseId.Current,pub)&&!Updates.Verify(new MemoryStream(content),sig,ReleaseId.Current),"Authenticated build and untrusted key rejection");
        Check(!Updates.Verify(new MemoryStream(content),sig,ReleaseId.Parse("v1.0.0")!,pub)&&
            !Updates.Verify(new MemoryStream([12,13,15]),sig,ReleaseId.Current,pub),"Signature binds release tag and binary contents");
        var home=Paths.Home;var codex=Paths.Codex;
        try{
            Paths.Home=Path.Combine(home,"beta install");Paths.Codex=Path.Combine(Paths.Home,"codex");
            Directory.CreateDirectory(Paths.Codex);
            var prior="""{"hooks":{"Stop":[{"hooks":[{"command":"user hook"}]}]}}""";
            File.WriteAllText(Paths.Hooks,prior);
            bool startup=false;
            Paths.Install(enabled=>startup=enabled);
            Check(startup&&File.Exists(Paths.Exe)&&File.Exists(Paths.Config)&&!Paths.Load().Share&&HookManager.Count()==12,"Isolated fresh install with test startup provider and hooks");
            File.WriteAllText(Paths.Config,"""{"Tokens":false,"Share":true,"ProfileStats":false,"StatsZone":"UTC","Alias":"Sample"}""");
            var before=File.ReadAllText(Paths.Config);var hooks=File.ReadAllText(Paths.Hooks);
            File.WriteAllText(Path.Combine(Paths.Home,"analytics.json"),"preserved");
            var fake=Path.Combine(Paths.Home,"fixture.dat");
            File.WriteAllText(fake,"fixture");
            var size=new FileInfo(Paths.Exe).Length;
            Upgrade.Replace(fake);
            Check(File.ReadAllText(Paths.Exe)=="fixture"&&new FileInfo(Upgrade.Previous).Length==size&&File.ReadAllText(Upgrade.Settings().Single())==before,"Atomic swap keeps previous binary and exact settings");
            Check(File.ReadAllText(Paths.Hooks)==hooks&&Paths.Load() is {AutoUpdates:false,BetaUpdates:true,Tokens:false,StatsZone:"UTC",Alias:"Sample"},"Older config gains safe defaults and keeps hooks unchanged");
            Upgrade.Rollback();Check(new FileInfo(Paths.Exe).Length==size&&File.ReadAllText(Paths.Config)==before,"Rollback recovers original binary");
            ui.RestoreBackup(Upgrade.Settings().Single());
            Check(ui.Get<CheckBox>("Share").IsChecked==false&&ui.Get<CheckBox>("AutoUpdates").IsChecked==false&&agent.Options.AutoUpdates,"Restore keeps sharing off and waits for Save");
            Paths.RemoveIntegration(Paths.Load(),enabled=>startup=enabled);
            Check(!startup&&!Paths.Load().Share&&HookManager.Count()==0&&JsonNode.DeepEquals(JsonNode.Parse(prior),JsonNode.Parse(File.ReadAllText(Paths.Hooks)))&&
                File.ReadAllText(Path.Combine(Paths.Home,"analytics.json"))=="preserved","Remove integration preserves statistics and third-party hooks");
        }finally{Paths.Home=home;Paths.Codex=codex;ui.Cleanup();}
    }
}

