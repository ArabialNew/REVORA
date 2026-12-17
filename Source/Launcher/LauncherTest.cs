using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shell;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using System.Diagnostics;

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
        if(!new Profile().Sunset || sunset.Opacity!=1 || Text("SceneName").Text!="Bayside Sunset")throw new Exception("Scenery persistence");
        Capture("sunset");
        Click("Settings");await Wait();Capture("sunset-settings");Press(Key.Escape);
        Click("Scenery");await Task.Delay(64);
        var before=sunset.Opacity;
        Click("Scenery");
        if(SystemParameters.ClientAreaAnimation && Math.Abs(before-sunset.Opacity)>.01)throw new Exception("Scenery reversal");
        Click("Scenery");await Wait();
        if(new Profile().Sunset || sunset.Opacity!=0 || Text("SceneName").Text!="Bayside Night")throw new Exception("Scenery restore");
        Console.WriteLine("Mode, keyboard rows, toggle reversal, motion preference and both backgrounds OK");
    }
    static void WriteRelease(string hash,long size){
        File.WriteAllText(Path.Combine(GameStore.Root,"latest"),
            "{\"tag_name\":\""+FileVersionInfo.GetVersionInfo(typeof(LauncherTest).Assembly.Location).ProductVersion+
            "\",\"name\":\"REVORA\",\"published_at\":\"2026-12-17T00:00:00Z\",\"body\":\"Новости тестового выпуска\","+
            "\"assets\":[{\"name\":\"REVORA-Launcher.exe\",\"size\":"+size+",\"digest\":\"sha256:"+hash+"\"}]}");
    }
    static async Task ManualAndOffline(){
        var marker=Path.Combine(GameStore.Game,".revora-version");
        string version=File.ReadAllText(marker);
        File.WriteAllText(marker,"v0-test");
        Click("Transfer");Press(Key.F5);await Wait();
        if(GameStore.Version!="v0-test" || (string)Item("Check").Content!="Обновить игру" || !Item("LaunchInstalled").IsEnabled)
            throw new Exception("Manual mode installed without confirmation or blocked Play");
        Click("Check");await Wait();
        if(File.ReadAllText(marker)!=version)throw new Exception("Manual update");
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
            if(!Text("Speed").Text.Contains("SHA-256") || File.ReadAllText(marker)!=version ||
                File.Exists(Path.Combine(GameStore.Root,"download.part")))throw new Exception("Bad archive replaced installation");
            File.Delete(remote);
            if(String.IsNullOrEmpty(fixture)){
                File.Copy(typeof(LauncherTest).Assembly.Location,remote);
                using(var hash=SHA256.Create())
                using(var input=File.OpenRead(remote))
                    WriteRelease(BitConverter.ToString(hash.ComputeHash(input)).Replace("-","").ToLowerInvariant(),input.Length);
            }else Environment.SetEnvironmentVariable("REVORA_TEST_RELEASE",fixture);
            File.WriteAllText(marker,"v1.0.0-alpha.1");
            Click("Settings");Toggle("Automatic");Click("Downloads");Press(Key.F5);await Wait();
            if(File.ReadAllText(marker)!=version || File.Exists(Path.Combine(GameStore.Root,"download.part")))
                throw new Exception("Verified upgrade: "+Text("Speed").Text);
            Console.WriteLine("GitHub metadata, SHA-256 and upgrade from a newer launcher download OK");
            Environment.SetEnvironmentVariable("REVORA_TEST_RELEASE",GameStore.Root);
            File.Delete(manifest);
            Press(Key.F5);await Wait();
            Click("Repair");Click("ConfirmRepair");await Wait();
            if(File.ReadAllText(marker)!=version || !Text("Speed").Text.Contains("свежий лаунчер"))throw new Exception("Offline downgrade");
            GameStore.SimulateOlderBundle(version);
            Press(Key.F5);await Wait();
            if(!Item("LaunchInstalled").IsEnabled || !Text("Status").Text.Contains("офлайн"))throw new Exception("Offline launch unavailable");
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
    [STAThread] static int Main(){
        if(Path.GetFileName(typeof(LauncherTest).Assembly.Location)=="REVORA.exe"){
            File.WriteAllText("played.test","ok");return 0;
        }
        var app=new Application();
        GameStore.Initialize();
        if(String.IsNullOrEmpty(Environment.GetEnvironmentVariable("REVORA_TEST_RELEASE")))
            WriteRelease(new string('0',64),1);
        File.WriteAllLines(Path.Combine(GameStore.Root,"launcher.ini"),new[]{"auto","hide","0"});
        var legacy=new Profile();
        if(!legacy.Auto || !legacy.Minimize || !legacy.Motion || legacy.Sunset || legacy.Avatar!=0)throw new Exception("Legacy profile");
        if(typeof(LauncherTest).Assembly.GetManifestResourceInfo("pass")!=null)throw new Exception("Retired wallpaper");
        bool measure=Array.IndexOf(Environment.GetCommandLineArgs(),"--measure")>=0;
        window=new Launcher{WindowStartupLocation=WindowStartupLocation.Manual,Left=measure?120:-5000,Top=0,ShowInTaskbar=false};
        window.ContentRendered+=async delegate{
            int result=1;
            try{
                await Wait();
                CheckLayout();
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"--layout-only")>=0){result=0;return;}
                Capture("install");
                Click("Play");Click("Cancel");await Wait();
                if(GameStore.Installed || File.Exists(Path.Combine(GameStore.Root,"download.part")))throw new Exception("Cancel failed");
                Click("Home");
                Click("Play");await Wait();
                if(!GameStore.Installed)throw new Exception("Install failed");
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
                Console.WriteLine("Upgrade OK");Capture("tools");
                var dll=Path.Combine(GameStore.Root,"Game","UnityPlayer.dll");
                File.Delete(dll);Click("Repair");
                if(Text("Detail").Text!="Переустановить игру?" || !Text("Speed").Text.Contains("время игры сохранятся"))
                    throw new Exception("Reinstallation confirmation");
                await Wait();Capture("reinstall");Press(Key.Escape);
                if(!Item("Repair").IsVisible || File.Exists(dll))throw new Exception("Repair cancellation");
                Click("Repair");Click("ConfirmRepair");await Wait();
                if(!File.Exists(dll))throw new Exception("Repair failed");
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
        finally{Directory.Delete(GameStore.Root,true);}
    }
}
