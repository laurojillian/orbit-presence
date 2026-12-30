using System.Text.RegularExpressions;

namespace Orbit;

// A signal carries a fixed category only. Tool arguments are never echoed to disk or Discord.
readonly record struct Signal(string Key,DateTime Utc)
{
    public static Signal Read(string session)
    {
        if(!Guid.TryParseExact(session,"D",out var id)) return new("",default);
        try {
            var f=new FileInfo(Path.Combine(Paths.Signals,id+".txt"));
            if(f.Exists && f.Length is >0 and <32) {
                var key=File.ReadAllText(f.FullName);
                if(ActivityInfo.Known(key))return new(key,f.LastWriteTimeUtc);
            }
        } catch(IOException){} catch(UnauthorizedAccessException){}
        return new("",default);
    }
    public static Signal Latest()
    {
        try {
            if(Directory.Exists(Paths.Signals)){
                var last=new DirectoryInfo(Paths.Signals).EnumerateFiles("*.txt")
                    .Where(x=>x.Length is >0 and <32 && Guid.TryParseExact(x.Name[..^4],"D",out _))
                    .MaxBy(x=>x.LastWriteTimeUtc);
                if(last!=null)return Read(last.Name[..^4]);
            }
        } catch(IOException){} catch(UnauthorizedAccessException){}
        return new("",default);
    }
}

record ActivityInfo(string Label,string Icon,int Seconds=45,bool Active=true)
{
    // PostToolUse keeps short actions visible through the next Discord update.
    static readonly Dictionary<string,ActivityInfo> Events=new(){
        ["thinking"]=new("Thinking","thinking",18),
        ["waiting"]=new("Waiting for approval","waiting",90),
        ["edit"]=new("Editing files","editing"),
        ["search"]=new("Searching the web","searching"),
        ["command"]=new("Running a command","terminal"),
        ["test"]=new("Running tests","testing",150),
        ["debug"]=new("Debugging","debugging",120),
        ["image"]=new("Generating an image","image",150),
        ["agents"]=new("Running an agent","agents",120),
        ["compact"]=new("Compacting context","compact",90),
        ["tool"]=new("Using a tool","working",8),
        ["working"]=new("Working","working",3),
        ["done"]=new("Response complete","completed",15,false),
        ["interrupted"]=new("Interrupted","idle",7,false),
        ["after-edit"]=new("File edit finished","editing",3),
        ["after-search"]=new("Web search finished","searching",3),
        ["after-command"]=new("Command finished","terminal",3),
        ["after-test"]=new("Test run finished","testing",4),
        ["after-debug"]=new("Debug session ended","debugging",3),
        ["after-image"]=new("Image request finished","image",4),
        ["after-agents"]=new("Agent finished","agents",3),
        ["after-compact"]=new("Context compacted","compact",3)
    };
    public static readonly string[] Icons=new[]{"chat","codex","working","waiting","idle","trophy","flame","rocket","diamond","star","confetti"}
        .Concat(Events.Values.Select(v=>v.Icon)).Distinct().ToArray();
    public static string StaticIcon(string key)=>key switch{
        "chat" or "codex" or "waiting" or "idle"=>key,
        "completed"=>"codex",_=>"working"
    };
    public static bool Known(string key)=>key is "ready" or "ended" || Events.ContainsKey(key);
    public static string Describe(string key)=>Events.TryGetValue(key,out var a)?a.Label:
        key=="ready"?"Session started":key=="ended"?"Session ended":"No events yet";
    public static ActivityInfo? Current(Stats d,DateTime now)
    {
        if(!Events.TryGetValue(d.Hook,out var item))return null;
        var age=(now-d.LastHook).TotalSeconds;
        return age>=0 && age<item.Seconds ? item : null;
    }
    static string Command(string input)
    {
        // Only classify an explicit program and its leading subcommands, never arbitrary substrings.
        if(input.Length==0)return "command";
        var line=input.AsSpan(0,Math.Min(1024,input.Length)).TrimStart().ToString();
        if(line.StartsWith("& ",StringComparison.Ordinal))line=line[2..].TrimStart();
        int n=line.IndexOfAny(new[]{'\n','\r','|',';','&'});
        if(n>=0)line=line[..n];
        var args=Regex.Matches(line,"\"[^\"]*\"|'[^']*'|\\S+").Take(5)
            .Select(m=>m.Value.Trim('"','\'').ToLowerInvariant()).ToArray();
        if(args.Length==0)return "command";
        var exe=Path.GetFileName(args[0]);
        if(Path.GetExtension(exe) is ".exe" or ".cmd" or ".bat" or ".ps1")exe=Path.GetFileNameWithoutExtension(exe);
        bool python=exe=="py" || Regex.IsMatch(exe,@"^python(?:[0-9]+(?:\.[0-9]+)?)?$");
        string A(int i)=>i<args.Length?args[i]:"";
        if(exe is "pdb" or "pdb3" or "gdb" or "lldb" or "debugpy" or "windbg" or "cdb" or "dlv"
            || exe is "node" && (A(1)=="inspect"||A(1).StartsWith("--inspect"))
            || python && A(1)=="-m" && A(2) is "pdb" or "debugpy"
            || exe=="dotnet"&&A(1)=="dump"&&A(2)=="analyze")return "debug";
        if(exe is "pytest" or "py.test" or "jest" or "vitest" or "ctest" or "vstest" or "rspec" or "mocha" or "phpunit" or "invoke-pester"
            || exe is "dotnet" or "cargo" or "go" or "mvn" or "mvnw" or "gradle" or "gradlew" or "bun" or "deno" or "make" && A(1) is "test" or "vstest"
            || python && A(1)=="-m" && A(2) is "pytest" or "unittest"
            || exe is "npm" or "yarn" or "pnpm" && (A(1)=="test"||A(1)=="run"&&(A(2)=="test"||A(2).StartsWith("test:")))
            || exe=="node"&&A(1)=="--test"
            || exe is "npx" or "pnpm" or "yarn" or "bunx" && (A(1) is "jest" or "vitest" or "mocha" || A(1)=="playwright"&&A(2)=="test")) return "test";
        return "command";
    }
    public static string Tool(string key)
    {
        var name=key.ToLowerInvariant().Split("__",StringSplitOptions.RemoveEmptyEntries).LastOrDefault()??"";
        return name switch{
            "bash" or "shell" or "shell_command" or "exec_command" or "powershell"=>"command",
            "apply_patch" or "edit" or "write" or "edit_file" or "write_file" or "replace_in_file"=>"edit",
            "web_search" or "websearch" or "web_search_preview" or "search_web"=>"search",
            "run" when key.Contains("web__",StringComparison.OrdinalIgnoreCase)=>"search",
            "imagegen" or "image_gen" or "generate_image" or "image_generation"=>"image",
            "spawn_agent" or "wait_agent" or "agent"=>"agents",
            "run_tests" or "test_run"=>"test",
            "debug" or "start_debugging"=>"debug",
            _=>"tool"
        };
    }
    public static string Classify(string evt,string tool,JsonElement root)
    {
        if(evt is "PreToolUse" or "PostToolUse"){
            var category=Tool(tool);
            if(category=="command" && root.TryGetProperty("tool_input",out var input) && input.ValueKind==JsonValueKind.Object){
                foreach(var field in new[]{"command","cmd"})
                    if(input.TryGetProperty(field,out var c)&&c.ValueKind==JsonValueKind.String){
                        category=Command(c.GetString()??"");break;
                    }
            }
            if(evt=="PreToolUse")return category;
            return category=="tool"?"working":"after-"+category;
        }
        return evt switch{
            "PermissionRequest"=>"waiting","PreCompact"=>"compact","PostCompact"=>"after-compact",
            "UserPromptSubmit"=>"thinking","SubagentStart"=>"agents","SubagentStop"=>"after-agents",
            "Stop"=>"done","Interrupt"=>"interrupted","SessionEnd"=>"ended",_=>"ready"
        };
    }
}
