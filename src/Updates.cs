using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
namespace Orbit;

sealed record ReleaseId(Version Number,int? Beta){
    public const string CurrentTag="v0.9.2-beta.1";
    public static readonly ReleaseId Current=Parse(CurrentTag)!;
    public string Tag=>"v"+Number+(Beta is int n?"-beta."+n:"");
    public static ReleaseId? Parse(string? tag){
        if(tag==null||!Regex.IsMatch(tag,@"\Av[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}(-beta\.[1-9][0-9]{0,4})?\z"))return null;
        var parts=tag[1..].Split("-beta.");
        var id=new ReleaseId(Version.Parse(parts[0]),parts.Length>1?int.Parse(parts[1]):null);
        return id.Tag==tag?id:null;
    }
    public bool Newer(ReleaseId other)=>Number>other.Number||Number==other.Number&&(Beta??int.MaxValue)>(other.Beta??int.MaxValue);
}
sealed record BetaRelease(ReleaseId Id,long Size,string Notes);
static class Updates{
    public const string Repo="laurojillian/orbit-presence",Site="https://github.com/"+Repo;
    public const string Binary="OrbitPresence.exe",Signature="OrbitPresence.exe.sig";
    const string Key="MIIBojANBgkqhkiG9w0BAQEFAAOCAY8AMIIBigKCAYEAwqrJklxDp+uu561Oidft8vP82DDG5MPpI8wqfbmJCoZm6Yj4C4hh2AftLXS6e6Tl/OxvOUsCwRdvQMg99OXYC4ArfowpW36A7evm26m8En68+2ZbxKRdIa8EOJkXzz39b8YVop9No5tDqmp1SDmJ+JloLeIswrFIQB6iySbGwk4aYUQO4Sx0/CwfC2bcQXCKYBMswMrCINxTRj4dzUK1z00N1UeBGFuDV9zQwcET5EghSXalKbNRSP5mWSQZdNLe81mZXwCGeOyi5o6C+wo+5zb2g6A2R9ZtppP0HwMQX5OZqOxQhnsnpbBXBNsuDwYywxdu3BOEqqbM2QdMByLdcsHoRE4vlht5/eENDrKj6hOAf9rRkk4TX9n5x8p/Ilsh3eRoO601wLYc0mBpS0wDpSQ/1he/jRhOtCMn1PJKb30KfQaGUm5vPlsyAvkQgZB39KCxUyuC1WmcFoSQFNbtUsP6p+cV2M8yEEYJYETtLuYcU+XK/J5XAGFKbtjzvvSFAgMBAAE=";
    const long Limit=300L*1024*1024;
    static readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false});
    public static BetaRelease? Select(string json,bool beta){
        using var doc=JsonDocument.Parse(json);
        BetaRelease? best=null;
        foreach(var row in doc.RootElement.EnumerateArray()){
            if(row.GetProperty("draft").GetBoolean())continue;
            var id=ReleaseId.Parse(row.GetProperty("tag_name").GetString());
            if(id==null||id.Beta.HasValue!=row.GetProperty("prerelease").GetBoolean()||!beta&&id.Beta.HasValue||
                !id.Newer(best?.Id??ReleaseId.Current))continue;
            long Asset(string name)=>row.GetProperty("assets").EnumerateArray()
                .Where(x=>x.GetProperty("name").GetString()==name&&x.GetProperty("state").GetString()=="uploaded")
                .Select(x=>x.GetProperty("size").GetInt64()).SingleOrDefault();
            var size=Asset(Binary);
            if(size is <=0 or >Limit||Asset(Signature)!=384)continue;
            var notes=row.TryGetProperty("body",out var body)?body.GetString()??"":"";
            best=new(id,size,notes.Length<=1800?notes:notes[..1800]+"…");
        }
        return best;
    }
    static async Task<long> Transfer(Uri uri,Stream dest,long limit,CancellationToken cancel,Action<long>? progress=null,HttpClient? transport=null){
        for(int i=0;i<5;i++){
            if(uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo!=""||
               uri.Host is not ("api.github.com" or "github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
                throw new InvalidDataException("Unexpected update host.");
            using var request=new HttpRequestMessage(HttpMethod.Get,uri);
            request.Headers.UserAgent.ParseAdd("OrbitPresence/"+ReleaseId.Current.Tag[1..]);
            using var response=await (transport??client).SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancel).ConfigureAwait(false);
            if((int)response.StatusCode is >=300 and <400&&response.Headers.Location is {} location){
                uri=new Uri(uri,location);continue;
            }
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength>limit)throw new InvalidDataException();
            await using var source=await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
            var buffer=new byte[81920];long received=0;int n;
            while((n=await source.ReadAsync(buffer,cancel).ConfigureAwait(false))!=0){
                received+=n;
                if(received>limit)throw new InvalidDataException();
                await dest.WriteAsync(buffer.AsMemory(0,n),cancel).ConfigureAwait(false);
                progress?.Invoke(received);
            }
            return received;
        }
        throw new InvalidDataException();
    }
    public static async Task<BetaRelease?> Check(bool beta,CancellationToken token){
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(25));
        using var data=new MemoryStream();
        await Transfer(new("https://api.github.com/repos/"+Repo+"/releases?per_page=50"),data,4*1024*1024,timeout.Token).ConfigureAwait(false);
        return Select(Encoding.UTF8.GetString(data.ToArray()),beta);
    }
    public static bool Verify(Stream file,byte[] signature,ReleaseId id,string publicKey=Key){
        if(signature.Length!=384)return false;
        using var rsa=RSA.Create();
        rsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey),out _);
        var message=Encoding.ASCII.GetBytes("OrbitPresence\n"+id.Tag+"\n"+Convert.ToHexString(SHA256.HashData(file))+"\n");
        return rsa.VerifyData(message,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pss);
    }
    public static string Staging=>Path.Combine(Paths.Home,"Updates");
    public static Task<string> Stage(BetaRelease release,IProgress<int> progress,CancellationToken cancel){
        if(!release.Id.Newer(ReleaseId.Current))throw new InvalidDataException();
        return Download(release,progress,cancel,client);
    }
    internal static async Task<string> Download(BetaRelease release,IProgress<int> progress,CancellationToken cancel,HttpClient transport){
        if(release.Size is <=0 or >Limit)throw new InvalidDataException();
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(TimeSpan.FromMinutes(8));
        string prefix=Site+"/releases/download/"+release.Id.Tag+"/";
        using var sig=new MemoryStream();
        await Transfer(new(prefix+Signature),sig,384,timeout.Token,transport:transport).ConfigureAwait(false);
        Directory.CreateDirectory(Staging);
        string file=Path.Combine(Staging,"pending.exe");
        string temp=Path.Combine(Staging,Guid.NewGuid().ToString("N")+".part");
        try{
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                int last=-1;
                long bytes=await Transfer(new(prefix+Binary),output,release.Size,timeout.Token,n=>{
                    int percent=(int)(100*n/release.Size);
                    if(percent!=last){last=percent;progress.Report(percent);}
                },transport).ConfigureAwait(false);
                output.Position=0;
                if(bytes!=release.Size||!Verify(output,sig.ToArray(),release.Id))throw new CryptographicException();
            }
            File.Move(temp,file,true);
            File.WriteAllBytes(Path.Combine(Staging,Signature),sig.ToArray());
            return file;
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
