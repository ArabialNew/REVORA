using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

enum UpdateAction { Check, News, Install, Reinstall }
enum GameStatus { Available, Ready, Offline, Running }

static class GameStore {
    static readonly string Bundle=typeof(GameStore).Assembly.Location;
    public static string BuildTag {get;private set;}
    // A failed check or a cancelled download must not make an older game playable.
    public static int RequiredVersion {get;private set;}
    static GameStore(){
        BuildTag=FileVersionInfo.GetVersionInfo(Bundle).ProductVersion;
        RequiredVersion=Release.Number(BuildTag);
    }
    public static void RememberVersion(int number){RequiredVersion=Math.Max(RequiredVersion,number);}
    public static bool UpdateRequired {get{return Installed && Release.Number(Version)<RequiredVersion;}}
#if LAUNCHER_TEST
    internal static void SimulateOlderBundle(string version){BuildTag=version;RequiredVersion=Release.Number(version);}
    internal static readonly string Root=Path.Combine(Path.GetTempPath(),"REVORA.Tests","LauncherTest-"+Guid.NewGuid());
#else
    internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"REVORA");
#endif
    public static readonly string Game=Path.Combine(Root,"Game");
    static readonly string Old=Path.Combine(Root,"previous"),Stage=Path.Combine(Root,"incoming");
    static readonly string Exe=Path.Combine(Game,"REVORA.exe"),Zip=Path.Combine(Root,"download.part");
    static string Marker(string path){return Path.Combine(path,".revora-version");}
    public static bool Installed {get{return File.Exists(Exe) && File.Exists(Marker(Game));}}
    public static string Version {get{return File.Exists(Marker(Game))?File.ReadAllText(Marker(Game)).Trim().Split(' ')[0]:"";}}
    public static void Initialize(){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        Directory.CreateDirectory(Root);
        if(!Directory.Exists(Game) && File.Exists(Marker(Old)))Directory.Move(Old,Game);
    }
    public static void OpenFolder(){Process.Start(Game);}
    public static Process Play(){
        if(UpdateRequired)throw new InvalidOperationException("Перед запуском обновите игру.");
        if(Running())throw new InvalidOperationException("Игра уже запущена");
        return Process.Start(new ProcessStartInfo(Exe){WorkingDirectory=Game});
    }
    public static bool Running(){return Process.GetProcessesByName("REVORA").Length!=0;}
    public static string CachedNews {get{return Path.Combine(Root,"news.txt");}}
    public static async Task<GameStatus> Update(Release latest,UpdateAction action,bool auto,Action<string,double> progress,CancellationToken cancel){
        cancel.ThrowIfCancellationRequested();
        bool reinstall=action==UpdateAction.Reinstall;
        bool requested=action==UpdateAction.Install || reinstall;
        bool download=latest!=null && Release.Number(latest.Tag)>Release.Number(BuildTag);
        string tag=download?latest.Tag:BuildTag;
        int target=Release.Number(tag);
        RememberVersion(target);
        int current=Release.Number(Version);
        if(current<RequiredVersion && target<RequiredVersion)return GameStatus.Offline;
        if(!reinstall && Installed && current>=RequiredVersion)
            return latest==null?GameStatus.Offline:GameStatus.Ready;
        if(!requested && (!Installed || !auto || action==UpdateAction.News))
            return latest==null?GameStatus.Offline:GameStatus.Available;
        if(current>target)throw new IOException("Для переустановки этой версии нужен более свежий лаунчер.");
        if(Running())return GameStatus.Running;
        if(Directory.Exists(Game) && !File.Exists(Marker(Game)))throw new IOException("Папка уже занята: "+Game);
        progress(download?"Подключаемся к GitHub…":"Подготовка файлов…",0);
        try {
            if(download){
                var timer=Stopwatch.StartNew();
                long last=0;
                IProgress<long> report=new Progress<long>(received=>{
                    double rate=received*1000.0/Math.Max(1,timer.ElapsedMilliseconds);
                    double seconds=Math.Ceiling((latest.Size-received)/rate);
                    string eta=seconds<=0?"":seconds<60?"   •   ещё "+seconds+" с":"   •   ещё "+Math.Ceiling(seconds/60)+" мин";
                    progress(String.Format("{0:F1} из {1:F1} МБ   •   {2:F1} МБ/с",received/1048576.0,latest.Size/1048576.0,rate/1048576.0)+eta,
                        Math.Min(.999,(double)received/latest.Size));
                });
                await Task.Run(()=>latest.Download(Zip,cancel,received=>{
                    if(timer.ElapsedMilliseconds-last<120)return;
                    last=timer.ElapsedMilliseconds;
                    report.Report(received);
                }),cancel);
            }
            cancel.ThrowIfCancellationRequested();
            progress("Проверяем и распаковываем файлы игры…",-2);
            await Task.Run(()=>Extract(download?Zip:Bundle,tag,download?latest.Hash:null,cancel),cancel);
            cancel.ThrowIfCancellationRequested();
            progress("Завершаем установку…",1);
            await Task.Run(delegate {
                ReplaceGame();
                if(reinstall)Profile.ResetGameSettings();
                if(download)LauncherUpdate.KeepGameDownload(Zip);
            });
            return GameStatus.Ready;
        }catch(WebException){cancel.ThrowIfCancellationRequested();throw;}
        catch(IOException){cancel.ThrowIfCancellationRequested();throw;}
        finally{
            ClearManaged(Stage);
            if(download)try{File.Delete(Zip);}catch(IOException){}
        }
    }
    static void ClearManaged(string path){
        if(!Directory.Exists(path))return;
        if(!File.Exists(Marker(path)) || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Проверьте папку "+path);
        Directory.Delete(path,true);
    }
    internal static string Digest(Stream stream){
        using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","");
    }
    static void Extract(string package,string tag,string digest,CancellationToken cancel){
        ClearManaged(Stage);
        Directory.CreateDirectory(Stage);
        File.WriteAllText(Marker(Stage),tag);
        using(var file=File.OpenRead(package)){
            if(digest!=null && !String.Equals(Digest(file),digest,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Ошибка SHA-256. Повторите загрузку.");
            file.Position=0;
            using(var zip=new ZipArchive(file,ZipArchiveMode.Read)){
                var manifest=zip.GetEntry("REVORA.manifest");
                if(manifest==null || manifest.Length>1048576)throw new InvalidDataException("Нет списка файлов игры.");
                var entries=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                using(var reader=new StreamReader(manifest.Open())){
                    if(reader.ReadLine()!=tag)throw new InvalidDataException("Версия игры не совпадает с релизом.");
                    string row;
                    while((row=reader.ReadLine())!=null){
                        if(row.Length<66 || row[64]!=' ')throw new InvalidDataException("Повреждён список файлов игры.");
                        entries.Add(row.Substring(65),row.Substring(0,64));
                    }
                }
                foreach(var entry in zip.Entries){
                    cancel.ThrowIfCancellationRequested();
                    if(entry==manifest)continue;
                    string name=entry.FullName,expected;
                    string target=Path.GetFullPath(Path.Combine(Stage,name));
                    if(!target.StartsWith(Stage+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)
                        || name.Contains(":") || !entries.TryGetValue(name,out expected))
                        throw new InvalidDataException("Недопустимый файл в архиве игры.");
                    entries.Remove(name);
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                        using(var source=entry.Open())source.CopyTo(output);
                        output.Position=0;
                        if(Digest(output)!=expected)throw new InvalidDataException("Ошибка SHA-256: "+name);
                    }
                }
                if(entries.Count!=0)throw new InvalidDataException("Архив игры неполный.");
            }
        }
        foreach(string name in new[]{"REVORA.exe","UnityPlayer.dll",@"REVORA_Data\data.unity3d",@"REVORA_Data\Managed\Assembly-CSharp.dll"})
            if(!File.Exists(Path.Combine(Stage,name)))throw new InvalidDataException("Архив игры неполный.");
    }
    static void ReplaceGame(){
        if(Running())throw new IOException("Закройте игру и повторите обновление");
        ClearManaged(Old);
        if(Directory.Exists(Game))Directory.Move(Game,Old);
        try{Directory.Move(Stage,Game);}
        catch{if(Directory.Exists(Old))Directory.Move(Old,Game);throw;}
        ClearManaged(Old);
    }
}
