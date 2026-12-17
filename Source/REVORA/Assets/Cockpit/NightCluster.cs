using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Revora {
    // The overlay renders at window resolution, independent of the 3D render scale.
    public sealed class NightCluster : MonoBehaviour {
        static readonly Color Ink=new Color32(10,14,24,255),Mint=new Color32(151,160,189,255),
            Soft=new Color32(172,195,211,255),Red=new Color32(255,66,100,255);
        static readonly string[] Main={"Начать заезд","Выбор карты","Мультиплеер","Автомобили","Настройки","Управление","Выйти из игры"};
        static readonly string[] Pause={"Продолжить","Вернуться на дорогу","Начать заново","Настройки","Управление","Автомобили","Главное меню","Выйти из игры"};
        static readonly string[] RoomPause={"Продолжить","Настройки игры","Настройки комнаты","Управление","Карта и игроки","Чат комнаты","Вернуться на дорогу","Выйти из комнаты"};
        static readonly string[] LobbyPause={"Вернуться в лобби","Настройки игры","Настройки комнаты","Управление"};
        static readonly string[] Route={"Карта","Место старта","Время суток","Погода","Трафик","Начать заезд","Назад"};
        static readonly string[] Garage={"Автомобиль","Цвет кузова","Режим","Привод","Коробка","Подсветка","Зажигание","Тюнинг","Назад"};
        static readonly string[] Tuning={"Конфигурация","Мощность","Тяга на низах","Отклик газа","Ограничитель","Шины","Тормоза","Вернуть заводские","Назад"};
        static readonly string[] Brakes={"Тормозное усилие","Эффективность","Баланс спереди","Сбросить тормоза","Назад"};
        static readonly string[] BrakeTips={
            "Меняет давление в системе на любой скорости.\nЧем выше усилие, тем сильнее торможение.",
            "Меняет хватку колодок на высокой скорости.\nПо мере замедления эффект плавно ослабевает.",
            "Доля усилия на передней оси. Сдвиг назад помогает\nдовернуть машину, но снижает устойчивость.",
            "Заводские тормоза: усилие и эффективность 100 %,\nбаланс между осями 60 : 40."
        };
        static readonly string[] Weather={"Сухо","После дождя","Дождь"},Modes={"Comfort","Sport","Sport+"};
        static readonly string[] Options={"Графика","Лимит FPS","Спидометр","Громкость","ABS и антибукс","Камера","Вибрация","Трафик","Руль и водитель","Блюр спидометра","Назад"};
        // Traffic is shared. Only the room settings may modify it online.
        static readonly int[] PersonalRows={0,1,2,3,4,5,6,8,9,10};
        static readonly string[] LocalOptions=System.Array.ConvertAll(PersonalRows,i=>Options[i]);
        static readonly string[] Video={"Качество","Окно","Масштаб 3D","Сглаживание","Тени","Свечение","Зеркала","Цель GPU","Дальность шоссе","Отражения","Motion blur","Брызги и дым","Назад"};
        static readonly string[] Handling={"Чувствительность","Поворот руля","Возврат руля","Мёртвая зона","Нелинейность","Стабилизация","Езда одной рукой","Камера сзади","Эффект скорости","Назад"};
        static readonly string[] Seat={"Высота","Вперёд / назад","По горизонтали","Наклон","Угол обзора","Динамика","Neck FX","Сбросить","Назад"};
        static readonly string[] Keys={"W / S     Газ и тормоз, задний ход","A / D     Поворот руля","Пробел     Ручной тормоз","1 / 2 / 3     Сзади / салон / капот","L / G     Ближний свет и габариты","R     На дорогу     /     H     Спидометр","F11     Полный экран / окно","Назад"};
        static readonly string[] Exit={"Остаться","Выйти на рабочий стол"};
        static readonly string[] PadKeys={"RT / LT     Газ и тормоз, задний ход","LS     Руль     /     RS     Обзор","A     Ручной тормоз     /     X     Фары","LB     Камера     /     RB     Вид назад","Y     ABS и антибукс","B     Вернуться на дорогу","↑     Спидометр     /     Start     Пауза","Назад"};
        readonly Text[] rows=new Text[13],values=new Text[13];
        readonly RawImage[] strips=new RawImage[13];
        readonly RawImage[] gauges=new RawImage[4];
        readonly Text[] gaugeLabels=new Text[4];
        GameObject tuning;
        Text spec,compound,section,tuningHint;
        float adjustAt,activeUntil;
        int adjusting;
        public bool Animating=>Time.unscaledTime<activeUntil || held!=0 || adjusting!=0 || view.Loading;
        RawImage shade,cover,rule,veil;
        RectTransform logo,mapPanel;
        float repeatAt;
        int held;
        Font display,regular;
        Text gear,driveMode,title,footer,location,model;
        RectTransform hud,menu;
        readonly Text[] digits=new Text[6];
        readonly RawImage[] needles=new RawImage[6];
        float rpm=790,velocity,changedAt;
        int reading,previous;
        static readonly string[] Numbers={"0","1","2","3","4","5","6","7","8","9"};
        RawImage headlamp;
        Canvas canvas;
        M6View view;
        int selection,screen;
        float openedAt;
        Vector2 mouseAt;
        bool home=true;
        RawImage[] cards=new RawImage[2],bars=new RawImage[2];
        Text[] captions=new Text[2];
        Text detail;
        float clickTime=-1;
        bool InRoom=>view.Room?.page==RoadRoom.Page.Pause;
        bool Landing=>home && screen==0 && !InRoom;
        bool fromLobby;
        float RowY(int i)=>Landing?244+52*i:screen==4?160+35*i:screen==1?174+40*i:201+42*i;
        string[] Items=>screen switch {1=>InRoom?LocalOptions:Options,2=>Gamepad.current!=null?PadKeys:Keys,3=>Exit,4=>Video,5=>Seat,6=>Route,7=>Garage,8=>Handling,9=>Tuning,10=>Brakes,_=>InRoom?home?LobbyPause:RoomPause:home?Main:Pause};
        int OptionIndex(int row)=>InRoom?PersonalRows[row]:row;
        bool Adjustable=>screen==9 && selection>=1 && selection<=4 || screen==10 && selection<3;
        public bool Photo=>Paused && cover.enabled;
        public bool Preview=>screen==5 && Paused;
        public bool Paused=>menu && menu.gameObject.activeSelf;
        public bool Visible {get;private set;}=true;
        public Canvas Surface=>canvas;
        internal void RoomOverlay(bool visible){
            foreach(var r in rows)r.canvasRenderer.SetAlpha(visible?0:1);
            foreach(var r in strips)r.canvasRenderer.SetAlpha(visible?0:1);
            logo.gameObject.SetActive(!visible);
        }

        static RectTransform Box(Transform parent,string name,float x,float y,float w,float h){
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            r.gameObject.layer=5;
            r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
            r.anchoredPosition=new Vector2(x,-y);
            r.sizeDelta=new Vector2(w,h);
            return r;
        }
        static RawImage Graphic(Transform parent,string name,float x,float y,float w,float h,Color color){
            var g=Box(parent,name,x,y,w,h).gameObject.AddComponent<RawImage>();
            g.texture=name=="Line"?Texture2D.whiteTexture:Resources.Load<Texture2D>("Cluster/"+name);
            g.raycastTarget=false;g.color=color;
            return g;
        }
        Text Label(Transform parent,string value,float x,float y,float w,float h,int size,Color color,bool bold=false,TextAnchor alignment=TextAnchor.MiddleLeft){
            var t=Box(parent,"Label",x,y,w,h).gameObject.AddComponent<Text>();
            t.font=bold?display:regular;
            t.fontSize=size;t.alignment=alignment;t.color=color;
            t.horizontalOverflow=HorizontalWrapMode.Overflow;t.verticalOverflow=VerticalWrapMode.Overflow;
            t.text=value;t.raycastTarget=false;
            return t;
        }
        public void Setup(M6View owner){
            view=owner;
            Visible=Prefs.Get("Hud",1)==1;
            regular=Resources.Load<Font>("Cluster/ExoText");
            display=Resources.Load<Font>("Cluster/ExoDisplay");
            canvas=new GameObject("REVORA • Instruments",typeof(Canvas)).GetComponent<Canvas>();
            canvas.gameObject.layer=5;
            canvas.transform.SetParent(transform,false);
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect=false;
            var scale=canvas.gameObject.AddComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1280,720);
            scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            hud=Box(canvas.transform,"Tachometer",0,0,256,256);
            hud.anchorMin=hud.anchorMax=hud.pivot=new Vector2(1,0);
            hud.anchoredPosition=new Vector2(-16,0);
            hud.localScale=Vector3.one*.73f;
            Graphic(hud,"Dial",0,0,256,256,Color.white);
            for(int i=0;i<needles.Length;i++){
                var needle=needles[i]=Graphic(hud,"Marker",0,0,256,256,Color.white);
                var r=needle.rectTransform;
                r.pivot=Vector2.one*.5f;r.anchoredPosition=new Vector2(128,-128);
            }
            var window=Box(hud,"Drums",109,161,145,65);
            window.gameObject.AddComponent<RectMask2D>().softness=new Vector2Int(0,6);
            for(int i=0;i<6;i++)
                digits[i]=Label(window,"",0,0,50,68,65,Color.white,true,TextAnchor.MiddleCenter);
            Label(hud,"KM/H",175,137,68,22,16,Soft,true,TextAnchor.MiddleRight);
            gear=Label(hud,"1",103,105,50,44,31,new Color32(150,255,175,255),true,TextAnchor.MiddleCenter);
            driveMode=Label(hud,"",42,198,79,20,14,Red,true,TextAnchor.MiddleCenter);
            headlamp=Graphic(hud,"Beam",78,197,24,18,Mint);
            menu=Box(canvas.transform,"Pause",0,0,1280,720);
            menu.anchorMax=Vector2.one;menu.anchorMin=Vector2.zero;menu.sizeDelta=Vector2.zero;
            cover=Graphic(menu,"Bayside",0,0,0,0,Color.white);
            cover.rectTransform.anchorMin=Vector2.zero;cover.rectTransform.anchorMax=Vector2.one;
            shade=Graphic(menu,"Shade",0,0,0,0,Color.white);
            shade.rectTransform.anchorMax=Vector2.one;shade.rectTransform.anchorMin=Vector2.zero;
            veil=Graphic(menu,"Line",0,0,0,0,new Color(.009f,.019f,.044f,.82f));
            veil.rectTransform.anchorMax=Vector2.one;veil.rectTransform.anchorMin=Vector2.zero;
            logo=Box(menu,"Wordmark",0,0,330,96);
            for(int i=0;i<3;i++){
                var slash=Graphic(logo,"Line",68+i*10,53,6,20,i==2?Color.white:Mint);
                slash.rectTransform.localRotation=Quaternion.Euler(0,0,-23);
            }
            Label(logo,"R E V O R A",111,44,220,36,22,Color.white,true);
            Label(logo,"v"+Application.version,269,45,200,36,15,Soft);
            title=Label(menu,"",64,87,560,84,46,Color.white,true);
            for(int i=0;i<rows.Length;i++){
                float y=229+i*43;
                strips[i]=Graphic(menu,"Line",56,y,405,38,Mint);
                rows[i]=Label(menu,"",81,y-1,368,41,22,Color.white);
                values[i]=Label(menu,"",253,y-1,180,41,18,Soft,true,TextAnchor.MiddleRight);
            }
            rule=Graphic(menu,"Line",64,627,384,1,new Color(.6f,.78f,.93f,.34f));
            footer=Label(menu,"",64,638,600,34,15,Soft);
            var info=Box(menu,"Location",0,0,430,92);
            info.anchorMin=info.anchorMax=info.pivot=new Vector2(1,0);
            info.anchoredPosition=new Vector2(-58,42);
            model=Label(info,"",0,13,430,43,29,Color.white,true,TextAnchor.MiddleRight);
            location=Label(info,"",0,57,430,25,16,Mint,false,TextAnchor.MiddleRight);
            mapPanel=Box(menu,"Routes",506,201,697,340);
            for(int i=0;i<2;i++){
                int x=i*357;
                Graphic(mapPanel,"Line",x,192,340,90,new Color32(15,21,34,255));
                cards[i]=Graphic(mapPanel,i==0?"PassCard":"BayCard",x,0,340,192,Color.white);
                bars[i]=Graphic(mapPanel,"Line",x,192,340,4,Mint);
                captions[i]=Label(mapPanel,i==0?"Кедровый перевал":"Bayside Expressway",x+16,206,310,32,22,Color.white,true);
                Label(mapPanel,i==0?"4,8 км    /    Горная дорога":"∞    /    Шоссе    •    3 + 3 полосы",x+16,241,310,28,16,Mint);
            }
            detail=Label(menu,"",506,497,700,60,17,Soft);
            var hint=Graphic(menu,"Line",498,572,708,75,new Color(.016f,.025f,.045f,.84f));
            Label(hint.transform,"Q / E   Передачи      M   Коробка      I   Запуск\nLaunch Control   •   Полный привод, газ + тормоз на месте",17,5,670,65,17,Soft);
            garageHint=hint.gameObject;
            var plate=Graphic(menu,"Line",631,201,573,332,new Color32(14,20,34,237));
            tuning=plate.gameObject;
            var panel=plate.transform;
            section=Label(panel,"",27,19,350,28,16,Mint,true);
            spec=Label(panel,"",235,14,310,40,25,Color.white,true,TextAnchor.MiddleRight);
            for(int i=0;i<gauges.Length;i++){
                int y=68+34*i;
                gaugeLabels[i]=Label(panel,"",27,y-9,189,25,17,Soft);
                Graphic(panel,"Line",210,y,334,6,new Color32(58,68,88,255));
                gauges[i]=Graphic(panel,"Line",210,y,334,6,Mint);
            }
            Graphic(panel,"Line",27,205,518,1,new Color(.6f,.78f,.93f,.34f));
            compound=Label(panel,"",27,215,520,62,18,Color.white);
            tuningHint=Label(panel,"",27,283,520,28,16,Mint);
            menu.gameObject.SetActive(false);
        }
        GameObject garageHint;
        public void ToggleHud(){Visible=!Visible;Prefs.Put("Hud",Visible?1:0);}
        internal void Home(){
            Time.timeScale=0;
            ShowMenu(true);
            home=true;Page(0);
        }
        public void TogglePause(){
            bool pause=!Paused;
            Time.timeScale=pause?0:1;
            ShowMenu(pause);
            if(pause){home=!view.Started;Page(0);}
        }
        // The same pages run on the live simulation clock during a network drive.
        internal void OpenRoomPause(bool settings){
            home=!view.Room.Driving;
            fromLobby=settings && home;
            ShowMenu(true);
            Page(settings?1:0);
        }
        internal void CloseRoomPause(){
            if(view.Room.Driving)ShowMenu(false);
            else Home();
        }
        void ShowMenu(bool pause){
            if(!pause && !Application.isBatchMode && !RoomTest.Enabled)PlayerPrefs.Save();
            menu.gameObject.SetActive(pause);
            hud.gameObject.SetActive(!pause && Visible);
            view.PauseCamera(pause);
            if(pause){
                openedAt=Time.unscaledTime;
                mouseAt=Mouse.current?.position.ReadValue()??Vector2.zero;
            }
        }
        void Page(int page){
            screen=page;
            held=adjusting=0;repeatAt=Time.unscaledTime+.35f;openedAt=Time.unscaledTime;
            selection=page==2?Items.Length-1:0;
            title.text=page switch {1=>"Настройки",2=>"Управление",3=>"Выйти?",4=>"Графика",5=>"Камера",6=>"Маршрут",7=>"Автомобили",8=>"Руль и водитель",9=>"Тюнинг",10=>"Тормоза",_=>home?"":"Пауза"};
            cover.enabled=(Landing || page==6 || page==9 || page==10 || home && page!=5 && page!=7) && cover.texture;
            shade.color=new Color(1,1,1,cover.enabled?0:page==5?.64f:1);
            veil.enabled=cover.enabled && !Landing;
            rule.enabled=footer.enabled=!Landing;
            model.enabled=location.enabled=!Landing && page!=7 && page!=6;
            garageHint.SetActive(page==7);
            tuning.SetActive(page==9 || page==10);
            mapPanel.gameObject.SetActive(page==6);
            logo.anchoredPosition=Landing?new Vector2(6,-80):Vector2.zero;
            logo.localScale=Vector3.one*(Landing?1.32f:1);
            view.PauseCamera(page!=5);
            footer.text=page==0?"ENTER    Выбрать             ESC    Продолжить":"ENTER    Выбрать             ESC    Назад";
            if(Gamepad.current!=null)footer.text=page==0?"A    Выбрать             B    Продолжить":"A    Выбрать             B    Назад";
            if(page>=4)footer.text="‹  ›    Изменить          ESC / B    Назад";
            if(home && page==0)footer.text="ENTER / A    Выбрать             ↑  ↓    Навигация";
            if(page==2 && view.m6.G90)footer.text=Gamepad.current!=null?
                "↓   Дворники      LS   Сигнал      RS   Дальний свет":
                "V  Дворники    F  Дальний    Z / X  Поворотники    C  Аварийка    J  Сигнал";
            if(InRoom && page==0){
                title.text="Пауза";
                footer.text=home?"Esc / B    Вернуться в лобби":"Esc / B    Продолжить      •      Заезд идёт";
            }
            if(InRoom && page==2)footer.text=Gamepad.current!=null?"Select    Карта      Start    Пауза      LS    Сигнал":"M    Карта      Enter    Чат      N    Коробка      Esc    Пауза";
            Paint();
        }
        void Paint(){
            activeUntil=Time.unscaledTime+.52f;
            if(!Adjustable)adjusting=0;
            var car=view.m6;
            if(screen==9 || screen==10){
                var s=car.Setup;
                bool brakes=screen==10;
                section.text=brakes?"M5  G90      /      ПЕРЕД  :  ЗАД":"M5  G90      /      M HYBRID";
                spec.text=brakes?$"{s.FrontBias}  :  {100-s.FrontBias}":s.Label(0)+"    /    "+s.Label(1);
                compound.text=brakes?BrakeTips[Mathf.Min(selection,3)]:s.Label(5)+"\n"+s.Description;
                tuningHint.text=brakes?"Предел торможения зависит от шин, покрытия и ABS.":"Меняйте параметры, чтобы создать свой профиль.";
                for(int i=0;i<4;i++){
                    gaugeLabels[i].text=brakes?(i<3?Brakes[i]:"Баланс сзади"):Tuning[i+1];
                    float fraction=brakes
                        ?i switch {0=>s.BrakeForce/140f,1=>s.BrakeEfficiency/130f,2=>s.FrontBias*.01f,_=>(100-s.FrontBias)*.01f}
                        :i switch {0=>s.Hp/1500f,1=>s.Low/135f,2=>s.Response/155f,_=>s.Top/450f};
                    gauges[i].rectTransform.sizeDelta=new Vector2(334*fraction,6);
                    gauges[i].color=selection==(brakes?Mathf.Min(i,2):i+1)?Color.white:Mint;
                }
            }
            model.text="BMW M5  G90";
            location.text=(view.Map==0?"Кедровый перевал":"Bayside    /    "+Expressway.Names[view.Spawn])+"    •    "+(Prefs.Sunset==1?"Закат":"Ночь");
            bool routes=screen==6;
            for(int j=0;j<2;j++){
                cards[j].color=view.Map==j?Color.white:new Color(.57f,.60f,.68f,1);
                bars[j].color=view.Map==j?Mint:new Color(.16f,.19f,.26f);
                captions[j].color=view.Map==j?Color.white:Mint;
            }
            detail.text=routes?(view.Map==0?"Правостороннее движение":"Левостороннее движение")+"     /     "+
                (view.Map==0?"Перевал":Expressway.Names[view.Spawn])+"     •     "+(Prefs.Sunset==1?"Закат":"Ночь"):"";
            for(int i=0;i<rows.Length;i++){
                bool show=i<Items.Length,selected=i==selection;
                strips[i].enabled=show;
                rows[i].enabled=values[i].enabled=show;
                if(!show)continue;
                strips[i].rectTransform.sizeDelta=Landing?new Vector2(4,29):new Vector2(405,screen==4?33:38);
                strips[i].color=Landing?(selected?Mint:Color.clear):selected?Mint:new Color(.044f,.058f,.095f,.82f);
                rows[i].text=Items[i];
                if(InRoom && screen==0 && i==7 && view.Room.Host)rows[i].text="Закрыть комнату";
                rows[i].fontSize=Landing?26:screen==2?18:21;
                rows[i].color=Landing?(selected?Color.white:new Color(.73f,.76f,.83f)):selected?Ink:Color.white;
                values[i].color=selected?Ink:Mint;
                string value=screen==4?view.VideoLabel(i):screen==5?view.SeatLabel(i):screen==1?OptionIndex(i) switch {
                    0=>view.VideoLabel(0),1=>view.CapLabel,2=>Visible?"Вкл.":"Выкл.",3=>$"{view.Sound.Volume} %",
                    4=>view.m6.Assists?"Вкл.":"Выкл.",5=>view.CameraMode==1?"Сзади":view.CameraMode==2?"Салон":"Капот",6=>view.Vibration?"Удары":"Выкл.",7=>view.Traffic.Label,9=>view.DialBlur?"Вкл.":"Выкл.",_=>""}:"";
                if(screen==5)value=i==6?M6View.Effects[view.Neck]:i>6?"":value;
                if(screen==6)value=i switch{0=>view.Map==0?"Кедровый":"Bayside",1=>view.Map==0?"Перевал":Expressway.Names[view.Spawn],2=>Prefs.Sunset==0?"Ночь":"Закат",3=>Weather[Prefs.Weather],4=>view.Traffic.Label,_=>""};
                if(screen==8)value=view.HandlingLabel(i);
                if(screen==9)value=car.Setup.Label(i);
                if(screen==10)value=car.Setup.BrakeLabel(i);
                if(screen==7)value=i switch{0=>"BMW M5 G90",1=>M6Drive.PaintNames[car.Paint],2=>Modes[car.Mode],3=>car.RearDrive?"Задний":"Полный",4=>car.Manual?"Ручная":"Автомат",5=>M6View.Colors[car.Ambient],6=>car.Running?"Запущен":"Заглушен",_=>""};
                if(screen==7 && i==7)value=car.Setup.Label(1)+"   ›";
                values[i].text=Landing?"":selected && value!="" && !(screen==1 && (i==0 || i==5) || screen==7 && i==7 || screen==9 && i==6)?$"‹  {value}  ›":selected && value==""?"›":value;
            }
        }
        void ReturnTuningPage(){bool brakes=screen==10;Page(brakes?9:7);selection=brakes?6:7;Paint();}
        void BackFromSettings(){
            if(InRoom && fromLobby){view.Room.Open(RoadRoom.Page.Lobby);return;}
            int row=screen==1?1:3;
            Page(0);
            if(InRoom){selection=row;Paint();}
        }
        void RoomAction(int row){
            var room=view.Room;
            switch(row){
                case 0:room.Open(home?RoadRoom.Page.Lobby:RoadRoom.Page.None);break;
                case 1:Page(1);break;
                case 2:room.Open(RoadRoom.Page.Options);break;
                case 3:Page(2);break;
                case 4:room.Open(RoadRoom.Page.Map);break;
                case 5:room.Open(RoadRoom.Page.Chat);break;
                case 6:room.Recover(view.m6);room.Open(RoadRoom.Page.None);break;
                case 7:room.Leave();break;
            }
        }
        void Choose(int direction=0){
            clickTime=Time.unscaledTime;
            int step=direction<0?-1:1;
            int Cycle(int current,int length)=>(current+step+length)%length;
            var car=view.m6;
            if(screen==9 || screen==10){
                view.Sound.CueSound(Cue.Move);
                if(selection==Items.Length-1){ReturnTuningPage();return;}
                if(selection==Items.Length-2 && direction!=0 && Mouse.current?.leftButton.wasPressedThisFrame!=true)return;
                if(screen==10)car.Setup.ChangeBrake(selection,step);
                else if(selection==6){Page(10);return;}
                else if(selection==7)car.Setup.Restore();
                else car.Setup.Change(selection,step);
                Paint();return;
            }
            if(screen==6 || screen==7){
                view.Sound.CueSound(Cue.Select);
                if(selection==Items.Length-1){Page(0);return;}
                if(screen==6){
                    if(selection==0)Prefs.Put("Map",view.Map=1-view.Map);
                    if(selection==1 && view.Map==1)Prefs.Put("BayStart",view.Spawn=Cycle(view.Spawn,Expressway.Names.Length));
                    if(selection==2)Prefs.Put("Sunset",Prefs.Sunset=1-Prefs.Sunset);
                    if(selection==3)Prefs.Put("Weather",Prefs.Weather=Cycle(Prefs.Weather,3));
                    if(selection==4)view.Traffic.Change(step);
                    if(selection==5){view.Begin();return;}
                }else{
                    if(selection==0)selection=1;
                    else if(selection==1)view.PaintCar(step);
                    else if(selection==2)Prefs.Put("DriveMode",car.Mode=Cycle(car.Mode,3));
                    else if(selection==3)Prefs.Put("RearDrive",(car.RearDrive=!car.RearDrive)?1:0);
                    else if(selection==4)Prefs.Put("Manual",(car.Manual=!car.Manual)?1:0);
                    else if(selection==5)Prefs.Put("Ambient",car.Ambient=Cycle(car.Ambient,5));
                    else if(selection==6)car.Ignition();
                    else if(selection==7){Page(9);return;}
                }
                view.Atmosphere();Paint();return;
            }
            if(screen>=4){
                if(selection==Items.Length-1){view.Sound.CueSound(Cue.Back);Page(1);return;}
                view.Sound.CueSound(Cue.Move);
                if(screen==4)view.VideoChange(selection,direction);
                else if(screen==8)view.HandlingChange(selection,direction);
                else if(selection==6)Prefs.Put("Neck",view.Neck=Cycle(view.Neck,4));
                else view.SeatChange(selection==7?6:selection,direction);
                Paint();return;
            }
            if(screen==1 && selection==3)view.Sound.AdjustVolume(direction);
            view.Sound.CueSound(screen==2 || (screen==1 && selection==Items.Length-1) || (screen==3 && selection==0)?Cue.Back:Cue.Select);
            if(screen==2 || selection==Items.Length-1 && screen==1){BackFromSettings();return;}
            if(screen==3){
                if(selection==0){Page(0);return;}
                #if UNITY_EDITOR
                UnityEditor.EditorApplication.ExitPlaymode();
                #else
                Application.Quit();
                #endif
                return;
            }
            if(screen==1){
                int option=OptionIndex(selection);
                if(option==0){Page(4);return;}
                if(option==1)view.ToggleLimit(direction);
                if(option==2)ToggleHud();
                if(option==4)view.m6.ToggleAssists();
                if(option==5){Page(5);return;}
                if(option==6)view.ToggleVibration();
                if(option==7)view.Traffic.Change(direction);
                if(option==8){Page(8);return;}
                if(option==9)view.ToggleDialBlur();
                Paint();
                return;
            }
            if(InRoom){RoomAction(selection);return;}
            if(home){
                if(selection==0)view.Begin();
                else if(selection==2)view.Room.Open(RoadRoom.Page.Home);
                else Page(selection switch{1=>6,3=>7,4=>1,5=>2,_=>3});
                return;
            }
            if(selection==5){Page(7);return;}
            if(selection==6){home=true;Page(0);return;}
            if(selection>=3){Page(selection>=6?3:selection-2);return;}
            TogglePause();
            if(selection>0)view.ResetCar(selection==2);
        }
        public bool Handle(Keyboard k,Mouse mouse){
            if(view.Loading)return true;
            bool Hit(Key key)=>k!=null && k[key].wasPressedThisFrame;
            if(Hit(Key.F11)){
                view.ToggleFullscreen();
                if(Paused && screen==4)Paint();
            }
            var pad=Gamepad.current;
            bool start=pad?.startButton.wasPressedThisFrame==true;
            if(start || Hit(Key.Escape) || (Paused && pad?.buttonEast.wasPressedThisFrame==true)){
                view.Sound.CueSound(Paused?Cue.Back:Cue.Open);
                if(Paused && (screen==9 || screen==10))ReturnTuningPage();
                else if(InRoom && screen==0)RoomAction(0);
                else if(InRoom && (screen==1 || screen==2))BackFromSettings();
                else if(Paused && screen!=0)Page(screen==4 || screen==5 || screen==8?1:0);
                else if(Paused && home)Page(3);
                else TogglePause();
                return true;
            }
            if(!Paused)return false;
            if(mouse!=null && Cursor.visible){
                Vector2 pos=mouse.position.ReadValue();
                bool click=mouse.leftButton.wasPressedThisFrame;
                if(pos!=mouseAt || click){
                    mouseAt=pos;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(menu,pos,canvas.worldCamera,out var pt);
                    if(click && screen==6 && pt.x>=506 && pt.x<1204 && -pt.y>=201 && -pt.y<=483){
                        Prefs.Put("Map",view.Map=pt.x<855?0:1);
                        view.Sound.CueSound(Cue.Select);Page(6);return true;
                    }
                     for(int i=screen==2?Items.Length-1:0;i<Items.Length;i++){
                          if(!new Rect(56,RowY(i),420,Landing?48:screen==4?35:40).Contains(new Vector2(pt.x,-pt.y)))continue;
                         if(selection!=i && !click)view.Sound.CueSound(Cue.Move);
                         selection=i;Paint();
                         if(click)Choose(pt.x>=255 && pt.x<368?-1:1);
                        return true;
                    }
                }
            }
            int delta=(Hit(Key.DownArrow)||Hit(Key.S)?1:0)-(Hit(Key.UpArrow)||Hit(Key.W)?1:0);
            float axis=pad==null?0:pad.dpad.y.IsActuated(.5f)?pad.dpad.y.ReadValue():pad.leftStick.y.ReadValue();
            int direction=Mathf.Abs(axis)>(held==0?.58f:.38f)?(axis>0?-1:1):0;
            if(direction!=held){
                held=direction;repeatAt=Time.unscaledTime+.35f;
                if(held!=0)delta=held;
            }else if(held!=0 && Time.unscaledTime>=repeatAt){
                delta=held;repeatAt=Time.unscaledTime+.12f;
            }
            if(delta!=0 && screen!=2){view.Sound.CueSound(Cue.Move);selection=(selection+delta+Items.Length)%Items.Length;Paint();}
            if(Hit(Key.Enter)||Hit(Key.Space)||pad?.buttonSouth.wasPressedThisFrame==true)Choose();
            else if(Adjustable){
                float stick=pad?.leftStick.x.ReadValue()??0;
                int d=(k?.rightArrowKey.isPressed==true || pad?.dpad.right.isPressed==true || stick>.6f?1:0)
                    -(k?.leftArrowKey.isPressed==true || pad?.dpad.left.isPressed==true || stick<-.6f?1:0);
                if(d!=0 && (adjusting!=d || Time.unscaledTime>=adjustAt)){
                    Choose(d);adjustAt=Time.unscaledTime+(d==adjusting?.065f:.36f);
                }
                adjusting=d;
            }
            else if((screen==1 || screen>=4) && selection<Items.Length-1 && (Hit(Key.LeftArrow)||Hit(Key.RightArrow)))Choose(Hit(Key.LeftArrow)?-1:1);
            else if((screen==1 || screen>=4) && selection<Items.Length-1 && pad!=null){
                if(pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame)Choose(-1);
                if(pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame)Choose(1);
            }
            return true;
        }
        #if UNITY_EDITOR
        public int Selected=>selection;
        #endif
        public void Draw(){
            if(Paused){
                if(view.Loading){title.text=$"Загрузка    {view.Progress:P0}";logo.gameObject.SetActive(false);}
                else logo.gameObject.SetActive(InRoom || view.Room==null || view.Room.page==RoadRoom.Page.None);
                float t=Mathf.Clamp01((Time.unscaledTime-openedAt)*5);
                if(cover.enabled){
                    float aspect=(float)Screen.width/Mathf.Max(1,Screen.height)/(16f/9);
                    float w=Mathf.Min(1,aspect),h=Mathf.Min(1,1/aspect);
                    cover.uvRect=new Rect((1-w)/2,(1-h)/2,w,h);
                }
                for(int i=0;i<rows.Length;i++){
                    float target=i==selection?12+8*Mathf.Exp(-16*(Time.unscaledTime-clickTime)):0;
                    if(!rows[i].enabled)continue;
                    float y=RowY(i);
                    float left=Landing?90:56;
                    float shift=Mathf.Lerp(strips[i].rectTransform.anchoredPosition.x-left,target,1-Mathf.Exp(-19*Time.unscaledDeltaTime));
                    strips[i].rectTransform.anchoredPosition=new Vector2(left+shift,-y-(Landing?6:0));
                    float baseline=-y+(screen==4?4:1);
                    rows[i].rectTransform.anchoredPosition=new Vector2(left+20+shift-14*(1-t),baseline);
                    values[i].rectTransform.anchoredPosition=new Vector2(253+shift,baseline);
                }
                menu.anchoredPosition=Vector2.zero;
                return;
            }
            if(view.Room!=null && view.Room.page!=RoadRoom.Page.None){hud.gameObject.SetActive(false);return;}
            if(hud.gameObject.activeSelf!=Visible)hud.gameObject.SetActive(Visible);
            if(!Visible)return;
            var car=view.m6;
            rpm=Mathf.SmoothDamp(rpm,car.Rpm,ref velocity,.087f);
            float trail=view.DialBlur?Mathf.Clamp(velocity*.00078f,-13,13):0;
            for(int i=0;i<needles.Length;i++){
                var n=needles[i];
                n.enabled=i==0 || Mathf.Abs(trail)>.45f;
                if(!n.enabled)continue;
                n.rectTransform.localRotation=Quaternion.Euler(0,0,210-rpm*.02625f+trail*i/5);
                Color c=rpm>7000?Red:Color.white;
                c.a=i==0?1:(6-i)*.044f*Mathf.Clamp01(Mathf.Abs(trail)/4);
                n.color=c;
            }
            // Animate the glyphs, not the measurement: both displays read
            // the same physics sample, including during hard braking.
            int speed=car.DisplayKmh;
            if(speed!=reading){
                previous=reading;
                reading=speed;
                if(Mathf.Abs(previous-reading)>1)previous=reading;
                changedAt=Time.time;
            }
            float glide=1-Mathf.SmoothStep(0,1,(Time.time-changedAt)/.046f);
            for(int col=0,unit=1;col<3;col++,unit*=10){
                int now=reading/unit%10,before=previous/unit%10;
                float move=now==before?0:(reading-previous)*glide;
                var digit=digits[col*2];
                digit.text=Numbers[now];
                digit.color=new Color(1,1,1,col>0 && reading<unit?.23f:1);
                digit.rectTransform.anchoredPosition=new Vector2(89-41*col,4-3.5f*move);
                var trace=digits[col*2+1];
                trace.enabled=view.DialBlur && Mathf.Abs(move)>.02f;
                if(!trace.enabled)continue;
                trace.text=Numbers[before];
                trace.color=new Color(1,1,1,.13f*glide);
                trace.rectTransform.anchoredPosition=new Vector2(89-41*col,4+(reading-previous)*(17-9*glide));
            }
            gear.text=car.Gear<0?"R":Numbers[car.Gear];
            headlamp.enabled=car.lamps.lowBeam && !car.Handbrake;
            driveMode.text=!car.Running?"OFF":car.Launch?"LAUNCH":car.Handbrake?"РУЧНИК":!car.Assists?"ABS/TC OFF":car.Manual?"MANUAL":"";
            if(driveMode.text.Length>0)headlamp.enabled=false;
            driveMode.color=Red;
        }
    }
}
