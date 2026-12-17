using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Threading;

// A launcher replacement may have the same game tag. Only a live GitHub release
// supplies the trusted digest; cached news is never used to authorize an EXE.
static class LauncherUpdate {
    public enum State { Current, Available, Ready }
    static readonly string Exe=typeof(LauncherUpdate).Assembly.Location;
    static readonly string Pending=Path.Combine(GameStore.Root,"launcher.pending");
    static readonly Lazy<string> LocalHash=new Lazy<string>(delegate{
        using(var file=File.OpenRead(Exe))return GameStore.Digest(file);
    });
    static void Discard(string path){
        try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    static void Verify(string path,Release release){
        using(var file=File.OpenRead(path)){
            if(file.Length!=release.Size || !string.Equals(GameStore.Digest(file),release.Hash,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Ошибка SHA-256. Повторите загрузку лаунчера.");
            file.Position=0;
            using(var zip=new ZipArchive(file,ZipArchiveMode.Read)){
                var manifest=zip.GetEntry("REVORA.manifest");
                if(manifest==null || manifest.Length>1048576 ||
                    FileVersionInfo.GetVersionInfo(path).ProductVersion!=release.Tag)
                    throw new InvalidDataException("Неверная версия лаунчера.");
                using(var reader=new StreamReader(manifest.Open()))
                    if(reader.ReadLine()!=release.Tag)throw new InvalidDataException("Версия игры не совпадает с релизом.");
            }
        }
    }
    public static State Inspect(Release release){
        if(Release.Number(release.Tag)<Release.Number(GameStore.BuildTag) ||
            Release.Number(release.Tag)<Release.Number(GameStore.Version))return State.Current;
        if(string.Equals(LocalHash.Value,release.Hash,StringComparison.OrdinalIgnoreCase)){
            Discard(Pending);
            return State.Current;
        }
        if(File.Exists(Pending)){
            try{Verify(Pending,release);return State.Ready;}
            catch(InvalidDataException){Discard(Pending);}
        }
        return State.Available;
    }
    // The verified game download already contains the new launcher.
    public static void KeepGameDownload(string path){
        try{Save(path);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    static void Save(string path){
        if(File.Exists(Pending))File.Replace(path,Pending,null);
        else File.Move(path,Pending);
    }
    public static void Download(Release release,CancellationToken token,Action<int> report){
        var part=Pending+".part";
        try{
            int last=0;
            release.Download(part,token,received=>{
                int percent=(int)Math.Min(99,100.0*received/release.Size);
                if(percent>last){last=percent;report(percent);}
            });
            token.ThrowIfCancellationRequested();
            Verify(part,release);
            token.ThrowIfCancellationRequested();
            Save(part);
        }finally{Discard(part);}
    }
    public static void Restart(Release release){
        if(Release.Number(release.Tag)<GameStore.RequiredVersion)
            throw new InvalidOperationException("Сначала проверьте обновления.");
        string id=Guid.NewGuid().ToString("N");
        string next=Exe+"."+id+".tmp",previous=Exe+"."+id+".old";
        try{
            // Copy beside the running EXE so Replace is atomic even across drives.
            File.Copy(Pending,next);
            Verify(next,release);
            File.Replace(next,Exe,previous,true);
            try{
                using(var current=Process.GetCurrentProcess())
                using(var child=Process.Start(new ProcessStartInfo(Exe,"--revora-restart "+current.Id+" "+id){
                    UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(Exe)
                })){
                    if(child==null)throw new IOException("Не удалось запустить новый лаунчер.");
                }
            }catch{
                File.Replace(previous,Exe,null,true);
                throw;
            }
            Discard(Pending);
        }finally{Discard(next);}
    }
    public static void FinishRestart(string[] args){
        int pid;Guid id;
        if(args.Length!=3 || args[0]!="--revora-restart" || !int.TryParse(args[1],out pid) ||
            pid<=0 || !Guid.TryParseExact(args[2],"N",out id))return;
        try{
            using(var parent=Process.GetProcessById(pid))
                if(!parent.WaitForExit(15000))return;
        }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){return;}
        Discard(Exe+"."+id.ToString("N")+".old");
    }
}
