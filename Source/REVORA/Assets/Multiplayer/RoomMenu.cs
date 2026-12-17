using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace Revora {
    internal sealed partial class RoadRoom {
        static readonly Color Ink=new Color32(10,15,27,255),Panel=new Color32(19,28,44,246),
            Pale=new Color32(165,183,208,255),Mint=new Color32(117,235,207,255),White=Color.white;
        static readonly string[] skies={"Сухо","После дождя","Дождь"},levels={"Выкл.","Редкий","Средний","Плотный"};
        static readonly int[] caps={727,900,1100,1300,1500};
        RectTransform root,content,board,route;
        Text heading,subtitle,help,cardTitle,card,toast,code,chatLine,markerHint;
        readonly Text[] names=new Text[8],members=new Text[8],numbers=new Text[8];
        readonly Image[] dots=new Image[8],bars=new Image[13];
        readonly Text[] labels=new Text[13],values=new Text[13];
        readonly Action<int>[] actions=new Action<int>[13];
        Font regular,bold;
        int selected,count,chosen,edit=-1,searchOffset;
        float refresh;
        string buffer="";
        Action<string> commit;
        Keyboard keyboard;
        Vector2 pointer;
        Page chatBack,optionsBack,membersBack,mapBack;
        Texture2D chart;
        RawImage routeImage;
        const float Top=162,Step=38;
        RectTransform Box(Transform parent,string name,float x,float y,float width,float height){
            var t=new GameObject(name,typeof(RectTransform)){layer=5}.GetComponent<RectTransform>();
            t.SetParent(parent,false);t.anchorMin=t.anchorMax=t.pivot=new Vector2(0,1);
            t.anchoredPosition=new Vector2(x,-y);t.sizeDelta=new Vector2(width,height);return t;
        }
        Image Bar(Transform parent,float x,float y,float w,float h,Color color){
            var g=Box(parent,"Line",x,y,w,h).gameObject.AddComponent<Image>();g.color=color;g.raycastTarget=false;return g;
        }
        Text TextAt(Transform parent,float x,float y,float w,float h,int size,Color color,bool strong=false,TextAnchor anchor=TextAnchor.MiddleLeft){
            var t=Box(parent,"Text",x,y,w,h).gameObject.AddComponent<Text>();
            t.font=strong?bold:regular;t.fontSize=size;t.color=color;t.alignment=anchor;
            t.supportRichText=false;t.raycastTarget=false;t.resizeTextForBestFit=true;
            t.resizeTextMinSize=12;t.resizeTextMaxSize=size;t.horizontalOverflow=HorizontalWrapMode.Wrap;
            return t;
        }
        void BuildUI(){
            regular=Resources.Load<Font>("Cluster/ExoText");bold=Resources.Load<Font>("Cluster/ExoDisplay");
            var surface=view.Cluster.Surface.transform;
            for(int i=0;i<8;i++){
                var name=names[i]=TextAt(surface,0,0,195,30,18,White,true,TextAnchor.MiddleCenter);
                name.rectTransform.pivot=new Vector2(.5f,.5f);name.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(1,-2);
                name.enabled=false;
            }
            root=Bar(surface,0,0,0,0,new Color(.018f,.033f,.066f,.94f)).rectTransform;
            root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;
            content=Box(root,"Room",0,0,1280,720);
            content.anchorMin=content.anchorMax=content.pivot=new Vector2(.5f,.5f);
            Bar(content,63,46,5,21,Mint);
            TextAt(content,82,38,580,34,17,Pale,true).text="R E V O R A     /     М У Л Ь Т И П Л Е Е Р";
            heading=TextAt(content,61,73,650,64,43,White,true);
            code=TextAt(content,740,52,471,57,31,Mint,true,TextAnchor.MiddleRight);
            subtitle=TextAt(content,560,106,651,29,17,Pale,false,TextAnchor.MiddleRight);
            for(int i=0;i<bars.Length;i++){
                float y=Top+i*Step;
                bars[i]=Bar(content,64,y,465,34,Panel);
                labels[i]=TextAt(bars[i].transform,14,0,233,34,19,White);
                values[i]=TextAt(bars[i].transform,238,0,212,34,17,Pale,true,TextAnchor.MiddleRight);
            }
            board=Bar(content,567,Top,644,453,Panel).rectTransform;
            cardTitle=TextAt(board,25,15,594,34,21,Mint,true);
            card=TextAt(board,25,62,594,302,20,White,false,TextAnchor.UpperLeft);
            for(int i=0;i<8;i++)members[i]=TextAt(board,25,61+i*36,594,34,18,White);
            Bar(board,25,365,594,1,new Color(.5f,.65f,.8f,.3f));
            chatLine=TextAt(board,25,372,594,70,17,Pale);
            route=Box(board,"Map",20,53,600,300);
            routeImage=route.gameObject.AddComponent<RawImage>();routeImage.raycastTarget=false;
            for(int i=0;i<8;i++){
                dots[i]=Bar(route,0,0,22,22,White);
                numbers[i]=TextAt(dots[i].transform,0,0,22,22,16,Ink,true,TextAnchor.MiddleCenter);
                numbers[i].text=(i+1).ToString();
            }
            markerHint=TextAt(content,568,619,643,35,16,Mint);
            help=TextAt(content,64,657,1150,38,17,Pale);
            toast=TextAt(surface,0,-58,900,68,22,White,true,TextAnchor.MiddleCenter);
            toast.rectTransform.pivot=new Vector2(.5f,1);toast.rectTransform.anchorMin=toast.rectTransform.anchorMax=new Vector2(.5f,1);
            toast.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(2,-2);
            root.gameObject.SetActive(false);
        }
        void CloseUI(){
            EndEdit(false);if(chart)UnityEngine.Object.Destroy(chart);
        }
        internal void Open(Page next,bool gameSettings=false){
            if(!root)BuildUI();
            if(page==Page.Search && next!=Page.Search && !Active)lan.Dispose();
            if(next==Page.Search)lan.Open(false);
            if(next==Page.Chat)chatBack=page;
            if(next==Page.Options)optionsBack=page;
            if(next==Page.Members)membersBack=page;
            if(next==Page.Map){mapBack=page;chosen=FirstFriend();}
            if(next==Page.Create && page==Page.Home){
                map=view.Map;spawn=view.Spawn;sunset=Prefs.Sunset;weather=Prefs.Weather;density=view.Traffic.Level;
            }
            EndEdit(false);
            bool closingPause=page==Page.Pause;
            page=next;selected=0;searchOffset=0;refresh=0;
            if(closingPause)view.Cluster.CloseRoomPause();
            bool overlay=next!=Page.None && next!=Page.Pause;
            view.Cluster.RoomOverlay(overlay);
            root.gameObject.SetActive(overlay);
            if(next==Page.Pause)view.Cluster.OpenRoomPause(gameSettings);
            if(overlay){
                Render();
                if(next==Page.Chat)Edit("",120,Chat);
            }
        }
        int FirstFriend(){foreach(var d in drivers)if(d!=null && d.placed && d.id!=local)return d.id;return local;}
        void EndEdit(bool save){
            if(edit<0)return;
            if(keyboard!=null)keyboard.onTextInput-=Typed;
            keyboard=null;edit=-1;
            var callback=commit;commit=null;
            if(save)callback?.Invoke(buffer.Trim());
            buffer="";refresh=0;
        }
        int maxChars;
        void Edit(string text,int max,Action<string> save){
            EndEdit(false);edit=selected;buffer=text;maxChars=max;commit=save;
            keyboard=Keyboard.current;if(keyboard!=null)keyboard.onTextInput+=Typed;
            refresh=0;
        }
        void Typed(char c){
            if(edit<0 || char.IsControl(c) || c=='<' || c=='>' || char.IsSurrogate(c) || buffer.Length>=maxChars)return;
            buffer+=c;refresh=0;
        }
        void Row(string text,string value,Action<int> change,bool secret=false){
            int i=count++;
            bars[i].gameObject.SetActive(true);actions[i]=change;
            bool focus=i==selected;
            bars[i].color=focus?Mint:Panel;labels[i].color=focus?Ink:White;values[i].color=focus?Ink:Pale;
            labels[i].text=text;
            if(i==edit)value=buffer;
            if(secret)value=value.Length==0 && edit!=i?"Без пароля":new string('•',value.Length);
            values[i].text=value+(i==edit?"|":"");
            labels[i].rectTransform.sizeDelta=new Vector2(value.Length==0 && edit!=i?432:224,34);
        }
        void Button(string text,Action action)=>Row(text,"",_=>action());
        static int Cycle(int x,int step,int n)=>(x+n+step)%n;
        static string Yes(bool x)=>x?"Вкл.":"Выкл.";
        string RouteName=>map==1?"Bayside Expressway":"Кедровый перевал";
        string Rules=>RouteName+"    /    "+(sunset==1?"Закат":"Ночь")+"    /    "+skies[weather]+"    /    "+levels[density];
        string Power=>cap==1500?"Без ограничения":cap+" л.с.";
        void Options(){
            void Change(Action change,bool reset=false){
                if(Active && !Host){Notify("Настройки комнаты меняет хост.");return;}
                change();if(Host)Settings(reset);
            }
            if(!Racing){
                Row("Карта",RouteName,_=>Change(()=>map=1-map,true));
                if(map==1)Row("Место старта",Expressway.Names[spawn],d=>Change(()=>spawn=Cycle(spawn,d,4),true));
                Row("Время суток",sunset==1?"Закат":"Ночь",_=>Change(()=>sunset=1-sunset,true));
            }
            Row("Погода",skies[weather],d=>Change(()=>weather=Cycle(weather,d,3),true));
            Row("Трафик",levels[density],d=>Change(()=>density=Cycle(density,d,4),true));
            Row("Места",limit+" / 8",d=>Change(()=>{int min=Max(Count,2);limit=min+Cycle(limit-min,d,9-min);}));
            if(!Racing){
                Row("Мощность",Power,d=>Change(()=>cap=caps[Cycle(Array.IndexOf(caps,cap),d,caps.Length)],true));
                Row("Столкновения",Yes(hits),_=>Change(()=>hits=!hits,true));
            }
            Row("Телепортация",allowWarp?"Все игроки":"Только хост",_=>Change(()=>allowWarp=!allowWarp));
        }
        void Invitation(){
            Button("Скопировать код",()=>{GUIUtility.systemCopyBuffer=link.Code;Notify("Код скопирован.");});
            if(!cloud)Button("Скопировать IP",()=>{GUIUtility.systemCopyBuffer=link.Address;Notify("IP скопирован.");});
        }
        void Render(){
            count=0;refresh=Now+.15f;
            bool room=local>=0 && stage!=Stage.Connecting;
            heading.text=page switch{Page.Create=>"Создать комнату",Page.Join=>"Подключение",Page.Search=>"Локальные комнаты",
                Page.Lobby=>"Комната",Page.Options=>"Настройки комнаты",Page.Members=>"Игроки",Page.Map=>"Карта заезда",
                Page.Chat=>"Чат комнаты",Page.Wait=>Racing?"Подготовка заезда":"Подключение…",_=>"Мультиплеер"};
            code.text=room?"Код   "+link.Code:"";
            subtitle.text=room?Rules:"BMW M5 G90     /     до 8 игроков";
            markerHint.text="";
            help.text="↑ ↓   Выбор       ← →   Изменить       Enter / A   Подтвердить       Esc / B   Назад";
            route.gameObject.SetActive(page==Page.Map);
            foreach(var m in members)m.enabled=false;
            card.enabled=true;cardTitle.text="ВМЕСТЕ НА ДОРОГЕ";
            card.text="Создайте комнату и отправьте код друзьям.\n\nДля игры через интернет выберите Unity Relay.\nВ одной сети или через VPN можно войти по IP или найти комнату в списке LAN.";
            chatLine.text="Настройте машину в разделе «Автомобили» перед подключением.";
            if(room){
                card.enabled=false;cardTitle.text=$"ИГРОКИ    {Count} / {limit}         •         "+(passwordSet?"С паролем":"Без пароля");
                int n=0;
                foreach(var d in drivers)if(d!=null){
                    var m=members[n++];m.enabled=true;
                    string state=d.id==0?"Хост":Racing?d.loaded?"В игре":"Загрузка":d.ready?"Готов":"Не готов";
                    m.text=$"{d.id+1}     {d.name}"+(d.id==local?"   (вы)":"")+$"     /     {Min(cap,d.spec.hp)} л.с.     /     {state}"+(d.id==0?"":$"     {d.ping} мс");
                    m.color=d.ready?White:Pale;
                }
                chatLine.text=chat.Count==0?"Enter в заезде — чат.   M — карта.   N — коробка передач.":chat[^1];
                markerHint.text="Мощность: "+Power+"     •     Контакт: "+Yes(hits)+"     •     ТП: "+(allowWarp?"все":"хост");
            }
            switch(page){
                case Page.Home:
                    Button("Создать комнату",()=>Open(Page.Create));
                    Button("Войти по коду или IP",()=>Open(Page.Join));
                    Button("Найти в локальной сети",()=>Open(Page.Search));
                    Row("Никнейм",nick,_=>Edit(nick,16,s=>nick=s));
                    Button("Главное меню",()=>Open(Page.None));break;
                case Page.Create:
                    Row("Подключение",cloud?"Unity Relay":"IP / LAN",_=>cloud=!cloud);
                    if(!cloud)Row("Адрес для друзей",addresses[address].ToString(),d=>address=Cycle(address,d,addresses.Count));
                    Row("Никнейм",nick,_=>Edit(nick,16,s=>nick=s));
                    Row("Пароль",password,_=>Edit(password,32,s=>password=s),true);
                    Button("Настройки комнаты",()=>Open(Page.Options));
                    Button("Создать",()=>Connect(true));Button("Назад",Back);
                    cardTitle.text="ПАРАМЕТРЫ СЕССИИ";
                    card.text=Rules+"\n\nЛимит: "+limit+"    /    "+Power+"\nСтолкновения: "+Yes(hits)+"\nТелепортация: "+(allowWarp?"Все игроки":"Только хост")+
                        (cloud?"\n\nИнтернет через Unity Relay. Друзьям достаточно кода и пароля, если он задан.":"\n\nКод IP содержит выбранный адрес. Вне LAN используйте доступный адрес хоста и UDP 28470.");
                    break;
                case Page.Join:
                    Row("Никнейм",nick,_=>Edit(nick,16,s=>nick=s));
                    Row("Код или IPv4",target,_=>Edit(target,32,s=>target=s));
                    Row("Пароль",password,_=>Edit(password,32,s=>password=s),true);
                    Button("Вставить приглашение",()=>target=Clean(GUIUtility.systemCopyBuffer,32).Trim());
                    Button("Подключиться",()=>Connect(false));Button("Назад",Back);
                    card.text="Выберите строку и нажмите Enter, чтобы изменить её. Поддерживается вставка Ctrl + V.\n\nКод Unity Relay работает через интернет. Для кода IP-XXXXXXXX нужна связь с адресом хоста.";break;
                case Page.Search:
                    cardTitle.text="ПОИСК  /  LAN";card.text="Список обновляется автоматически. Выберите комнату, чтобы перейти к вводу пароля.";
                    if(lan.Found.Count==0)card.text+="\n\nПока нет доступных комнат.";
                    if(searchOffset>=lan.Found.Count)searchOffset=0;
                    for(int i=searchOffset;i<Min(searchOffset+9,lan.Found.Count);i++){
                        var offer=lan.Found[i];
                        Button(offer.label+"     "+offer.address,()=>{target=offer.address;Open(Page.Join);});
                    }
                    if(lan.Found.Count>9)Button("Следующие комнаты",()=>{searchOffset+=9;selected=0;});
                    Button("Назад",Back);break;
                case Page.Options:
                    Options();
                    if(Active && !Host)help.text="Только просмотр    •    Настройки комнаты меняет хост    •    Esc / B   Назад";
                    if(Racing){
                        Invitation();
                        if(Host){
                            Button("Управление игроками",()=>Open(Page.Members));
                            Button("Вернуть всех в лобби",Return);
                        }
                    }
                    Button("Готово",Back);break;
                case Page.Lobby:
                    if(Host)Button("Начать заезд",Launch);
                    else Button(drivers[local].ready?"Отменить готовность":"Я готов",Ready);
                    Button("Настройки игры",()=>Open(Page.Pause,true));
                    Button("Настройки комнаты",()=>Open(Page.Options));
                    Invitation();
                    Button("Чат комнаты",()=>Open(Page.Chat));
                    if(Host)Button("Управление игроками",()=>Open(Page.Members));
                    Button(Host?"Закрыть комнату":"Выйти из комнаты",()=>Leave());break;
                case Page.Members:
                    foreach(var d in drivers)if(d!=null && d.id!=0)Button("Исключить   /   "+d.name,()=>Kick(d.id));
                    Button("Назад",Back);break;
                case Page.Chat:
                    foreach(var m in members)m.enabled=false;
                    card.enabled=true;cardTitle.text="СООБЩЕНИЯ";
                    card.text=chat.Count==0?"Сообщений пока нет.":string.Join("\n",chat.GetRange(Max(0,chat.Count-8),Min(8,chat.Count)));
                    chatLine.text=edit>=0?buffer+"|":"Выберите «Написать».";
                    Button("Написать",()=>Edit("",120,Chat));Button("Назад",Back);break;
                case Page.Wait:
                    if(Racing && stage==Stage.Countdown)heading.text="Старт через   "+Max(1,CeilToInt(beginAt-Now));
                    if(!view.Loading)Button("Отменить",()=>Leave());break;
                case Page.Map:MapPanel();break;
            }
            if(edit>=0)help.text="Введите текст    •    Ctrl + A   Очистить    •    Ctrl + V   Вставить    •    Enter   Готово    •    Esc   Отмена";
            for(int i=count;i<bars.Length;i++)bars[i].gameObject.SetActive(false);
            selected=Clamp(selected,0,Max(0,count-1));
            if(Now<noticeUntil)markerHint.text=notice;
        }
        void MapPanel(){
            if(!chart){
                chart=new Texture2D(600,300,TextureFormat.RGBA32,false);
                routeImage.texture=chart;mapPixels=new Color32[600*300];
            }
            foreach(var m in members)m.enabled=false;
            foreach(var dot in dots)dot.gameObject.SetActive(false);
            if(chosen<0 || chosen==local || drivers[chosen]?.placed!=true)chosen=FirstFriend();
            var own=drivers[local].world;
            float span=map==1?700:ForestPass.Length*.5f;
            foreach(var d in drivers)if(d!=null)span=Max(span,Abs(d.world.z-own.z)*1.12f);
            cardTitle.text=RouteName+"    /    "+(map==1?$"± {span/1000:F1} км":"4,8 км");
            float baseZ=map==1?own.z-span:0;
            float range=map==1?2*span:ForestPass.Length;
            float X(float z)=>map==1?Expressway.Center(z-Round(z/Expressway.Period)*Expressway.Period):ForestPass.Center(z);
            float scale=map==1?1.38f:9;
            // Draw the same road functions as the streamer, with exaggerated
            // lateral scale so both the curves and lane positions stay legible.
            var pixels=mapPixels;
            for(int y=0;y<300;y++){
                int x0=Clamp(300+RoundToInt(X(baseZ+range*y/299)*scale),8,591);
                int x1=Clamp(300+RoundToInt(X(baseZ+range*(y+1)/299)*scale),8,591);
                for(int x=0;x<600;x++){
                    int dx=Max(x-Min(x0,x1)-Abs(x1-x0),Min(x0,x1)-x);
                    pixels[x+y*600]=dx<=4?new Color32(86,118,147,255):x%50==0 || y%50==0?
                        new Color32(33,50,68,255):new Color32(12,21,34,255);
                }
                if(y%9<5)pixels[x0+y*600]=new Color32(211,228,235,255);
            }
            chart.SetPixels32(pixels);chart.Apply();
            foreach(var d in drivers)if(d!=null && d.placed){
                int i=d.id;var dot=dots[i];dot.gameObject.SetActive(true);
                bool mine=i==local;
                dot.color=mine?Mint:i==chosen?new Color(1,.7f,.32f):White;
                float y=Clamp(300-(d.world.z-baseZ)/range*300,12,288);
                float x=Clamp(300+d.world.x*scale,16,585);
                int shift=x>393?-25:25;
                for(int k=0;k<i;k++)if(dots[k].gameObject.activeSelf){
                    var pt=dots[k].rectTransform.anchoredPosition;
                    if(Abs(y+pt.y-11)<23 && Abs(x-pt.x-11)<23){x=pt.x+11+shift;k=-1;}
                }
                dot.rectTransform.anchoredPosition=new Vector2(x-11,11-y);
                float diff=d.world.z-own.z;
                string delta=mine?"Вы":(diff>=0?"+":"−")+(Abs(diff)<1000?$"{Abs(diff):F0} м":$"{Abs(diff)/1000:F1} км");
                Row((i+1)+"   "+d.name,delta,_=>{if(!mine)chosen=i;});
            }
            if(Host)Row("Телепортация",allowWarp?"Все игроки":"Только хост",_=>{allowWarp=!allowWarp;Settings();});
            if(chosen!=local && chosen>=0 && (Host || allowWarp))Button("Телепортироваться к "+drivers[chosen].name,()=>Teleport(chosen));
            Button("Закрыть карту",Back);
            chatLine.text=chosen==local?"Вы одни на карте.":!Host && !allowWarp?"Телепортация доступна только хосту.":
                "Выбран игрок: "+drivers[chosen].name+"    •    Нажмите на номер или имя, затем на кнопку перемещения.";
            markerHint.text="Бирюзовый — вы     /     Оранжевый — выбранный игрок";
        }
        Color32[] mapPixels;
        void Back(){
            switch(page){
                case Page.None:Open(Page.Pause);break;
                case Page.Options:Open(optionsBack);break;
                case Page.Members:Open(membersBack);break;
                case Page.Chat:Open(chatBack);break;
                case Page.Lobby:Open(Page.Pause);break;
                case Page.Map:Open(mapBack);break;
                case Page.Home:Open(Page.None);break;
                case Page.Wait:if(!view.Loading)Leave();break;
                default:Open(Page.Home);break;
            }
        }
        void DrawUI(){
            if(!root)return;
            if(root.gameObject.activeSelf && Now>=refresh)Render();
            toast.enabled=page==Page.None && Racing && (Now<noticeUntil || !Host && Now-heard>2);
            if(toast.enabled)toast.text=!Host && Now-heard>2?"Восстановление связи с хостом…":notice;
        }
        internal bool Handle(Keyboard k,Mouse mouse,Gamepad pad){
            if(page==Page.Pause)return view.Cluster.Handle(k,mouse);
            bool Hit(Key key)=>k!=null && k[key].wasPressedThisFrame;
            bool enter=Hit(Key.Enter)||Hit(Key.NumpadEnter)||pad?.buttonSouth.wasPressedThisFrame==true;
            bool esc=Hit(Key.Escape)||pad?.buttonEast.wasPressedThisFrame==true||pad?.startButton.wasPressedThisFrame==true;
            if(page==Page.None){
                if(!Driving)return false;
                if(Hit(Key.M) || pad?.selectButton.wasPressedThisFrame==true)Open(Page.Map);
                else if(Hit(Key.Enter))Open(Page.Chat);
                else if(Hit(Key.Escape) || pad?.startButton.wasPressedThisFrame==true)Open(Page.Pause);
                else return false;
                return true;
            }
            if(view.Loading)return true;
            if(edit>=0){
                if(esc || enter){
                    EndEdit(enter && !esc);
                    if(page==Page.Chat)Back();
                }else if(k!=null){
                    if(Hit(Key.Backspace) && buffer.Length>0)buffer=buffer[..^1];
                    if(k.ctrlKey.isPressed && Hit(Key.A))buffer="";
                    if(k.ctrlKey.isPressed && Hit(Key.V))buffer=Clean(buffer+GUIUtility.systemCopyBuffer,maxChars);
                    if(Hit(Key.Backspace)||k.ctrlKey.isPressed)refresh=0;
                }
                return true;
            }
            if(esc || page==Page.Map && (Hit(Key.M)||pad?.selectButton.wasPressedThisFrame==true)){Back();return true;}
            if(count==0)return true;
            int delta=(Hit(Key.DownArrow)||Hit(Key.S)||pad?.dpad.down.wasPressedThisFrame==true||pad?.leftStick.down.wasPressedThisFrame==true?1:0)-
                (Hit(Key.UpArrow)||Hit(Key.W)||pad?.dpad.up.wasPressedThisFrame==true||pad?.leftStick.up.wasPressedThisFrame==true?1:0);
            int step=(Hit(Key.RightArrow)||pad?.dpad.right.wasPressedThisFrame==true||pad?.leftStick.right.wasPressedThisFrame==true?1:0)-
                (Hit(Key.LeftArrow)||pad?.dpad.left.wasPressedThisFrame==true||pad?.leftStick.left.wasPressedThisFrame==true?1:0);
            if(mouse!=null && Cursor.visible){
                var p=mouse.position.ReadValue();bool click=mouse.leftButton.wasPressedThisFrame;
                if(p!=pointer || click){
                    pointer=p;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(content,p,null,out var pt);
                    pt=new Vector2(pt.x+640,360-pt.y);
                    int i=FloorToInt((pt.y-Top)/Step);
                    if(pt.x>=64 && pt.x<529 && i>=0 && i<count){
                        if(i!=selected){selected=i;refresh=0;}
                        if(click){enter=true;step=pt.x>=301 && pt.x<402?-1:1;}
                    }else if(page==Page.Map && click){
                        for(int j=0;j<8;j++)if(j!=local && dots[j].gameObject.activeSelf &&
                            RectTransformUtility.RectangleContainsScreenPoint(dots[j].rectTransform,p,null)){chosen=j;refresh=0;break;}
                    }
                }
            }
            if(delta!=0){selected=Cycle(selected,delta,count);refresh=0;view.Sound.CueSound(Cue.Move);}
            if(enter || step!=0 && values[selected].text.Length>0){
                view.Sound.CueSound(Cue.Select);actions[selected]?.Invoke(step<0?-1:1);refresh=0;
            }
            return true;
        }
        readonly Rect[] nameBounds=new Rect[8];
        internal void Labels(Camera camera){
            if(!root)return;
            int used=0;
            float scale=view.Cluster.Surface.scaleFactor;
            for(int i=0;i<8;i++){
                var d=drivers[i];var t=names[i];
                if(!Driving || page!=Page.None || i==local || d==null || !d.placed || !d.visible || !d.car){t.enabled=false;continue;}
                var p=d.car.transform.position+Vector3.up*2.08f;
                var s=camera.WorldToScreenPoint(p);
                if(s.z<1 || s.z>135 || s.x<0 || s.x>Screen.width || s.y<0 || s.y>Screen.height ||
                    Physics.Linecast(camera.transform.position,p,Expressway.WallMask|Expressway.RoadMask,QueryTriggerInteraction.Ignore)){
                    t.enabled=false;continue;
                }
                t.text=d.name;t.enabled=true;
                float width=(Min(195,t.preferredWidth)+8)*scale;
                var rect=new Rect(s.x-width*.5f,s.y-12*scale,width,24*scale);
                for(int j=0;j<used;j++)if(rect.Overlaps(nameBounds[j])){
                    rect.y=nameBounds[j].yMax+scale;j=-1;
                }
                nameBounds[used++]=rect;
                t.rectTransform.position=rect.center;
            }
        }
    }
}
