using System.Windows;
using System.Windows.Controls;

namespace Orbit;
static partial class Tests
{
    static void CheckEditor(DesktopView v,Stats d,Options o){
        foreach(var n in Enumerable.Range(0,Layout.Presets.Length)){
            var design=new DesignFile(1,Layout.Preset(n),true,15);
            var text=design.Encode();
            Check(DesignFile.Decode(text).Encode()==text&&!text.Contains("Project X")&&!text.Contains("Alias")&&!text.Contains("Share"),"Portable preset "+Layout.Presets[n]);
        }
        bool Reject(string text){
            try{DesignFile.Decode(text);return false;}
            catch(Exception e)when(e is JsonException or InvalidDataException){return true;}
        }
        Template t=new("Main","{activity}","{model} · {project}");
        string Encode(Layout l)=>new DesignFile(1,l,true,15).Encode();
        Check(Reject(Encode(new([])))&&Reject(Encode(new([t with{Enabled=false}])))&&Reject(Encode(new([t with{Details="{prompt}"}])))&&
            Reject(Encode(new([t],true,15,15)))&&Reject(Encode(new([t with{Seconds=11}])))&&Reject(Encode(new([t with{Scope="All"}])))&&
            Reject(Encode(new([t])).Insert(1,"\"Share\":true,"))&&Reject("{"),"Reject unsafe, malformed and empty layouts");
        Check(Encoding.UTF8.GetByteCount(Fields.Limit(string.Concat(Enumerable.Repeat("😀",50))))<=128&&
            !Fields.Limit(new string('a',124)+"😀😀").Contains('�'),"UTF-8 length and character boundaries");
        var data=d with{Official=ProfileNumbers.Sample,HistoryUsage=new(95,100,300,7145000),Hook="",CodeSeconds=180,TodayTokens=95,Period=new(100,300,1234,3200,5,"GPT-6",300)};
        var f=new Fields(v,data,o with{ProfileStats=true,Alias="Alias"},"Editing","editing",122);
        Check(Fields.Keys.All(k=>f.Render(new("Test","Value","x{"+k+"}"))!=null),"All registered fields render");
        Check(f.Render(t)!.State.EndsWith("Alias")&&!f.Render(t)!.State.Contains("Project X"),"Alias replaces project");
        var safe=new Fields(v,data,o with{Model=false,Project=false,Timer=false,Totals=false,Tokens=false},"Working","working",300);
        Check(Fields.Keys.Skip(2).All(k=>safe.Render(new("Test","Value","x{"+k+"}"))==null),"Custom cards respect hidden fields");
        CheckOfficial(v,data,o);
        var layout=new Layout([t with{Seconds=22},t with{Enabled=false},new("B","Second","{session_tokens}","Codex"),new("C","Third","{elapsed}")]);
        Options cfg=o with{Layout=layout};
        int At(long n)=>Presence.Build(v,data,cfg,1,n).Index;
        Check(At(21)==0&&At(22)==1&&At(36)==1&&At(37)==2&&At(52)==0,"Custom durations, disabled cards and wraparound");
        Check(Presence.Build(v,data,cfg with{Rotate=false},1,44).Cards.Length==1,"Single card mode");
        Check(Presence.Build(v with{Mode="ChatGPT"},data,cfg,1,22).Current.Details=="Third","Scope skips Codex cards");
        Check(Presence.Build(v with{Mode="ChatGPT"},data,cfg with{Layout=new([layout.Cards[2]])},1,0).Reason=="No matching cards","No presence for excluded app");
        var clock=new RotationClock();
        Snapshot Step(long at,string key)=>clock.Step(v,data with{Hook=key,LastHook=DateTime.UtcNow},o with{ActivityMode=ActivityMode.Balanced},at);
        Check(Step(100,"edit").Cards.Length==1&&Step(108,"edit").Cards.Length>1&&Step(116,"test").Index==1,"Priority intro then statistics across icon changes");
        Check(Step(118,"waiting").Current.Icon=="waiting"&&Step(131,"done").Current.Icon=="completed"&&Step(147,"").Index==1,"Pin and resume the interrupted card");
        var bg=v with{Front=false,Busy=false};
        var idle=new RotationClock();
        Check(idle.Step(bg,data,o,100).Current.Icon!="idle"&&idle.Step(bg,data,o,279).Current.Icon!="idle"&&idle.Step(bg,data,o,280).Current.Icon=="idle","Idle after three background minutes");
        Check(idle.Step(bg,data,o,999).Reason==""&&idle.Step(bg,data,o,1000).Reason=="Idle timeout"&&idle.Step(v,data,o,1001).Reason=="","Hide at 15 minutes then restore");
        Check(Presence.Build(bg,data,o with{Idle=false},1,1).Reason=="Idle"&&Presence.Build(bg,data,o with{Background=false},1,1).Reason=="In the background","Privacy before smart delays");
        Check(Presence.Build(bg,data,cfg with{Layout=layout with{Smart=false}},1,25,2000).Index==1&&
            Presence.Build(bg,data,cfg with{Layout=layout with{HideMinutes=0}},1,25,2000).Reason=="","Disable smart rules or timeout");
        string path=Path.Combine(Paths.Home,"daily-test.json");var daily=new DailyCounter(path);var today=DateTime.Today;
        Check(daily.Observe(123,today)==0&&daily.Observe(150,today)==27&&new DailyCounter(path).Observe(151,today)==28&&daily.Observe(192,today.AddDays(1))==0,"Daily baseline, persistence and midnight");
        Paths.Save(cfg);
        Check(Encode(Paths.Load().Layout!)==Encode(layout),"Saved layout round trip");
        var agent=new Agent(o with{Share=false});
        agent.Live=Presence.Build(v,data,o,1,0);
        var shell=new Shell(agent,true);
        void Click(string id)=>shell.Get<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click("Nav5");Click("AddCard");
        shell.Get<TextBox>("LineA").Text="Custom {model}";
        shell.Get<Slider>("CardLength").Value=29;
        Click("MoveUp");shell.Render();
        Check(shell.Get<TextBlock>("DraftFirst").Text=="Custom GPT-6"&&agent.Options.Layout==null,"Preview stays local until Save");
        Click("Scope");Click("Sample");shell.Render();
        Check(shell.Get<TextBlock>("DraftFirst").Text=="Card is for Codex","Preview scope");
        Click("Sample");shell.Render();
        Check(shell.Get<TextBlock>("DraftFirst").Text=="Custom GPT-6.3 Astra","Preview uses real values in live mode");
        Click("RotationTab");shell.Get<Slider>("LeadSeconds").Value=13;
        Click("Save");
        Check(agent.Options.Layout is {LeadSeconds:13} l&&l.Cards[5].Seconds==29&&l.Cards[5].Scope=="Codex","Apply reordered card and timing");
        Click("CardsTab");Click("DeleteCard");Click("Revert");Click("Save");
        Check(agent.Options.Layout!.Cards.Length==7,"Revert unsaved deletion");
        shell.Get<TextBox>("LineA").Text="{secret}";Click("Save");
        Check(agent.Options.Layout.Cards[0].Details=="{activity}","Invalid edit cannot overwrite saved layout");
        shell.Cleanup();
    }
}
