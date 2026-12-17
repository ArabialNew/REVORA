using System;
using System.IO;
using System.Text;
using Microsoft.Win32;

sealed class Profile {
#if LAUNCHER_TEST
    internal static readonly string Key=@"Software\REVORA.LauncherTest."+Guid.NewGuid();
#else
    const string Key=@"Software\Mica Workshop\REVORA";
#endif
    const string NickKey="RoomNick_h560253845",ModeKey="WindowMode_h1881067946",WindowKey="WindowedMode_h1258603275";
    static readonly string Settings=Path.Combine(GameStore.Root,"launcher.ini");
    public bool Auto=true,Minimize=true,Sunset,Motion=true;
    public int Avatar;
    public long Seconds;
    public int Mode;
    public string Name="Водитель";
    public Profile(){
        if(File.Exists(Settings)){
            var lines=File.ReadAllLines(Settings);
            if(lines.Length>=3){
                Auto=lines[0]!="manual";Minimize=lines[1]!="stay";
                long.TryParse(lines[2],out Seconds);
                if(lines.Length>3)Sunset=lines[3]=="sunset";
                if(lines.Length>4)Motion=lines[4]!="reduced";
                if(lines.Length>5 && (!int.TryParse(lines[5],out Avatar) || Avatar<0 || Avatar>3))Avatar=0;
            }
        }
        ReadGame();
    }
    public void ReadGame(){
        Mode=0;
        using(var key=Registry.CurrentUser.OpenSubKey(Key)){
            if(key==null)return;
            var data=key.GetValue(NickKey) as byte[];
            if(data!=null && data.Length>1)Name=Encoding.UTF8.GetString(data).TrimEnd('\0');
            if(string.IsNullOrWhiteSpace(Name))Name="Водитель";
            Mode=Math.Max(0,Math.Min(3,(int)key.GetValue(ModeKey,0)));
        }
    }
    public static void ResetGameSettings(){
        if(GameStore.Running())throw new InvalidOperationException("Закройте игру и повторите переустановку.");
        using(var key=Registry.CurrentUser.OpenSubKey(Key,true)){
            if(key==null)return;
            foreach(string name in key.GetValueNames()){
                // PlayerPrefs shares this key with the nickname and Unity service identities.
                if(name.Equals(NickKey,StringComparison.OrdinalIgnoreCase) ||
                    name.IndexOf(".unity.services.authentication.",StringComparison.OrdinalIgnoreCase)>=0 ||
                    name.StartsWith("unity.",StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("unity_connect.",StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("UnityInstallationId_h",StringComparison.OrdinalIgnoreCase))continue;
                key.DeleteValue(name,false);
            }
        }
    }
    public static string NameError(string name){
        name=name.Trim();
        if(name.Length==0 || name.Length>16)return "Введите от 1 до 16 символов.";
        foreach(char c in name)if(char.IsSurrogate(c)||char.IsControl(c)||c=='<'||c=='>')
            return "Уберите эмодзи и символы < >.";
        return null;
    }
    public void SaveName(string name){
        name=name.Trim();
        var error=NameError(name);
        if(error!=null)throw new ArgumentException(error);
        if(GameStore.Running())throw new InvalidOperationException("Сначала закройте игру.");
        using(var key=Registry.CurrentUser.CreateSubKey(Key))
            key.SetValue(NickKey,Encoding.UTF8.GetBytes(name+"\0"),RegistryValueKind.Binary);
        Name=name;
    }
    public void SetMode(int mode){
        if(GameStore.Running())throw new InvalidOperationException("Сначала закройте игру.");
        using(var key=Registry.CurrentUser.CreateSubKey(Key)){
            if(mode!=3)key.SetValue(WindowKey,mode);
            key.SetValue(ModeKey,mode);
        }
        Mode=mode;
    }
    public void Save(){
        File.WriteAllLines(Settings,new[]{Auto?"auto":"manual",Minimize?"hide":"stay",Seconds.ToString(),
            Sunset?"sunset":"bay",Motion?"motion":"reduced",Avatar.ToString()});
    }
    public string TimeLabel(long session){
        var s=Seconds+session;
        if(s<60)return s+" сек. в игре";
        return (s>=3600?s/3600+" ч ":"")+(s/60)%60+" мин в игре";
    }
}
