using System;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// Only GitHub's published release supplies the tag, news and download digest.
// The executable has an independent offline copy of this version's news.
[DataContract]
sealed class Release {
    public const string Page="https://github.com/ArabialNew/REVORA/releases/";
    const string Api="https://api.github.com/repos/ArabialNew/REVORA/releases/latest";
    const string FileName="REVORA-Launcher.exe";
    [DataContract] sealed class Asset {
        [DataMember(Name="name")] public string Name {get;set;}
        [DataMember(Name="digest")] public string Digest {get;set;}
        [DataMember(Name="size")] public long Size {get;set;}
    }
    [DataMember(Name="tag_name")] public string Tag {get;private set;}
    [DataMember(Name="published_at")] string published {get;set;}
    [DataMember(Name="name")] string title {get;set;}
    [DataMember(Name="body")] string body {get;set;}
    [DataMember(Name="assets")] Asset[] assets {get;set;}
    public string Hash {get{return assets[0].Digest.Substring(7);}}
    public long Size {get{return assets[0].Size;}}
    public string News {get{return Tag+"\n"+published.Substring(0,10)+"\n"+title+"\n"+body;}}
    public static int Number(string tag){
        var m=Regex.Match(tag??"", @"^v1\.0\.0-alpha\.([1-9][0-9]*)\z");
        int n;
        return m.Success && int.TryParse(m.Groups[1].Value,out n)?n:0;
    }
    public static async Task<Release> Latest(CancellationToken cancel){
        try {
            return await Task.Run(delegate {
                using(var client=new Client(cancel))
                using(var stream=client.OpenRead(Api)){
                    var item=(Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(stream);
                    if(item==null || Number(item.Tag)==0 || item.assets==null || item.assets.Length!=1
                        || item.assets[0]==null || item.assets[0].Name!=FileName || item.Size<=0
                        || !Regex.IsMatch(item.assets[0].Digest??"", @"^sha256:[a-f0-9]{64}\z")
                        || String.IsNullOrWhiteSpace(item.title) || String.IsNullOrWhiteSpace(item.body)
                        || item.body.Length>65536 || !Regex.IsMatch(item.published??"", @"^\d{4}-\d\d-\d\dT"))
                        return null;
                    return item;
                }
            },cancel);
        }catch(WebException e){
            if(e.Response!=null)e.Response.Dispose();
        }catch(SerializationException){}catch(IOException){}
        cancel.ThrowIfCancellationRequested();
        return null;
    }
    public void Download(string path,CancellationToken cancel,Action<long> received){
        // The URL is fixed by the validated tag; callers verify the release digest.
        using(var client=new Client(cancel))
        using(var input=client.OpenRead(Page+"download/"+Tag+"/"+FileName))
        using(var output=File.Create(path)){
            var buffer=new byte[65536];
            int count;
            while((count=input.Read(buffer,0,buffer.Length))>0){
                cancel.ThrowIfCancellationRequested();
                if(output.Position+count>Size)throw new InvalidDataException("Размер загрузки не совпадает с релизом.");
                output.Write(buffer,0,count);
                received(output.Position);
            }
            if(output.Position!=Size)throw new InvalidDataException("Загрузка прервалась. Повторите попытку.");
        }
    }
    sealed class Client:WebClient {
        readonly CancellationToken cancel;
        CancellationTokenRegistration registration;
        public Client(CancellationToken cancel){this.cancel=cancel;}
        protected override WebRequest GetWebRequest(Uri uri){
            cancel.ThrowIfCancellationRequested();
#if LAUNCHER_TEST
            string fixture=Environment.GetEnvironmentVariable("REVORA_TEST_RELEASE")??GameStore.Root;
            return base.GetWebRequest(new Uri(Path.Combine(fixture,Path.GetFileName(uri.LocalPath))));
#else
            var request=(HttpWebRequest)base.GetWebRequest(uri);
            // Both the metadata and the asset may change under the same game tag.
            request.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            request.Timeout=uri.Host=="api.github.com"?5000:10000;
            request.ReadWriteTimeout=request.Timeout*3;
            request.UserAgent="REVORA-Launcher/1.0";
            registration=cancel.Register(request.Abort);
            return request;
#endif
        }
        protected override void Dispose(bool disposing){
            if(disposing)registration.Dispose();
            base.Dispose(disposing);
        }
    }
}
