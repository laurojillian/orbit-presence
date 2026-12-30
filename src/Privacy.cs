namespace Orbit;
sealed record ProjectPolicy(string Target,string Alias="",bool Block=true){
    public bool Valid()=>!string.IsNullOrWhiteSpace(Target)&&Target.Length<=512&&!Target.Any(char.IsControl)
        &&Alias!=null&&Alias.Length<=48&&Codex.Clean(Alias)==Alias&&(Block||!string.IsNullOrWhiteSpace(Alias));
}
sealed record Privacy(bool Streamer=false,bool AutoStream=false,ProjectPolicy[]? Rules=null){
    public bool Valid()=>Rules==null||Rules.Length<=64&&Rules.All(x=>x!=null&&x.Valid())&&
        Rules.Select(x=>x.Target.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count()==Rules.Length;
    public string Resolve(DesktopView v,Stats d,Options opts,bool detected,out Options result){
        result=opts;
        if(Streamer||AutoStream&&detected)return "Streamer mode";
        if(v.Mode!="Codex"||Rules==null||Rules.Length==0)return "";
        if(!d.Ok||d.Id==""||d.WorkingDirectory==""&&d.Project=="")return "Checking project";
        ProjectPolicy? alias=null;
        foreach(var rule in Rules){
            if(!new Rule("Codex",rule.Target).Matches(v,d,0,DateTime.Now))continue;
            if(rule.Block)return "Blocked project";
            if(alias==null||rule.Target.Length>alias.Target.Length)alias=rule;
        }
        if(alias!=null&&opts.Alias=="")result=opts with{Alias=alias.Alias};
        return "";
    }
    public static bool Streaming(){
        foreach(var name in new[]{"obs64","obs32","obs","Streamlabs Desktop","Streamlabs OBS"}){
            try{
                var list=Process.GetProcessesByName(name);
                foreach(var proc in list)proc.Dispose();
                if(list.Length>0)return true;
            }catch{ return true; }
        }
        return false;
    }
}
sealed record SentActivity(string Details,string State,string Image,string Hover,long Timestamp,DateTime Acknowledged,string ButtonText=""){
    public static SentActivity From(JsonObject body)=>new(body["details"]?.ToString()??"",body["state"]?.ToString()??"",
        body["assets"]?["large_image"]?.ToString()??"",body["assets"]?["large_text"]?.ToString()??"",
        body["timestamps"]?["start"]?.GetValue<long>()??0,DateTime.Now,
        body["buttons"] is JsonArray buttons?string.Join(" · ",buttons.Select(b=>b?["label"]?.ToString())):"");
}

