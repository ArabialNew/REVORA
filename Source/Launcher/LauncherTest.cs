using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shell;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using System.Diagnostics;
using Microsoft.Win32;

static class LauncherTest {
    static Launcher window;
    static Canvas Layout {get{return (Canvas)((Viewbox)window.Content).Child;}}
    static Button Item(string name){return (Button)Layout.FindName(name);}
    static TextBlock Text(string name){return (TextBlock)Layout.FindName(name);}
    static TranslateTransform Indicator(string name){return (TranslateTransform)((Border)Layout.FindName(name)).RenderTransform;}
    static void CheckLayout(){
        if(((SolidColorBrush)Layout.Resources["Accent"]).Color!=Color.FromRgb(0x97,0xA0,0xBD)
            || ((SolidColorBrush)Layout.Background).Color!=Color.FromRgb(0x0A,0x0E,0x18)
            || TextOptions.GetTextRenderingMode(Layout)==TextRenderingMode.Aliased)throw new Exception("Launcher branding");
        var font=(FontFamily)Layout.Resources["Sans"];
        foreach(var weight in new[]{FontWeights.Normal,FontWeights.Medium,FontWeights.Bold}){
            GlyphTypeface glyphs;
            if(!new Typeface(font,FontStyles.Normal,weight,FontStretches.Normal).TryGetGlyphTypeface(out glyphs)
                || !glyphs.FamilyNames.Values.Contains("Google Sans") || glyphs.Weight!=weight
                || !glyphs.CharacterToGlyphMap.ContainsKey('Я'))throw new Exception("Font: "+weight);
        }
        double y=216;
        foreach(string name in new[]{"Home","Profile","News","Downloads","Settings"}){
            var pos=Item(name).TranslatePoint(new Point(),Layout);
            if(Math.Abs(pos.Y-y)>.1 || Math.Abs(pos.X-24)>.1)throw new Exception("Rail: "+name);
            y+=56;
        }
        var top=Item("Pilot").TranslatePoint(new Point(),Layout);
        var bottom=Item("OpenFolder").TranslatePoint(new Point(),Layout);
        var clip=(RectangleGeometry)Layout.Clip;
        var radius=(CornerRadius)Layout.Resources["ControlRadius"];
        var chrome=WindowChrome.GetWindowChrome(window);
        double scale=Math.Min(window.Width/Layout.Width,window.Height/Layout.Height);
        if(top.X!=24 || top.Y!=top.X || bottom.X!=top.X || Layout.Height-bottom.Y-Item("OpenFolder").ActualHeight!=bottom.X
            || clip.RadiusX!=radius.TopLeft || clip.RadiusY!=radius.TopLeft)throw new Exception("Window geometry");
        if(chrome==null || Math.Abs(chrome.CornerRadius.TopLeft-2*clip.RadiusX*scale)>.001
            || chrome.CornerRadius!=new CornerRadius(chrome.CornerRadius.TopLeft))
            throw new Exception("Native corner diameter does not match the scaled canvas clip");
        Console.WriteLine("Google Sans 400/500/700, window corners, rail and equal insets OK");
    }
    static async Task Choices(){
        Item("Home").Focus();
        Item("Home").MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
        if(!Item("Play").IsKeyboardFocused)throw new Exception("Tab from the rail did not reach Play");
        Click("Manage");await Wait();
        var highlight=Indicator("ModeChoice");
        Click("Mode3");await Task.Delay(60);
        double x=highlight.X;
        Click("Mode1");
        if(SystemParameters.ClientAreaAnimation && Math.Abs(highlight.X-x)>.1)throw new Exception("Mode retarget jumped");
        await Wait();
        if(Math.Abs(highlight.X-Item("Mode1").Width)>.1)throw new Exception("Mode indicator");
        Item("Mode1").Focus();
        Press(Key.Right);
        if(!Item("Mode2").IsKeyboardFocused)throw new Exception("Mode arrow");
        Press(Key.Down);
        var box=(CheckBox)Layout.FindName("Behavior");
        if(!box.IsKeyboardFocused)throw new Exception("Settings arrow");
        Toggle("Behavior");await Task.Delay(52);Toggle("Behavior");
        Click("Mode3");
        if(SystemParameters.ClientAreaAnimation){
            Toggle("Motion");
            if(new Profile().Motion || highlight.HasAnimatedProperties || highlight.X!=3*Item("Mode").Width)
                throw new Exception("Reduced motion failed to settle pending input");
            Click("Home");
            if(Indicator("Selector").Y!=216 || Item("Mode").IsVisible || Item("Back").IsVisible)
                throw new Exception("Reduced motion still transitioning");
            Click("Settings");Toggle("Motion");
        }
        Click("Mode2");await Wait();
        var thumb=(FrameworkElement)box.Template.FindName("Thumb",box);
        if(((TranslateTransform)thumb.RenderTransform).X!=0 || new Profile().Minimize)throw new Exception("Toggle reversal");
        Click("Home");await Wait();
        var sunset=(Image)Layout.FindName("Sunset");
        Click("Scenery");await Wait();
        if(!new Profile().Sunset || sunset.Opacity!=1 || Text("SceneName").Text!="Sunset" ||
            (string)Item("Scenery").ToolTip!="Сменить фон на Night")throw new Exception("Scenery persistence");
        Capture("sunset");
        Click("Settings");await Wait();Capture("sunset-settings");Press(Key.Escape);
        Click("Scenery");await Task.Delay(64);
        var before=sunset.Opacity;
        Click("Scenery");
        if(SystemParameters.ClientAreaAnimation && Math.Abs(before-sunset.Opacity)>.01)throw new Exception("Scenery reversal");
        Click("Scenery");await Wait();
        if(new Profile().Sunset || sunset.Opacity!=0 || Text("SceneName").Text!="Night" ||
            (string)Item("Scenery").ToolTip!="Сменить фон на Sunset")throw new Exception("Scenery restore");
        Console.WriteLine("Mode, keyboard rows, toggle reversal, motion preference and both backgrounds OK");
    }
    const string PlayerId="test.default.unity.services.authentication.player_id_h1";
    static readonly string[] GameSettings={
        "VideoPreset_h184909585","Screenmanager Resolution Width_h182942802","UnitySelectMonitor_h17969598",
        "Volume_h3158011725","Sensitivity_h1","TuneStage_h3603354283","G90.2.0_h1200770249","Map_h193446873"
    };
    static void SeedSettings(Profile profile){
        profile.SaveName("Гонщик");
        profile.SetMode(2);
        using(var key=Registry.CurrentUser.OpenSubKey(Profile.Key,true)){
            key.SetValue(PlayerId,"test-player");
            foreach(var setting in GameSettings)key.SetValue(setting,1);
        }
    }
    static void CheckSettings(bool reset){
        var profile=new Profile();
        if(profile.Mode!=(reset?0:2) || profile.Name!="Гонщик" || profile.Seconds!=123)
            throw new Exception("Unexpected screen mode or lost profile");
        using(var key=Registry.CurrentUser.OpenSubKey(Profile.Key)){
            if((string)key.GetValue(PlayerId)!="test-player" || key.ValueCount!=(reset?2:GameSettings.Length+4))
                throw new Exception("Unexpected PlayerPrefs after install, cancellation or reinstall");
        }
    }
    static void WriteRelease(string hash,long size,string tag=null){
        File.WriteAllText(Path.Combine(GameStore.Root,"latest"),
            "{\"tag_name\":\""+(tag??FileVersionInfo.GetVersionInfo(typeof(LauncherTest).Assembly.Location).ProductVersion)+
            "\",\"name\":\"REVORA\",\"published_at\":\"2026-12-17T00:00:00Z\",\"body\":\"Новости тестового выпуска\","+
            "\"assets\":[{\"name\":\"REVORA-Launcher.exe\",\"size\":"+size+",\"digest\":\"sha256:"+hash+"\"}]}");
    }
    static void WriteBundleRelease(string path){
        using(var file=File.OpenRead(path))WriteRelease(GameStore.Digest(file).ToLowerInvariant(),file.Length);
    }
    static string NewLauncher(){
        // Change only the test EXE's digest, keeping the same version and game payload.
        string path=Path.Combine(GameStore.Root,"REVORA-Launcher.exe");
        File.Copy(typeof(LauncherTest).Assembly.Location,path,true);
        using(var file=File.Open(path,FileMode.Append))file.WriteByte(0);
        WriteBundleRelease(path);
        return path;
    }
    static int SwapChild(string[] args,string location){
        string dir=Path.GetDirectoryName(location);
        if(!dir.StartsWith(Path.Combine(Path.GetTempPath(),"REVORA.Tests","LauncherTest-")))return 1;
        if(args.Length==3 && args[0]=="--revora-restart"){
            LauncherUpdate.FinishRestart(args);
            using(var signal=EventWaitHandle.OpenExisting(@"Local\REVORA."+Path.GetFileName(dir)))signal.Set();
            return 0;
        }
        GameStore.Initialize();
        try{
            Environment.SetEnvironmentVariable("REVORA_TEST_RELEASE",GameStore.Root);
            NewLauncher();
            var release=Release.Latest(CancellationToken.None).GetAwaiter().GetResult();
            LauncherUpdate.Download(release,CancellationToken.None,delegate{});
            LauncherUpdate.Restart(release);
            return 0;
        }finally{Directory.Delete(GameStore.Root,true);}
    }
    static void TestSwap(){
        string path=Path.Combine(GameStore.Root,"LauncherSwapTest.exe");
        File.Copy(typeof(LauncherTest).Assembly.Location,path);
        long size=new FileInfo(path).Length;
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\REVORA."+Path.GetFileName(GameStore.Root)))
        using(var child=Process.Start(new ProcessStartInfo(path){UseShellExecute=false,CreateNoWindow=true})){
            if(!child.WaitForExit(30000) || child.ExitCode!=0 || !signal.WaitOne(20000) ||
                new FileInfo(path).Length!=size+1 || Directory.GetFiles(GameStore.Root,"*.old").Length!=0)
                throw new Exception("In-place launcher restart failed");
        }
        Console.WriteLine("Running EXE replaced, restarted and cleaned up under the same game tag OK");
    }
    static async Task CheckLauncherUpdate(){
        string pending=Path.Combine(GameStore.Root,"launcher.pending");
        string remote=NewLauncher();
        Click("Home");Press(Key.F5);await Wait();
        if(GameStore.UpdateRequired || Text("PlayText").Text!="Играть" || !Item("RestartLauncher").IsVisible ||
            (string)Item("RestartLauncher").Content!="Обновить лаунчер")throw new Exception("Launcher-only update");
        Click("RestartLauncher");
        if(!Item("Play").IsEnabled || Item("Check").IsEnabled)throw new Exception("Launcher transfer blocked the game or allowed simultaneous updates");
        Click("RestartLauncher");await Wait();
        if(File.Exists(pending) || File.Exists(pending+".part") || (string)Item("RestartLauncher").Content!="Обновить лаунчер")
            throw new Exception("Launcher cancellation");
        Click("RestartLauncher");await Wait();
        if((string)Item("RestartLauncher").Content!="Перезапустить лаунчер" || Text("PlayText").Text!="Играть")
            throw new Exception("Launcher download: "+Text("Feedback").Text);
        Capture("restart");
        Click("Profile");Click("Avatar1");Click("RestartLauncher");await Wait();
        if(!Item("Save").IsEnabled || !Text("Feedback").Text.Contains("профиля"))throw new Exception("Restart lost the unsaved profile");
        Click("Discard");Click("Home");
        File.WriteAllText(pending,"changed after verification");
        Click("RestartLauncher");await Wait();
        if((string)Item("RestartLauncher").Content!="Обновить лаунчер" || !Text("Feedback").Text.Contains("SHA-256"))
            throw new Exception("Changed launcher was accepted");
        // A subsequent replacement under the exact same tag should download automatically.
        using(var file=File.Open(remote,FileMode.Append))file.WriteByte(1);
        WriteBundleRelease(remote);
        Click("Settings");Toggle("Automatic");Click("Home");
        Press(Key.F5);await Wait();
        if((string)Item("RestartLauncher").Content!="Перезапустить лаунчер" || !File.Exists(pending) ||
            new FileInfo(pending).Length!=new FileInfo(remote).Length)throw new Exception("Automatic launcher download");
        File.Delete(remote);
        File.Delete(Path.Combine(GameStore.Root,"latest"));
        Press(Key.F5);await Wait();
        if(Text("Status").Text!="Не удалось проверить обновления" || !Item("RestartLauncher").IsEnabled ||
            (string)Item("RestartLauncher").Content!="Перезапустить лаунчер" || !Item("Play").IsEnabled ||
            Text("Status").ActualHeight>Item("Transfer").ActualHeight ||
            Canvas.GetLeft(Item("Transfer"))+Item("Transfer").ActualWidth>Canvas.GetLeft(Item("RestartLauncher"))-8)
            throw new Exception("Offline status and prepared update");
        Capture("restart-offline");
        Console.WriteLine("Manual and automatic same-tag update, cancel, draft, tampering and offline restart button OK");
    }
    static void CheckUpdateRequired(){
        if(!GameStore.UpdateRequired || !Item("Play").IsEnabled || Text("PlayText").Text!="Обновить" ||
            (string)Item("Check").Content!="Обновить игру" || Item("LaunchInstalled").IsEnabled ||
            Item("LaunchInstalled").Visibility!=Visibility.Collapsed)
            throw new Exception("Outdated game can be launched: "+Text("Status").Text);
    }
    static async Task CachedUpdate(string manifest){
        string tag=GameStore.BuildTag;
        WriteRelease(new string('0',64),1,"v1.0.0-alpha."+(Release.Number(tag)+1));
        Click("News");Press(Key.F5);await Wait();
        CheckUpdateRequired();
        File.Delete(manifest);
        // Simulate reopening the launcher offline, with only the saved release available.
        var first=window;
        GameStore.SimulateOlderBundle(tag);
        window=new Launcher{WindowStartupLocation=WindowStartupLocation.Manual,Left=-5000,Top=0,ShowInTaskbar=false};
        try{
            window.Show();await Wait();
            CheckUpdateRequired();
            Click("Play");await Wait();
            CheckUpdateRequired();
            if(Text("Status").Text!="Не удалось проверить обновления" || GameStore.Version!=tag)
                throw new Exception("Offline cache allowed an obsolete installation");
        }finally{window.Close();window=first;}
        Console.WriteLine("News refresh and offline restart enforce the cached update OK");
    }
    static async Task ManualAndOffline(){
        var marker=Path.Combine(GameStore.Game,".revora-version");
        string version=File.ReadAllText(marker);
        string older="v1.0.0-alpha."+(Release.Number(version)-1);
        File.WriteAllText(marker,older);
        Click("Transfer");Press(Key.F5);await Wait();
        if(GameStore.Version!=older)throw new Exception("Manual mode installed without confirmation");
        CheckUpdateRequired();
        Click("Home");await Wait();Capture("update");
        Click("Play");Click("Cancel");await Wait();
        if(GameStore.Version!=older)throw new Exception("Cancelled update changed the game");
        CheckUpdateRequired();
        Click("Home");Item("Home").Focus();Press(Key.Enter);await Wait();
        if(File.ReadAllText(marker)!=version || new Profile().Mode!=2 || Text("PlayText").Text!="Играть" ||
            !Item("LaunchInstalled").IsEnabled)throw new Exception("Manual update via Enter");
        var fixture=Environment.GetEnvironmentVariable("REVORA_TEST_RELEASE");
        try{
            Environment.SetEnvironmentVariable("REVORA_TEST_RELEASE",GameStore.Root);
            string manifest=Path.Combine(GameStore.Root,"latest");
            string remote=Path.Combine(GameStore.Root,"REVORA-Launcher.exe");
            File.WriteAllText(remote,"damaged");
            WriteRelease(new string('0',64),new FileInfo(remote).Length);
            GameStore.SimulateOlderBundle("v1.0.0-alpha.1");
            Press(Key.F5);await Wait();
            Click("Repair");Click("ConfirmRepair");await Wait();
            if(!Text("Speed").Text.Contains("SHA-256") || File.ReadAllText(marker)!=version || new Profile().Mode!=2 ||
                File.Exists(Path.Combine(GameStore.Root,"download.part")))throw new Exception("Bad archive replaced installation");
            File.WriteAllText(marker,"v1.0.0-alpha.1");
            Press(Key.F5);await Wait();
            CheckUpdateRequired();
            Click("Check");await Wait();
            if(!Text("Speed").Text.Contains("SHA-256"))throw new Exception("Corrupt update");
            CheckUpdateRequired();
            File.Delete(remote);
            File.Delete(manifest);
            Press(Key.F5);await Wait();
            CheckUpdateRequired();
            if(Text("Status").Text!="Не удалось проверить обновления")throw new Exception("Offline bypass");
            if(String.IsNullOrEmpty(fixture))NewLauncher();
            else Environment.SetEnvironmentVariable("REVORA_TEST_RELEASE",fixture);
            Click("Settings");Toggle("Automatic");Click("Downloads");Press(Key.F5);await Wait();
            if(File.ReadAllText(marker)!=version || new Profile().Mode!=2 || File.Exists(Path.Combine(GameStore.Root,"download.part")) ||
                (string)Item("RestartLauncher").Content!="Перезапустить лаунчер" || !File.Exists(Path.Combine(GameStore.Root,"launcher.pending")))
                throw new Exception("Verified upgrade: "+Text("Speed").Text);
            Console.WriteLine("GitHub metadata, SHA-256 and new game/launcher from one download OK");
            Environment.SetEnvironmentVariable("REVORA_TEST_RELEASE",GameStore.Root);
            File.Delete(manifest);
            Press(Key.F5);await Wait();
            Click("Repair");Click("ConfirmRepair");await Wait();
            if(File.ReadAllText(marker)!=version || new Profile().Mode!=2 || !Text("Speed").Text.Contains("свежий лаунчер"))throw new Exception("Offline downgrade");
            GameStore.SimulateOlderBundle(version);
            WriteBundleRelease(typeof(LauncherTest).Assembly.Location);
            Press(Key.F5);await Wait();
            if(Item("RestartLauncher").IsVisible || File.Exists(Path.Combine(GameStore.Root,"launcher.pending")))
                throw new Exception("Repeated launcher update with identical hash");
            File.Delete(manifest);
            Press(Key.F5);await Wait();
            if(!Item("LaunchInstalled").IsEnabled || Text("Status").Text!="Не удалось проверить обновления")
                throw new Exception("Offline launch unavailable");
            Capture("offline");
            Click("News");Press(Key.F5);await Wait();
            if(Text("NewsSource").Text!="Сохранённая копия" || Text("Headline").Text=="")throw new Exception("Offline news");
            string article=Text("Article").Text;
            Text("Article").Text=new string('Я',4500);
            Layout.UpdateLayout();
            var scroll=(ScrollViewer)Layout.FindName("NewsScroll");
            if(scroll.ScrollableHeight<=0 || Item("Release").TranslatePoint(new Point(),Layout).Y+Item("Release").ActualHeight>=620)
                throw new Exception("Long news covers controls");
            scroll.ScrollToEnd();await Task.Delay(80);
            if(scroll.VerticalOffset<=0)throw new Exception("News did not scroll");
            Text("Article").Text=article;
            Click("Downloads");await Wait();
            // Use this test binary as a short-lived stand-in; never run Unity or edit PlayerPrefs.
            if(!GameStore.Game.StartsWith(Path.Combine(Path.GetTempPath(),"REVORA.Tests","LauncherTest-")))throw new Exception("Isolation");
            File.Copy(typeof(LauncherTest).Assembly.Location,Path.Combine(GameStore.Game,"REVORA.exe"),true);
            Click("LaunchInstalled");
            if(Item("Check").IsEnabled || Item("Mode").IsEnabled)throw new Exception("Update allowed during game");
            await Wait();
            if(!File.Exists(Path.Combine(GameStore.Game,"played.test")) || !Item("Play").IsEnabled)
                throw new Exception("Offline game process");
            Click("Settings");Toggle("Automatic");
            await CheckLauncherUpdate();
            await CachedUpdate(manifest);
        }finally{Environment.SetEnvironmentVariable("REVORA_TEST_RELEASE",fixture);}
        Console.WriteLine("Manual update, SHA-256 rejection, long/cached news and offline launch with test player OK");
    }
    static async Task Interrupt(){
        var marker=((Border)Layout.FindName("Selector")).RenderTransform as TranslateTransform;
        foreach(var name in new[]{"Settings","Home","Downloads","Profile","News","Settings"}){
            double before=marker.Y;
            Click(name);
            int hit=0;
            foreach(var id in new[]{"MainMenu","ProfilePage","DownloadsPage","NewsPage","SettingsPage"})
                if(((FrameworkElement)Layout.FindName(id)).IsHitTestVisible)hit++;
            if(hit!=1)throw new Exception("Stale page capturing input: "+name);
            if(SystemParameters.ClientAreaAnimation && Math.Abs(before-marker.Y)>1)throw new Exception("Jump: "+name+" "+before+" to "+marker.Y+" input "+InputManager.Current.MostRecentInputDevice);
            await Task.Delay(name=="Home" || name=="Profile"?110:48);
        }
        Press(Key.Escape);
        await Task.Delay(250);
        if(Math.Abs(marker.Y-216)>.1 || !Item("Play").IsVisible || Item("Mode").IsVisible)throw new Exception("Interrupted Escape");
        Click("Profile");
        var input=(TextBox)Layout.FindName("NameInput");
        input.Text="Новый ник";
        Click("Profile");
        if(input.Text!="Новый ник")throw new Exception("Profile reset");
        Click("Pilot");
        await Wait();
        Click("User");
        if(input.Text!="Новый ник")throw new Exception("Lost profile draft");
        input.Focus();Press(Key.Enter);
        if(Text("Nickname").Text!="Новый ник" || Item("Save").IsEnabled)throw new Exception("Save by Enter");
        input.Text="<>";
        if(Item("Save").IsEnabled)throw new Exception("Invalid profile accepted");
        Click("Discard");
        Click("Pilot");
        await Wait();
        Console.WriteLine("Interrupted navigation, duplicate click and logo OK");
    }
    static async Task Hover(){
        var b=Item("Play");
        var light=(Border)b.Template.FindName("Light",b);
        var bounds=b.RenderSize;
        foreach(var evt in new[]{Mouse.MouseEnterEvent,Mouse.MouseLeaveEvent,Mouse.MouseEnterEvent,Mouse.MouseLeaveEvent}){
            double before=light.Opacity;
            b.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=evt});
            if(SystemParameters.ClientAreaAnimation && Math.Abs(before-light.Opacity)>.01)
                throw new Exception("Hover jump");
            await Task.Delay(60);
            if(bounds!=b.RenderSize || !b.RenderTransform.Value.IsIdentity)throw new Exception("Button moved");
            if(evt==Mouse.MouseEnterEvent && light.Opacity<=0)throw new Exception("Missing highlight");
        }
        await Task.Delay(180);
        if(light.Opacity>.001)throw new Exception("Stuck highlight");
        Console.WriteLine("Hover reversal and button size OK");
    }
    static void Press(Key key){
        window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(window),0,key)
            {RoutedEvent=Keyboard.PreviewKeyDownEvent});
    }
    static void Click(string name){
        var b=Item(name);
        if(!b.IsVisible || !b.IsEnabled || !b.IsHitTestVisible)throw new Exception(name+" unavailable");
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static void Toggle(string name){
        var box=(CheckBox)Layout.FindName(name);
        if(!box.IsVisible || !box.IsEnabled)throw new Exception(name+" unavailable");
        box.IsChecked=box.IsChecked!=true;
        box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
    }
    static async Task Wait(){
        var limit=DateTime.UtcNow.AddMinutes(3);
        while(!Item("Check").IsEnabled){
            if(DateTime.UtcNow>limit)throw new TimeoutException();
            await Task.Delay(100);
        }
        await Task.Delay(350);
    }
    static void Capture(string name){
        var bmp=new RenderTargetBitmap(1160,704,96,96,PixelFormats.Pbgra32);
        bmp.Render((Visual)window.Content);
        Save(bmp,name);
    }
    static void Save(BitmapSource bmp,string name){
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        var previews=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Previews"));
        using(var s=File.Create(Path.Combine(previews.FullName,name+".png")))encoder.Save(s);
    }
    static async Task TraceTransition(){
        var frames=new List<BitmapSource>();
        var panel=(FrameworkElement)Layout.FindName("SettingsPage");
        var main=(FrameworkElement)Layout.FindName("MainMenu");
        var marker=Indicator("Selector");
        var clock=Stopwatch.StartNew();
        EventHandler record=delegate{
            if(frames.Count>=24)return;
            Console.WriteLine("Frame {0:D2} t={1}ms rail={2:F1} old={3:F2} new={4:F2} back={5:F2}",
                frames.Count,clock.ElapsedMilliseconds,marker.Y,main.Opacity,panel.Opacity,Item("Back").Opacity);
            var bmp=new RenderTargetBitmap(580,352,48,48,PixelFormats.Pbgra32);
            bmp.Render((Visual)window.Content);
            frames.Add(bmp);
        };
        CompositionTarget.Rendering+=record;
        try{Click("Settings");await Task.Delay(240);}
        finally{CompositionTarget.Rendering-=record;}
        for(int i=0;i<frames.Count;i++)Save(frames[i],"frame"+i.ToString("D2"));
        Press(Key.Escape);
    }
    static async Task Measure(){
        var sw=Stopwatch.StartNew();
        int collections=GC.CollectionCount(0);
        var samples=new List<double>();
        var moving=new List<double>();
        var marker=Indicator("Selector");
        double lastTime=0,lastPosition=marker.Y;
        TimeSpan? lastFrame=null;
        int sign=1,inFlight=0;
        bool reversed=false;
        EventHandler sample=delegate(object sender,EventArgs args){
            var frame=((RenderingEventArgs)args).RenderingTime;
            if(lastFrame==frame)return;
            double now=sw.Elapsed.TotalMilliseconds;
            if(lastFrame.HasValue)samples.Add(now-lastTime);
            lastTime=now;lastFrame=frame;
            if(marker.Y>216 && marker.Y<440){
                inFlight++;
                if(lastPosition>216 && lastPosition<440)moving.Add(samples[samples.Count-1]);
            }
            if((marker.Y-lastPosition)*sign<-.01)reversed=true;
            lastPosition=marker.Y;
        };
        CompositionTarget.Rendering+=sample;
        try{
            for(int i=0;i<12;i++){
                sign=i%2==0?1:-1;
                Click(sign==1?"Settings":"Home");await Task.Delay(260);
                if(marker.Y!=(sign==1?440:216))throw new Exception("Rail missed destination");
            }
        }finally{CompositionTarget.Rendering-=sample;}
        samples.Sort();
        if(reversed || samples.Count==0 || SystemParameters.ClientAreaAnimation && inFlight==0)throw new Exception("Unexpected motion");
        Console.WriteLine("WPF callbacks/s={0:F1} p95={1:F1}ms longest={2:F1}ms rail samples={3}, no reversal",
            (samples.Count+1)/sw.Elapsed.TotalSeconds,samples[(int)(samples.Count*.95)],samples[samples.Count-1],inFlight);
        if(moving.Count>0){
            moving.Sort();
            Console.WriteLine("Moving rail: p50={0:F1}ms p95={1:F1}ms longest={2:F1}ms, GC cycles={3}",
                moving[moving.Count/2],moving[(int)(moving.Count*.95)],moving[moving.Count-1],GC.CollectionCount(0)-collections);
        }
    }
    [STAThread] static int Main(string[] args){
        string location=typeof(LauncherTest).Assembly.Location;
        if(Path.GetFileName(location)=="LauncherSwapTest.exe")return SwapChild(args,location);
        if(Path.GetFileName(typeof(LauncherTest).Assembly.Location)=="REVORA.exe"){
            File.WriteAllText("played.test","ok");return 0;
        }
        var app=new Application();
        GameStore.Initialize();
        if(String.IsNullOrEmpty(Environment.GetEnvironmentVariable("REVORA_TEST_RELEASE")))
            WriteBundleRelease(location);
        File.WriteAllLines(Path.Combine(GameStore.Root,"launcher.ini"),new[]{"auto","hide","123"});
        var legacy=new Profile();
        if(!legacy.Auto || !legacy.Minimize || !legacy.Motion || legacy.Sunset || legacy.Avatar!=0)throw new Exception("Legacy profile");
        SeedSettings(legacy);
        if(typeof(LauncherTest).Assembly.GetManifestResourceInfo("pass")!=null)throw new Exception("Retired wallpaper");
        bool measure=Array.IndexOf(Environment.GetCommandLineArgs(),"--measure")>=0;
        window=new Launcher{WindowStartupLocation=WindowStartupLocation.Manual,Left=measure?120:-5000,Top=0,ShowInTaskbar=false};
        window.ContentRendered+=async delegate{
            int result=1;
            try{
                await Wait();
                CheckLayout();
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"--layout-only")>=0){result=0;return;}
                await Task.Run((Action)TestSwap);
                Capture("install");
                Click("Play");Click("Cancel");await Wait();
                if(GameStore.Installed || File.Exists(Path.Combine(GameStore.Root,"download.part")))throw new Exception("Cancel failed");
                Click("Home");
                Click("Play");await Wait();
                if(!GameStore.Installed)throw new Exception("Install failed");
                CheckSettings(false);
                Console.WriteLine("Install OK");
                string version=GameStore.Version;
                File.WriteAllText(Path.Combine(GameStore.Root,"Game",".revora-version"),"v0-test");
                Press(Key.Escape);Press(Key.Right);
                if(!Item("Play").IsKeyboardFocused)throw new Exception("Home shortcut; active="+window.IsActive+" focus="+Keyboard.FocusedElement+" modifiers="+Keyboard.Modifiers);
                Press(Key.Down);
                if(!Item("Profile").IsKeyboardFocused)throw new Exception("Profile order");
                Press(Key.Right);
                if(!((TextBox)Layout.FindName("NameInput")).IsKeyboardFocused)throw new Exception("Profile shortcut");
                Press(Key.Escape);Press(Key.Down);
                Press(Key.Down);
                if(!Item("News").IsKeyboardFocused)throw new Exception("Down key");
                await Wait();
                for(int i=0;i<100 && !File.Exists(GameStore.CachedNews);i++)await Task.Delay(100);
                if(!File.Exists(GameStore.CachedNews))throw new Exception("News cache missing");
                await Wait();Capture("news");
                Press(Key.Down);
                if(!Item("Downloads").IsKeyboardFocused)throw new Exception("Downloads focus");
                Click("Check");await Wait();
                if(version!=GameStore.Version)throw new Exception("Upgrade failed");
                CheckSettings(false);
                Console.WriteLine("Upgrade OK");Capture("tools");
                var dll=Path.Combine(GameStore.Root,"Game","UnityPlayer.dll");
                File.Delete(dll);Click("Repair");
                if(Text("Detail").Text!="Переустановить игру?" || !Text("Speed").Text.Contains("сбросит все её настройки"))
                    throw new Exception("Reinstallation confirmation");
                await Wait();Capture("reinstall");Press(Key.Escape);
                if(!Item("Repair").IsVisible || File.Exists(dll))throw new Exception("Repair cancellation");
                CheckSettings(false);
                Click("Repair");Click("ConfirmRepair");Click("Cancel");await Wait();
                if(File.Exists(dll))throw new Exception("Cancelled reinstall replaced files");
                CheckSettings(false);
                Click("Repair");Click("ConfirmRepair");await Wait();
                if(!File.Exists(dll) || Indicator("ModeChoice").X!=0 || !Text("Speed").Text.Contains("Настройки сброшены"))
                    throw new Exception("Repair failed");
                CheckSettings(true);
                Console.WriteLine("Reinstall resets game settings only after success, keeps profile and playtime OK");
                Click("Settings");Click("Mode2");Toggle("Behavior");Toggle("Automatic");
                await Wait();Capture("settings");
                Click("Profile");Click("Avatar2");Click("Save");await Wait();Capture("profile");
                if(new Profile().Avatar!=2 || new Profile().Auto)throw new Exception("Saved preferences");
                Press(Key.Escape);
                if(!Item("Play").IsVisible)throw new Exception("Back");
                Keyboard.ClearFocus();await Wait();Capture("home");
                await Choices();
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"--frames")>=0)await TraceTransition();
                await Interrupt();
                await Hover();
                if(measure)await Measure();
                await ManualAndOffline();
                Console.WriteLine("Repair and navigation OK");result=0;
            }catch(Exception e){Console.WriteLine(e);}
            finally{app.Shutdown(result);}
        };
        try{return app.Run(window);}
        finally{
            Registry.CurrentUser.DeleteSubKey(Profile.Key,false);
            Directory.Delete(GameStore.Root,true);
        }
    }
}
