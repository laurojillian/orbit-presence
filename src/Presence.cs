using System.IO.Pipes;
using System.Buffers.Binary;
namespace Orbit;
record Card(string Details,string State,string Icon);
record Snapshot(DesktopView Desktop,Stats Data,Card[] Cards,int Index,long Start,string Reason)
{
    public Card Current=>Cards[Index];
    public CodexLimits? Limits {get;init;}
    public string LimitStatus {get;init;}="";
    public CodexLimits VisibleLimits(Options opts)=>CodexLimits.Enabled(this,opts)&&Limits!=null?
        Limits.Current(DateTimeOffset.UtcNow.ToUnixTimeSeconds(),opts.LimitWindows):CodexLimits.Empty;
    public string StateLine(Options opts)=>VisibleLimits(opts).Line(Current.State,opts.LimitDisplay);
    public string[] LimitButtons(Options opts)=>VisibleLimits(opts).Buttons(opts.LimitDisplay);
}
static class Presence
{
    public static string Num(long n)=>n.ToString("N0",CultureInfo.GetCultureInfo("en-US"));
    public static string Short(long n)
    {
        foreach(var (f,u) in new[]{(1000000000L,"B"),(1000000L,"M"),(1000L,"k")})
            if(n>=f)return (n/(double)f).ToString("0.##",CultureInfo.InvariantCulture)+u;
        return n.ToString();
    }
    public static string ModelName(string label)=>label=="Standard"?"Default":label;
    public static string Friendly(string s)=>s.ToLowerInvariant() switch{
        "hoch"=>"High","sehr hoch" or "extra hoch" or "xhigh"=>"Extra High","mittel"=>"Medium","niedrig"=>"Low","erweitert"=>"Extended",
        "high"=>"High","medium"=>"Medium","low"=>"Low","schnell"=>"Fast","standard"=>"Standard","pro"=>"Pro","ultra"=>"Ultra","minimal"=>"Minimal",_=>s};
    public static string Join(params string[] parts)=>string.Join(" · ",parts.Where(x=>!string.IsNullOrWhiteSpace(x)));
    public static readonly Layout Default=Layout.Classic();
    public static Snapshot Build(DesktopView v,Stats d,Options o,long start,long elapsed,long idleAge=0,bool lead=false,long now=0)
    {
        bool code=v.Mode=="Codex";
        string reason=!v.Open?"ChatGPT is closed":v.Private?"Private chat":!v.Valid?"Mode unavailable":!v.Front&&!o.Background?"In the background":(code&&!o.Code||!code&&!o.Chat)?"Detection disabled":"";
        var info=code && o.Details ? ActivityInfo.Current(d,DateTime.UtcNow) : null;
        bool active=v.Busy||info?.Active==true;
        var layout=o.Layout??Default;
        bool quiet=!v.Front&&!active;
        bool idle=quiet&&(!layout.Smart||idleAge>=layout.IdleMinutes*60L);
        if(!o.Idle&&quiet&&reason=="")reason="Idle";
        if(reason==""&&quiet&&layout.Smart&&layout.HideMinutes>0&&idleAge>=layout.HideMinutes*60L)reason="Idle timeout";
        if(reason!="")return new(v,d,[new("No activity",reason,"idle")],0,0,reason);
        var icon=info?.Icon??(idle?"idle":active?"working":code?"codex":"chat");
        string details=info!=null?"Codex · "+info.Label:
            code?(active?"Working with Codex":idle?"Codex · Idle":"Using Codex"):
                 (active?"ChatGPT · Responding":idle?"ChatGPT · Idle":"Using ChatGPT");
        var seconds=Math.Max(0,(now==0?DateTimeOffset.UtcNow.ToUnixTimeSeconds():now)-start);
        Fields fields=new(v,d,o,details,icon,seconds);
        bool priority=info?.Icon is "waiting" or "completed" || info is {Active:false} || lead || layout.Smart&&idle;
        var (cards,i)=fields.Choose(layout,o,elapsed,priority);
        if(cards.Length==0)return new(v,d,[new("No activity","No matching cards","idle")],0,0,"No matching cards");
        return new(v,d,cards,i,start,"");
    }
    public static string ImageKey(Options o,string icon)=>!o.Art||!o.UrlOK?"":o.Animate&&o.ActualArt.Length>0?
        o.ActualArt+"/"+o.Theme.Asset(icon)+".gif":ActivityInfo.StaticIcon(icon);
    public static JsonObject Payload(Snapshot s,Options o)
    {
        if(s.Reason!="")throw new InvalidOperationException();
        var c=s.Current;
        var body=new JsonObject{["type"]=0,["details"]=c.Details,["state"]=s.StateLine(o)};
        var buttons=s.LimitButtons(o);
        if(buttons.Length>0){
            var list=new JsonArray();
            foreach(var label in buttons)list.Add(new JsonObject{["label"]=label,["url"]=CodexLimits.Help});
            body["buttons"]=list;
        }
        if(o.Timer&&s.Start>0)body["timestamps"]=new JsonObject{["start"]=s.Start};
        if(o.Art&&o.UrlOK){
            string key=ImageKey(o,c.Icon);
            body["assets"]=new JsonObject{["large_image"]=key,["large_text"]=s.Desktop.Mode+" Desktop"};
        }
        return body;
    }
}
sealed class Rpc:IDisposable
{
    readonly string prefix;
    readonly SemaphoreSlim guard=new(1,1);
    NamedPipeClientStream? pipe;
    readonly Distribution release;
    string previous="";
    readonly ActivityPacer pacer=new();
    string lastIcon="";
    public int NextCheckMs {get;private set;}=int.MaxValue;
    DateTime last=DateTime.MinValue,retry=DateTime.MinValue;
    public volatile string Status="Local preview";
    public volatile SentActivity? LastSent;
    public volatile string Artwork="No activity sent";
    public Rpc():this("discord-ipc-",Paths.Release){}
    internal Rpc(string name,Distribution build){prefix=name;release=build;}
    public static async Task Write(Stream stream,int opcode,byte[] msg,CancellationToken cancel)
    {
        var header=new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(header,opcode);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4),msg.Length);
        await stream.WriteAsync(header,cancel);
        await stream.WriteAsync(msg,cancel);await stream.FlushAsync(cancel);
    }
    public static async Task<(int,byte[])> Read(Stream s,CancellationToken cancel)
    {
        byte[] head=new byte[8];await s.ReadExactlyAsync(head,cancel);
        int len=BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(4));
        if(len<0||len>1024*1024)throw new IOException();
        byte[] b=new byte[len];await s.ReadExactlyAsync(b,cancel);
        return (BinaryPrimitives.ReadInt32LittleEndian(head),b);
    }
    async Task<JsonNode?> Wait(string? nonce,CancellationToken cancel)
    {
        while(true){
            var (opcode,data)=await Read(pipe!,cancel);
            if(opcode==3){await Write(pipe!,4,data,cancel);continue;}
            if(opcode==4)continue;
            if(opcode==2)throw new InvalidDataException();
            var j=JsonNode.Parse(data);
            if(j?["evt"]?.ToString()=="ERROR")throw new InvalidDataException();
            if(nonce==null?j?["evt"]?.ToString()=="READY":j?["nonce"]?.ToString()==nonce)return j?["data"];
        }
    }
    async Task Connect(string app,CancellationToken cancel)
    {
        for(int i=0;i<10;i++){
            var p=new NamedPipeClientStream(".",prefix+i,PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
            try{await p.ConnectAsync(70,cancel);pipe=p;break;}catch{p.Dispose();cancel.ThrowIfCancellationRequested();}
        }
        if(pipe==null)throw new IOException();
        await Write(pipe,0,JsonSerializer.SerializeToUtf8Bytes(new{v=1,client_id=app}),cancel);
        await Wait(null,cancel);
    }
    async Task<JsonNode?> Set(JsonObject? activity,CancellationToken cancel)
    {
        var nonce=Guid.NewGuid().ToString("N");
        var packet=new{cmd="SET_ACTIVITY",args=new{pid=Environment.ProcessId,activity},nonce};
        await Write(pipe!,1,JsonSerializer.SerializeToUtf8Bytes(packet),cancel);
        return await Wait(nonce,cancel);
    }
    void Drop(){LastSent=null;Artwork="No activity sent";pipe?.Dispose();pipe=null;previous="";last=DateTime.MinValue;}
    async Task Clear()
    {
        if(pipe!=null){
            try{using var cancel=new CancellationTokenSource(850);await Set(null,cancel.Token);}catch{}
            Drop();
        }
    }
    public async Task Sync(Snapshot s,Options o)
    {
        await guard.WaitAsync();
        try{
            NextCheckMs=int.MaxValue;
            if(!o.Share||!release.Configured||s.Reason!=""){
                await Clear();retry=DateTime.MinValue;
                Status=!o.Share||!release.Configured?"Local preview":s.Reason;return;
            }
            if(DateTime.UtcNow<retry)return;
            var payload=Presence.Payload(s,o);
            var signature=payload.ToJsonString();
            var age=(DateTime.UtcNow-last).TotalSeconds;
            if(pipe!=null&&pipe.IsConnected&&signature==previous&&age<45)return;
            bool changed=s.Current.Icon!=lastIcon;
            int delay=pacer.Delay(Environment.TickCount64,changed,changed&&s.Current.Icon is "completed" or "waiting" or "idle");
            if(delay>0){NextCheckMs=Math.Max(delay,80);return;}
            using var timeout=new CancellationTokenSource(3000);
            if(pipe==null||!pipe.IsConnected){Drop();Status="Connecting to Discord…";await Connect(release.ApplicationId,timeout.Token);}
            pacer.Record(Environment.TickCount64);
            var reply=await Set(payload,timeout.Token);
            var image=payload["assets"]?["large_image"]?.ToString();
            var received=(reply as JsonObject)?["assets"] as JsonObject;
            var echoed=received?["large_image"]?.ToString();
            Artwork=string.IsNullOrEmpty(image)?"Off":
                !image.StartsWith("https://",StringComparison.OrdinalIgnoreCase)?"Static image sent":
                echoed?.StartsWith("mp:",StringComparison.Ordinal)==true?"GIF accepted by Discord media proxy":
                "GIF link sent";
            LastSent=SentActivity.From(payload);
            previous=signature;lastIcon=s.Current.Icon;last=DateTime.UtcNow;Status="Connected to Discord";
        }catch(Exception e){
            Status=e is InvalidDataException?"Discord rejected the activity update":"Waiting for Discord Desktop";
            Drop();retry=DateTime.UtcNow.AddSeconds(12);
        }finally{guard.Release();}
    }
    public async Task Close(){await guard.WaitAsync();try{await Clear();}finally{guard.Release();}}
    public void Dispose()=>Drop();
}
