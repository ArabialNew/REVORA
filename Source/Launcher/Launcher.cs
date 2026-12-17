using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;

sealed class Launcher : Window {
    readonly Canvas layout;
    readonly Profile profile=new Profile();
    readonly Button[] nav=new Button[5];
    readonly FrameworkElement[] pages=new FrameworkElement[5];
    readonly TextBlock status,detail,speed,feedback;
    readonly TextBox nameInput;
    readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
    readonly DispatcherTimer updates=new DispatcherTimer{Interval=TimeSpan.FromMinutes(5)};
    readonly Stopwatch session=new Stopwatch();
    readonly Button[] modes=new Button[4],avatars=new Button[4];
    readonly BitmapImage[] portraits=new BitmapImage[4];
    readonly DispatcherTimer notice=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
    readonly Dictionary<DependencyObject,Action> transitions=new Dictionary<DependencyObject,Action>();
    enum Page { Home,Profile,News,Downloads,Settings }
    Page active=(Page)(-1);
    CancellationTokenSource operation;
    CancellationTokenSource launcherTransfer;
    Release launcherRelease;
    string deferredHash;
    bool launcherReady,restarting;
    int launcherPercent;
    int draftAvatar;
    bool writing,unpacking,checking,confirming,editing,prepared,restricted,closePending;
    bool Motion {get{return profile.Motion && SystemParameters.ClientAreaAnimation;}}
    bool PointerMotion {get{return Motion && !(InputManager.Current.MostRecentInputDevice is KeyboardDevice);}}
    bool Busy {get{return operation!=null;}}

    [STAThread] static void Main(string[] args){
        LauncherUpdate.FinishRestart(args);
        bool first;
        using(var reopen=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\REVORA.Launcher.Show"))
        using(var mutex=new Mutex(true,@"Local\REVORA.Launcher",out first)){
            if(!first){reopen.Set();return;}
            try{
                GameStore.Initialize();
                var app=new Application();
                var window=new Launcher();
                var listener=ThreadPool.RegisterWaitForSingleObject(reopen,delegate{
                    window.Dispatcher.BeginInvoke(new Action(window.RestoreWindow));
                },null,Timeout.Infinite,false);
                try{app.Run(window);}
                finally{listener.Unregister(null);}
            }catch(Exception e){MessageBox.Show(e.GetBaseException().Message,"REVORA");}
        }
    }
    void RestoreWindow(){
        if(!IsVisible)Show();
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        Activate();
    }

    static Stream Asset(string name){return typeof(Launcher).Assembly.GetManifestResourceStream(name);}
    static BitmapImage LoadImage(string name,int width){
        var image=new BitmapImage();
        using(var stream=Asset(name)){
            image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
            image.DecodePixelWidth=width;image.StreamSource=stream;image.EndInit();image.Freeze();
        }
        return image;
    }
    T Get<T>(string name){return (T)layout.FindName(name);}
    Button Btn(string name){return Get<Button>(name);}
    TextBlock Text(string name){return Get<TextBlock>(name);}
    Brush Ink(string name){return (Brush)layout.Resources[name];}
    static Visibility ShowIf(bool value){return value?Visibility.Visible:Visibility.Collapsed;}
    void Notice(string text,bool error=false){
        notice.Stop();
        feedback.Foreground=Ink(error?"Error":"Ok");
        feedback.Text=text;
        feedback.ToolTip=text.Length>0?text:null;
        if(text.Length>0)notice.Start();
    }
    Button Bind(string name,Action action){
        var button=Btn(name);
        button.Click+=delegate{
            Notice("");
            try{action();}catch(Exception e){Notice(e.GetBaseException().Message,true);}
        };
        return button;
    }
    internal Launcher(){
        Title="REVORA Launcher";
        WindowStyle=WindowStyle.None;
        ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        using(var stream=Asset("layout"))layout=(Canvas)XamlReader.Load(stream);
        // Keep the swap chain opaque. WindowChrome clips the outside corners
        // without copying the entire window through a layered bitmap on every frame.
        Background=layout.Background;
        var area=SystemParameters.WorkArea;
        var scale=Math.Min(1,Math.Min(area.Width*.93/layout.Width,area.Height*.93/layout.Height));
        Width=layout.Width*scale;Height=layout.Height*scale;
        WindowChrome.SetWindowChrome(this,new WindowChrome{
            CaptionHeight=0,ResizeBorderThickness=new Thickness(0),GlassFrameThickness=new Thickness(0),
            // With glass disabled, .NET Framework passes this value to
            // CreateRoundRectRgn as the ellipse diameter, not the WPF radius.
            CornerRadius=new CornerRadius(2*((RectangleGeometry)layout.Clip).RadiusX*scale),
            UseAeroCaptionButtons=false
        });
        Content=new Viewbox{Child=layout};
        double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        // Keep the original pixel grid until the final WPF scaling pass.
        Get<Image>("Artwork").Source=LoadImage("cover",0);
        Get<Image>("Sunset").Source=LoadImage("sunset",0);
        SetScenery(false);
        Get<Image>("Logo").Source=LoadImage("pilot",144);
        FontFamily=(FontFamily)layout.Resources["Sans"];
        // Tooltips live in a separate popup, outside the canvas resource tree.
        Application.Current.Resources[typeof(ToolTip)]=layout.Resources[typeof(ToolTip)];
        var face=new Typeface(FontFamily,FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
        var label=new FormattedText("REVORA",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,face,102,Brushes.White,dpi);
        var word=label.BuildGeometry(new Point(0,0));
        var slope=new TransformGroup();
        slope.Children.Add(new SkewTransform(-11,0));
        word.Transform=slope;
        slope.Children.Add(new TranslateTransform(-word.Bounds.Left,20-word.Bounds.Top));
        word.Freeze();
        Get<System.Windows.Shapes.Path>("Wordmark").Data=word;
        status=Get<TextBlock>("Status");detail=Get<TextBlock>("Detail");speed=Get<TextBlock>("Speed");
        feedback=Get<TextBlock>("Feedback");nameInput=Get<TextBox>("NameInput");
        notice.Tick+=delegate{Notice("");};
        Text("InstallPath").Text=GameStore.Game;
        Btn("Files").ToolTip=GameStore.Game;
        portraits[1]=LoadImage("night",144);
        portraits[2]=LoadImage("apex",144);
        portraits[3]=LoadImage("red",144);
        Get<Image>("Night").Source=portraits[1];
        Get<Image>("Apex").Source=portraits[2];
        Get<Image>("Red").Source=portraits[3];
        foreach(Page id in Enum.GetValues(typeof(Page))){
            var dest=id;
            nav[(int)id]=Bind(id.ToString(),()=>ShowPage(dest));
            pages[(int)id]=Get<FrameworkElement>(id==Page.Home?"MainMenu":id+"Page");
            pages[(int)id].Opacity=id==Page.Home?1:0;
            KeyboardNavigation.SetTabIndex(pages[(int)id],1);
        }
        Bind("Pilot",()=>ShowPage(Page.Home));
        Bind("Play",Play);
        Bind("LaunchInstalled",Play);
        Bind("Manage",()=>ShowPage(Page.Settings));
        Bind("User",()=>ShowPage(Page.Profile));
        Bind("Transfer",()=>ShowPage(Page.Downloads));
        Bind("RestartLauncher",UpdateLauncher);
        Bind("HomeTransfer",()=>ShowPage(Page.Downloads));
        Bind("Footer",()=>ShowPage(Page.News));
        Bind("Back",()=>ShowPage(Page.Home));
        Bind("Scenery",delegate{
            profile.Sunset=!profile.Sunset;
            try{profile.Save();}
            catch{profile.Sunset=!profile.Sunset;throw;}
            SetScenery(PointerMotion);
        });
        Bind("OpenFolder",GameStore.OpenFolder);
        Bind("Files",GameStore.OpenFolder);
        Bind("CopyPath",delegate{Clipboard.SetText(GameStore.Game);Notice("Путь к игре скопирован");});
        Bind("Release",()=>Process.Start(Release.Page+"latest"));
        Bind("ReleaseAccess",()=>Process.Start(Release.Page+"latest"));
        Bind("RefreshNews",async delegate{await UpdateGame(UpdateAction.News);});
        Bind("Project",()=>Process.Start("https://github.com/ArabialNew/REVORA"));
        Bind("Check",async delegate{
            await UpdateGame(!GameStore.Installed || GameStore.UpdateRequired?UpdateAction.Install:UpdateAction.Check);
        });
        Bind("Repair",()=>ConfirmRepair(true));
        Bind("KeepFiles",()=>ConfirmRepair(false));
        Bind("ConfirmRepair",async delegate{ConfirmRepair(false);await UpdateGame(UpdateAction.Reinstall);});
        Bind("Cancel",delegate{
            if(operation!=null && !writing){
                operation.Cancel();Btn("Cancel").IsEnabled=false;SetStatus("Отмена…","Завершаем текущую операцию.","Ice");
            }
        });
        Bind("Save",delegate{
            if(nameInput.Text.Trim()!=profile.Name)profile.SaveName(nameInput.Text);
            int previous=profile.Avatar;
            profile.Avatar=draftAvatar;
            try{profile.Save();}
            catch{profile.Avatar=previous;UpdateProfile();ValidateName();throw;}
            UpdateProfile();
            ResetDraft();
            Text("NameHint").Foreground=Ink("Ok");
            Text("NameHint").Text="Изменения сохранены";
            AutomationProperties.SetHelpText(nameInput,Text("NameHint").Text);
        });
        Bind("Discard",ResetDraft);
        nameInput.TextChanged+=delegate{if(prepared)ValidateName();};
        for(int i=0;i<4;i++){
            int choice=i;
            avatars[i]=Bind("Avatar"+i,delegate{draftAvatar=choice;ValidateName();SelectAvatar(PointerMotion);});
            modes[i]=Bind(i==0?"Mode":"Mode"+i,delegate{
                if(profile.Mode!=choice)profile.SetMode(choice);
                SelectMode(PointerMotion);
            });
        }
        BindSwitch("Behavior",v=>profile.Minimize=v);
        BindSwitch("Automatic",v=>profile.Auto=v);
        BindSwitch("Motion",v=>profile.Motion=v);
        Bind("Minimize",()=>WindowState=WindowState.Minimized);
        Bind("Exit",Close);
        Get<FrameworkElement>("Drag").MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
            if(e.LeftButton==MouseButtonState.Pressed)DragMove();
        };
        timer.Tick+=delegate{if(IsVisible)UpdateTime();};
        updates.Tick+=delegate{
            if(IsVisible && !confirming && !GameStore.UpdateRequired)
                CheckUpdates();
        };
        PreviewKeyDown+=Navigate;
        SystemParameters.StaticPropertyChanged+=SystemChanged;
        Closed+=delegate{
            SystemParameters.StaticPropertyChanged-=SystemChanged;
            notice.Stop();timer.Stop();updates.Stop();
        };
        Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
            if(session.IsRunning){e.Cancel=true;Hide();return;}
            if(restarting){e.Cancel=true;return;}
            if(launcherTransfer!=null){e.Cancel=true;closePending=true;launcherTransfer.Cancel();return;}
            if(writing){e.Cancel=true;SetStatus("Завершаем установку…","Не закрывайте лаунчер, пока он заменяет файлы игры.","Ice");return;}
            if(Busy){
                // Let the worker release and delete download.part before the app exits.
                e.Cancel=true;closePending=true;operation.Cancel();
            }
        };
        Loaded+=async delegate{
            if(prepared)return;
            prepared=true;
            PrepareButtons(layout);
            UpdateProfile();ResetDraft();UpdateSettings();RefreshMenu();
            ShowPage(Page.Home,false);
            using(var reader=new StreamReader(Asset("news")))DisplayNews(reader.ReadToEnd());
            try{
                if(File.Exists(GameStore.CachedNews))DisplayNews(File.ReadAllText(GameStore.CachedNews),cached:true);
            }catch(IOException){}catch(UnauthorizedAccessException){}
            updates.Start();
            await UpdateGame(UpdateAction.Check);
        };
    }
    void SystemChanged(object sender,System.ComponentModel.PropertyChangedEventArgs e){
        if(prepared && e.PropertyName=="ClientAreaAnimation"){
            UpdateSettings();
            FinishIfReduced();
        }
    }
    void FinishIfReduced(){
        if(Motion)return;
        foreach(var finish in new List<Action>(transitions.Values))finish();
    }
    void Animate(DependencyObject target,DependencyProperty property,double end,int ms,Action done=null){
        double start=(double)target.GetValue(property);
        var element=(IAnimatable)target;
        // Each element owns its opacity; movement is on a separate transform.
        // An interrupted clock must never settle or hide its replacement.
        Action finish=null;
        finish=delegate{
            Action current;
            if(!transitions.TryGetValue(target,out current) || current!=finish)return;
            transitions.Remove(target);
            target.SetValue(property,end);
            element.BeginAnimation(property,null);
            if(done!=null)done();
        };
        transitions[target]=finish;
        if(ms<=0 || Math.Abs(start-end)<.001 || !Motion){
            finish();
            return;
        }
        var animation=new DoubleAnimation(start,end,TimeSpan.FromMilliseconds(ms));
        if(target is TranslateTransform)animation.EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut};
        else if(property==OpacityProperty){
            if(end<start)animation.EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut};
            else animation.EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut};
        }
        // Hold the sampled value until WPF advances the replacement clock.
        // Setting the destination before the first tick causes a one-frame jump.
        animation.Completed+=delegate{finish();};
        element.BeginAnimation(property,animation,HandoffBehavior.SnapshotAndReplace);
    }
    void PrepareButtons(DependencyObject node){
        var b=node as ButtonBase;
        if(b!=null){
            b.ApplyTemplate();
            Action<bool> hover=over=>{
                var light=b.Template.FindName("Light",b) as Border;
                if(light!=null)Animate(light,OpacityProperty,over?1:0,over?110:145);
            };
            var pressed=System.ComponentModel.DependencyPropertyDescriptor.FromProperty(ButtonBase.IsPressedProperty,typeof(ButtonBase));
            EventHandler onPress=delegate{
                var shade=b.Template.FindName("Press",b) as Border;
                if(shade!=null)Animate(shade,OpacityProperty,b.IsPressed?1:0,b.IsPressed || !PointerMotion?0:130);
            };
            pressed.AddValueChanged(b,onPress);
            Closed+=delegate{pressed.RemoveValueChanged(b,onPress);};
            b.MouseEnter+=delegate(object sender,MouseEventArgs e){if(b.IsEnabled && e.StylusDevice==null)hover(true);};
            b.MouseLeave+=delegate{hover(false);};
            b.IsEnabledChanged+=delegate{if(!b.IsEnabled && b.IsLoaded)hover(false);};
            return;
        }
        foreach(object child in LogicalTreeHelper.GetChildren(node))
            if(child is DependencyObject)PrepareButtons((DependencyObject)child);
    }
    void FadeView(FrameworkElement view,bool selected,bool motion){
        if(!selected && view.Visibility==Visibility.Collapsed)return;
        // The new page accepts input from the first frame; the old one only draws.
        view.IsHitTestVisible=selected;
        if(selected)view.Visibility=Visibility.Visible;
        Animate(view,OpacityProperty,selected?1:0,!motion?0:selected?160:75,delegate{
            if(!selected)view.Visibility=Visibility.Collapsed;
        });
    }
    void ShowPage(Page next,bool motion=true){
        if(active==next)return;
        motion=motion && PointerMotion;
        if(confirming)ConfirmRepair(false);
        var previous=active;
        bool moveFocus=(active>=0 && pages[(int)active].IsKeyboardFocusWithin) || Btn("Back").IsKeyboardFocused;
        active=next;
        Notice("");
        Canvas.SetLeft(feedback,next==Page.Home?160:376);
        Canvas.SetBottom(feedback,next==Page.Home?132:52);
        for(int i=0;i<pages.Length;i++){
            bool selected=i==(int)next;
            var panel=pages[i];
            KeyboardNavigation.SetTabNavigation(panel,selected?KeyboardNavigationMode.Local:KeyboardNavigationMode.None);
            if(selected || i==(int)previous || !motion)FadeView(panel,selected,motion);
            nav[i].Foreground=selected?Brushes.White:Ink("Soft");
            nav[i].IsTabStop=selected;
            AutomationProperties.SetItemStatus(nav[i],selected?"Текущий раздел":"");
        }
        if(previous==Page.Home || next==Page.Home || !motion){
            Animate(Get<UIElement>("Shade"),OpacityProperty,next==Page.Home?0:1,motion?180:0);
            Btn("Back").IsTabStop=next!=Page.Home;
            FadeView(Btn("Back"),next!=Page.Home,motion);
        }
        var pos=nav[(int)next].TranslatePoint(new Point(),layout);
        var marker=(TranslateTransform)Get<Border>("Selector").RenderTransform;
        Animate(marker,TranslateTransform.YProperty,pos.Y,!motion?0:Math.Abs(pos.Y-marker.Y)<=56?150:180);
        if(moveFocus)nav[(int)next].Focus();
        if(next==Page.Profile)ValidateName();
    }
    void Navigate(object sender,KeyEventArgs e){
        if(Keyboard.Modifiers==ModifierKeys.Control && e.Key>=Key.D1 && e.Key<=Key.D5){
            int index=(int)e.Key-(int)Key.D1;
            ShowPage((Page)index,false);nav[index].Focus();e.Handled=true;return;
        }
        if(Keyboard.Modifiers!=ModifierKeys.None)return;
        if(e.Key==Key.Escape && confirming){ConfirmRepair(false);e.Handled=true;return;}
        if(e.Key==Key.Escape){
            ShowPage(Page.Home,false);
            (Btn("Play").IsEnabled?Btn("Play"):Btn("Home")).Focus();
            e.Handled=true;return;
        }
        if(e.Key==Key.F5){
            if(active==Page.News){
                if(Btn("RefreshNews").IsEnabled)Btn("RefreshNews").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            else if(!Busy && !session.IsRunning && !confirming)CheckUpdates();
            e.Handled=true;return;
        }
        if(e.Key==Key.Enter && nameInput.IsKeyboardFocused){
            if(Btn("Save").IsEnabled)Btn("Save").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            e.Handled=true;return;
        }
        if(nameInput.IsKeyboardFocused)return;
        if(e.Key==Key.Enter && active==Page.Home && (!layout.IsKeyboardFocusWithin || Btn("Home").IsKeyboardFocused || Btn("Pilot").IsKeyboardFocused) && Btn("Play").IsEnabled){
            Play();e.Handled=true;return;
        }
        if(e.Key==Key.Left || e.Key==Key.Right){
            foreach(var group in new[]{modes,avatars}){
                int index=Array.FindIndex(group,b=>b.IsKeyboardFocused);
                if(index>=0){
                    int next=index+(e.Key==Key.Right?1:-1);
                    if(next>=0 && next<group.Length)group[next].Focus();
                    else if(next<0)nav[(int)active].Focus();
                    e.Handled=true;return;
                }
            }
            if(e.Key==Key.Left){nav[(int)active].Focus();e.Handled=true;return;}
            if(!layout.IsKeyboardFocusWithin || Get<StackPanel>("Rail").IsKeyboardFocusWithin){
                var first=new Control[]{Btn("Play"),nameInput,Btn("Release"),Btn(confirming?"KeepFiles":Busy?"Cancel":"Check"),modes[profile.Mode]}[(int)active];
                if(!first.Focus())pages[(int)active].MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
                e.Handled=true;return;
            }
        }
        if(e.Key!=Key.Up && e.Key!=Key.Down)return;
        if(active==Page.News && Get<ScrollViewer>("NewsScroll").IsKeyboardFocusWithin)return;
        if(active==Page.Settings && pages[(int)active].IsKeyboardFocusWithin){
            var rows=new Control[]{modes[profile.Mode],Get<CheckBox>("Behavior"),Get<CheckBox>("Automatic"),Get<CheckBox>("Motion")};
            int current=Get<StackPanel>("Modes").IsKeyboardFocusWithin?0:Array.FindIndex(rows,b=>b.IsKeyboardFocused);
            int direction=e.Key==Key.Up?-1:1;
            for(int i=current+direction;i>=0 && i<rows.Length;i+=direction)if(rows[i].Focus())break;
            e.Handled=true;return;
        }
        var dest=(Page)(((int)active+nav.Length+(e.Key==Key.Down?1:-1))%nav.Length);
        ShowPage(dest,false);nav[(int)dest].Focus();e.Handled=true;
    }
    void SetScenery(bool animate){
        Animate(Get<Image>("Sunset"),OpacityProperty,profile.Sunset?1:0,animate?240:0);
        Text("SceneName").Text=profile.Sunset?"Sunset":"Night";
        Btn("Scenery").ToolTip=profile.Sunset?"Сменить фон на Night":"Сменить фон на Sunset";
        AutomationProperties.SetItemStatus(Btn("Scenery"),Text("SceneName").Text);
    }
    void ResetDraft(){
        draftAvatar=profile.Avatar;
        nameInput.Text=profile.Name;
        ValidateName();SelectAvatar(false);
    }
    void ValidateName(){
        string value=nameInput.Text.Trim();
        string error=Profile.NameError(value);
        editing=nameInput.Text!=profile.Name || draftAvatar!=profile.Avatar;
        Btn("Save").IsEnabled=editing && error==null;
        Btn("Discard").Visibility=ShowIf(editing);
        Text("Length").Text=nameInput.Text.Length+" / 16";
        Text("Monogram").Text=error!=null?"?":StringInfo.GetNextTextElement(value).ToUpperInvariant();
        Text("NameHint").Foreground=Ink(error!=null?"Error":"Muted");
        Text("NameHint").Text=error??"Никнейм изменится при следующем запуске игры.";
        AutomationProperties.SetHelpText(nameInput,Text("NameHint").Text);
    }
    void SelectAvatar(bool animate){
        Animate(Get<Border>("AvatarChoice").RenderTransform,TranslateTransform.XProperty,80*draftAvatar,animate?160:0);
        for(int i=0;i<avatars.Length;i++)AutomationProperties.SetItemStatus(avatars[i],i==draftAvatar?"Выбран":"");
    }
    void UpdateProfile(){
        Get<TextBlock>("Nickname").Text=profile.Name;
        Btn("User").ToolTip=profile.Name+"   ·   Открыть профиль";
        Get<TextBlock>("Initial").Text=StringInfo.GetNextTextElement(profile.Name).ToUpperInvariant();
        Text("Initial").Visibility=ShowIf(profile.Avatar==0);
        Get<Image>("UserAvatar").Source=portraits[profile.Avatar];
        UpdateTime();
    }
    void UpdateTime(){
        string time=profile.TimeLabel((long)session.Elapsed.TotalSeconds);
        Get<TextBlock>("Clock").Text=time;
        Get<TextBlock>("Played").Text=time;
    }
    void SelectMode(bool animate){
        for(int i=0;i<modes.Length;i++){
            modes[i].Foreground=i==profile.Mode?Brushes.White:Ink("Soft");
            AutomationProperties.SetItemStatus(modes[i],i==profile.Mode?"Выбран":"");
        }
        Text("ModeHint").Text=session.IsRunning?"Закройте игру, чтобы сменить режим":profile.Mode==3?"Разрешение монитора":"В окне";
        var highlight=(TranslateTransform)Get<Border>("ModeChoice").RenderTransform;
        double x=modes[0].Width*profile.Mode;
        Animate(highlight,TranslateTransform.XProperty,x,!animate?0:Math.Abs(x-highlight.X)<=modes[0].Width?165:200);
    }
    void BindSwitch(string id,Action<bool> apply){
        var box=Get<CheckBox>(id);
        box.Click+=delegate{
            bool value=box.IsChecked==true;
            try{
                apply(value);profile.Save();Notice("");
            }catch(Exception e){
                apply(!value);box.IsChecked=!value;Notice(e.Message,true);
            }
            PaintSwitch(box,PointerMotion);
            FinishIfReduced();
            UpdatePolicy();
        };
    }
    void PaintSwitch(CheckBox box,bool animate){
        box.ApplyTemplate();
        var thumb=(FrameworkElement)box.Template.FindName("Thumb",box);
        var track=(FrameworkElement)box.Template.FindName("On",box);
        bool on=box.IsChecked==true;
        if(thumb.RenderTransform.IsFrozen)thumb.RenderTransform=new TranslateTransform();
        Animate(thumb.RenderTransform,TranslateTransform.XProperty,on?22:0,animate?155:0);
        Animate(track,OpacityProperty,on?1:0,animate?135:0);
    }
    void UpdatePolicy(){
        Text("Policy").Text=profile.Auto?"Автообновление включено":"Обновление вручную";
    }
    void UpdateSettings(){
        SelectMode(false);
        Get<CheckBox>("Behavior").IsChecked=profile.Minimize;
        Get<CheckBox>("Automatic").IsChecked=profile.Auto;
        Get<CheckBox>("Motion").IsChecked=profile.Motion && SystemParameters.ClientAreaAnimation;
        Get<CheckBox>("Motion").IsEnabled=SystemParameters.ClientAreaAnimation;
        Text("MotionHint").Text=SystemParameters.ClientAreaAnimation?"Плавные переходы и подсветка кнопок.":"Анимации отключены в параметрах Windows.";
        foreach(string name in new[]{"Behavior","Automatic","Motion"})PaintSwitch(Get<CheckBox>(name),false);
        UpdatePolicy();
    }
    void DisplayNews(string text,bool cached=false){
        var parts=text.Replace("\r","").Split(new[]{'\n'},4);
        int number=Release.Number(parts[0]);
        if(parts.Length!=4 || number==0 || number<GameStore.RequiredVersion || string.IsNullOrWhiteSpace(parts[2]))return;
        // A replacement launcher can correct the notes without changing the release tag.
        if(cached && number==Release.Number(GameStore.BuildTag) &&
            File.GetLastWriteTimeUtc(GameStore.CachedNews)<File.GetLastWriteTimeUtc(typeof(Launcher).Assembly.Location))return;
        DateTime date;
        if(!DateTime.TryParseExact(parts[1],"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date))return;
        GameStore.RememberVersion(number);
        Text("NewsDate").Text=date.ToString("d MMMM yyyy",CultureInfo.GetCultureInfo("ru-RU"));
        Text("LatestDate").Text="Что нового   ·   "+date.ToString("d MMMM",CultureInfo.GetCultureInfo("ru-RU"));
        if(Text("Headline").Text!=parts[2])Get<ScrollViewer>("NewsScroll").ScrollToTop();
        Text("LatestTitle").Text=parts[2];
        Btn("Footer").ToolTip=parts[2];
        Text("Headline").Text=parts[2];
        Text("Article").Text=parts[3].Trim();
    }
    async Task<Release> RefreshRelease(CancellationToken token,bool refresh){
        Text("NewsSource").Text="Проверяем новости…";
        try{
            var release=await Release.Latest(token);
            token.ThrowIfCancellationRequested();
            Text("NewsSource").Text="Сохранённая копия";
            if(release==null || Release.Number(release.Tag)<GameStore.RequiredVersion)return null;
            if(launcherRelease!=null && launcherRelease.Hash!=release.Hash){
                launcherRelease=null;launcherReady=false;
            }
            DisplayNews(release.News);
            Text("NewsSource").Text=refresh?"Новости обновлены":"";
            try{File.WriteAllText(GameStore.CachedNews,release.News);}
            catch(IOException){}catch(UnauthorizedAccessException){}
            return release;
        }catch(OperationCanceledException){
            Text("NewsSource").Text="Сохранённая копия";
            throw;
        }
    }
    void RefreshLauncherButton(){
        var button=Btn("RestartLauncher");
        bool show=launcherRelease!=null && !GameStore.UpdateRequired;
        button.Visibility=ShowIf(show);
        Text("Version").MaxWidth=show?110:220;
        status.MaxWidth=show?174:286;
        if(!show)return;
        bool cancelling=launcherTransfer!=null && launcherTransfer.IsCancellationRequested;
        button.IsEnabled=!Busy && !session.IsRunning && !confirming && !restarting && !cancelling;
        button.Content=restarting?"Перезапуск…":cancelling?"Отмена…":launcherTransfer!=null?"Лаунчер · "+launcherPercent+" %   ×":
            launcherReady?"Перезапустить лаунчер":"Обновить лаунчер";
        button.ToolTip=launcherTransfer!=null?"Отменить загрузку лаунчера":
            launcherReady?"Обновление готово. Перезапустите лаунчер, чтобы применить его.":"Скачать обновление лаунчера с GitHub";
        AutomationProperties.SetName(button,launcherTransfer!=null && !cancelling?"Отменить загрузку лаунчера":(string)button.Content);
    }
    async void UpdateLauncher(){
        if(Busy || session.IsRunning || restarting || confirming || launcherRelease==null)return;
        if(launcherTransfer!=null){launcherTransfer.Cancel();RefreshLauncherButton();return;}
        var release=launcherRelease;
        deferredHash=release.Hash;
        if(launcherReady){
            if(editing){ShowPage(Page.Profile);Notice("Сохраните или отмените изменения профиля.");return;}
            restarting=true;RefreshMenu();
            try{
                await Task.Run(()=>LauncherUpdate.Restart(release));
                restarting=false;
                Close();
            }catch(Exception e){
                restarting=false;
                if(e is InvalidDataException || e is FileNotFoundException)launcherReady=false;
                RefreshMenu();
                Notice("Не удалось перезапустить лаунчер. "+e.Message,true);
            }
            return;
        }
        using(var transfer=new CancellationTokenSource()){
            launcherTransfer=transfer;launcherPercent=0;RefreshMenu();
            IProgress<int> report=new Progress<int>(percent=>{
                if(launcherTransfer!=transfer || transfer.IsCancellationRequested)return;
                launcherPercent=percent;
                RefreshLauncherButton();
            });
            try{
                await Task.Run(()=>LauncherUpdate.Download(release,transfer.Token,report.Report));
                launcherReady=true;
            }catch(Exception e){
                if(!transfer.IsCancellationRequested)
                    Notice(e is InvalidDataException?e.Message:"Не удалось загрузить лаунчер. Повторите попытку.",true);
            }finally{
                launcherTransfer=null;RefreshMenu();
                if(closePending)Close();
            }
        }
    }
    async void Play(){
        if(session.IsRunning || confirming || Busy || restarting)return;
        if(!GameStore.Installed || GameStore.UpdateRequired){
            ShowPage(Page.Downloads);await UpdateGame(UpdateAction.Install);return;
        }
        try{
            using(var game=GameStore.Play()){
                session.Restart();RefreshMenu();SelectMode(false);timer.Start();
                if(profile.Minimize)Hide();
                try{await Task.Run(()=>game.WaitForExit());}
                finally{
                    timer.Stop();session.Stop();
                    profile.Seconds+=(long)session.Elapsed.TotalSeconds;
                    session.Reset();
                    if(!IsVisible)RestoreWindow();
                }
                profile.Save();profile.ReadGame();UpdateProfile();UpdateSettings();
                if(!editing)ResetDraft();
            }
        }catch(Exception e){Notice(e.GetBaseException().Message,true);}
        finally{RefreshMenu();}
    }
    string lastDetail="",lastHelp="";
    void ConfirmRepair(bool show){
        confirming=show;
        Btn("ConfirmRepair").Visibility=Btn("KeepFiles").Visibility=ShowIf(show);
        detail.Text=show?"Переустановить игру?":lastDetail;
        speed.Text=show?"Лаунчер заменит файлы игры и сбросит все её настройки.\nПрофиль и время игры сохранятся.":lastHelp;
        detail.ToolTip=detail.Text;
        speed.ToolTip=speed.Text;
        RefreshMenu();
        Btn(show?"KeepFiles":"Repair").Focus();
    }
    void RefreshMenu(){
        bool available=!Busy && !session.IsRunning && !restarting;
        bool canUpdate=available && launcherTransfer==null;
        bool installed=GameStore.Installed;
        bool updateAvailable=GameStore.UpdateRequired;
        bool canLaunch=installed && !updateAvailable && !confirming && !Busy;
        Btn("Play").IsEnabled=available && (canLaunch || canUpdate);
        Btn("LaunchInstalled").Visibility=ShowIf(canLaunch);
        Btn("LaunchInstalled").IsEnabled=canLaunch && available;
        Text("PlayText").Text=Text("LaunchLabel").Text=session.IsRunning?"В игре":!installed?"Установить":updateAvailable?"Обновить":"Играть";
        var glyph=Get<System.Windows.Shapes.Path>("PlayIcon");
        glyph.Data=(Geometry)layout.Resources[installed && !updateAvailable?"StartGame":"Install"];
        Btn("RefreshNews").IsEnabled=canUpdate;
        Btn("Check").IsEnabled=canUpdate;
        Btn("Check").Content=!installed?"Установить игру":updateAvailable?"Обновить игру":"Проверить обновления";
        Btn("Check").ToolTip=installed && !updateAvailable?"Проверить обновления    F5":null;
        Btn("Repair").IsEnabled=canUpdate && installed;
        Btn("Files").IsEnabled=Btn("OpenFolder").IsEnabled=Btn("CopyPath").IsEnabled=installed && !writing;
        Btn("Cancel").Visibility=ShowIf(Busy && !writing && !checking);
        Btn("Cancel").Content=unpacking?"Отменить установку":"Отменить загрузку";
        Btn("Cancel").IsEnabled=Busy && !operation.IsCancellationRequested;
        Btn("Check").Visibility=ShowIf(!Busy && !confirming);
        Btn("Repair").Visibility=ShowIf(!Busy && !confirming && installed);
        Btn("ReleaseAccess").Visibility=ShowIf(!Busy && !confirming && restricted);
        Btn("HomeTransfer").Visibility=ShowIf(Busy && !checking);
        Text("Version").Text=installed?GameStore.Version:launcherRelease!=null?GameStore.BuildTag:"Лаунчер "+GameStore.BuildTag;
        Text("InstalledTag").Text=installed?Text("Version").Text:"Не установлена";
        foreach(var mode in modes)mode.IsEnabled=!session.IsRunning && !writing;
        RefreshLauncherButton();
    }
    void SetStatus(string text,string help="",string tone="Ok",string full=null){
        status.Text=text;
        detail.Text=lastDetail=full??text;
        speed.Text=lastHelp=help;
        detail.ToolTip=lastDetail;
        speed.ToolTip=string.IsNullOrEmpty(help)?null:help;
        Get<System.Windows.Shapes.Ellipse>("Signal").Fill=Ink(tone);
        Btn("Transfer").ToolTip=lastDetail+"  ·  Открыть загрузки";
    }
    void Progress(string message,double fraction){
        if(!Busy || operation.IsCancellationRequested)return;
        if(checking && fraction>=0){checking=false;RefreshMenu();}
        if(fraction==-2){unpacking=true;RefreshMenu();}
        if(fraction>=1 && !writing){writing=true;RefreshMenu();}
        bool downloading=fraction>=0 && fraction<1;
        string title=unpacking?"Установка…":downloading?fraction>0?"Загрузка   "+(int)(fraction*100)+"%":"Загрузка…":message;
        SetStatus(title,downloading?message:"","Ice",unpacking?message:title);
        var track=Get<Grid>("Track");
        track.Visibility=fraction<0?Visibility.Collapsed:Visibility.Visible;
        foreach(string name in new[]{"Fill","HomeFill"})
            Animate(Get<FrameworkElement>(name).RenderTransform,ScaleTransform.ScaleXProperty,Math.Max(0,fraction),fraction<=0?0:120);
    }
    async void CheckUpdates(){await UpdateGame(UpdateAction.Check);}
    async Task UpdateGame(UpdateAction action){
        if(Busy || session.IsRunning || launcherTransfer!=null || restarting)return;
        bool downloadLauncher=false;
        operation=new CancellationTokenSource();
        checking=action==UpdateAction.Check || action==UpdateAction.News ||
            GameStore.RequiredVersion>Release.Number(GameStore.BuildTag);
        restricted=false;
        RefreshMenu();
        try{
            var token=operation.Token;
            Release latest=null;
            if(checking){
                Progress("Проверяем обновления…",-1);
                latest=await RefreshRelease(token,action==UpdateAction.News);
            }
            var result=await GameStore.Update(latest,action,profile.Auto,(message,fraction)=>{
                if(operation!=null && operation.Token==token)Progress(message,fraction);
            },token);
            if(result==GameStatus.Offline){
                bool needsNetwork=GameStore.RequiredVersion>Release.Number(GameStore.BuildTag) && (!GameStore.Installed || GameStore.UpdateRequired);
                SetStatus("Не удалось проверить обновления",needsNetwork?"Для обновления игры подключитесь к интернету.":"","Warning");
            }
            else if(result==GameStatus.Running)SetStatus("Закройте игру для обновления","","Ice");
            else if(result==GameStatus.Ready){
                bool reinstall=action==UpdateAction.Reinstall;
                if(reinstall){profile.ReadGame();SelectMode(false);}
                SetStatus("Готово к запуску",reinstall?"Игра переустановлена. Настройки сброшены.":"Игра установлена.");
            }
            else if(GameStore.Installed)SetStatus("Доступно обновление","Чтобы запустить игру, установите новую версию.","Ice","Доступно обновление "+latest.Tag);
            else SetStatus("Можно установить","Нажмите «Установить игру», чтобы начать установку.","Ice","Доступна версия "+latest.Tag);
            if(latest!=null && !GameStore.UpdateRequired){
                LauncherUpdate.State state;
                try{state=await Task.Run(()=>LauncherUpdate.Inspect(latest));}
                catch(IOException){Notice("Не удалось прочитать файл лаунчера. Повторите проверку.",true);return;}
                catch(UnauthorizedAccessException){Notice("Нет доступа к файлу лаунчера.",true);return;}
                launcherRelease=state==LauncherUpdate.State.Current?null:latest;
                launcherReady=state==LauncherUpdate.State.Ready;
                downloadLauncher=state==LauncherUpdate.State.Available && GameStore.Installed &&
                    profile.Auto && action==UpdateAction.Check && deferredHash!=latest.Hash;
            }
        }catch(OperationCanceledException){
            string help=GameStore.UpdateRequired?"Для запуска игры завершите обновление.":
                GameStore.Installed?"Можно запустить установленную версию.":"Повторите установку, когда будете готовы.";
            SetStatus(checking?"Проверка отменена":unpacking?"Установка отменена":"Загрузка отменена",help,"Muted");
        }catch(WebException e){
            var response=e.Response as HttpWebResponse;
            restricted=response!=null && (response.StatusCode==HttpStatusCode.NotFound || response.StatusCode==HttpStatusCode.Forbidden);
            if(response!=null)response.Dispose();
            string reason=restricted?"Релиз недоступен без авторизации. Войдите в GitHub в браузере, чтобы открыть страницу релиза.":"Проверьте подключение к интернету и повторите попытку.";
            SetStatus(GameStore.UpdateRequired?"Требуется обновление":"Загрузка недоступна",reason,"Warning",
                checking?"Не удалось проверить обновления":"Не удалось загрузить игру");
        }catch(Exception e){SetStatus(checking?"Ошибка проверки":"Ошибка установки",e.GetBaseException().Message,"Error");}
        finally{
            operation.Dispose();operation=null;writing=unpacking=checking=false;
            Get<Grid>("Track").Visibility=Visibility.Collapsed;
            RefreshMenu();
            if(closePending)Close();
            else if(downloadLauncher)UpdateLauncher();
        }
    }
}
