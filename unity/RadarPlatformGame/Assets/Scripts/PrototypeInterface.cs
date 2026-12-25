using System;
using System.Globalization;
using UnityEngine;

// Ekranların yerleşimi burada. Hesap işlemleri GameAccountClient, fizik JumpPrototype içindedir.
public sealed class PrototypeInterface : MonoBehaviour
{
    private enum Page { Home, Account, Levels, Settings, Controls, Run }
    private Page page = Page.Home;
    private JumpPrototype game;
    private GameAccountClient account;
    private Color accent, background;
    private Texture2D backdrop;
    private Texture2D menuShade;
    private Texture2D mapDot;
    private int mapFocus=1;
    private string userName = "", password = "";
    private bool registering, history, diagnostics, hadSession, showFps;
    private GUIStyle label, small, caption, heading, brand, brandShadow, menu, button, field, number;
    private readonly string[] inputNames = { "KEYBOARD", "SIMULATION", "RADAR DEMO", "CAMERA" };

    // Play sırasında kod yenilenirse eski ekrandan kalan GUIStyle nesneleri tekrar kullanılmaz.
    private void OnEnable()
    {
        label = null;
        LoadBackdrop();
    }

    public void Initialize(JumpPrototype owner, GameAccountClient client, Color neon, Color backdropColor)
    {
        game = owner; account = client; accent = neon; background = backdropColor;
        LoadBackdrop();
        showFps = PlayerPrefs.GetInt("NeonLink.ShowFPS", 0) == 1;
    }

    private void Update()
    {
        if (account == null) return;
        bool signedIn = account.CanPlay;
        if (signedIn != hadSession)
        {
            hadSession = signedIn;
            password = ""; mapFocus=1;
            page = signedIn ? Page.Levels : Page.Home;
        }
        // R ile tur sıfırlandığında bölüm seçimine dönülür.
        if (page == Page.Run && !game.HasStarted) page = Page.Levels;
        game.SetWorldVisible(page == Page.Run && signedIn);
    }

    private void OnGUI()
    {
        if (game == null || account == null) return;
        if (label == null || caption == null || menu == null || field == null) CreateStyles();
        // Aynı yerleşim farklı çözünürlüklerde korunur. Görselin en-boy oranı bozulmaz.
        float scale = Mathf.Max(0.1f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));
        Matrix4x4 previous = GUI.matrix;
        Color previousColor = GUI.color;
        bool previousEnabled = GUI.enabled;
        GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
        float width = Screen.width / scale, height = Screen.height / scale;
        try
        {
            if (page == Page.Run && account.CanPlay)
            {
                DrawHud(width, height);
                if (!game.IsRunning) DrawResult(width, height);
                else if (game.Countdown > 0)
                    GUI.Label(new Rect(width / 2 - 90, height / 2 - 80, 180, 150),
                        Mathf.CeilToInt(game.Countdown).ToString(), number);
                else if (game.AwaitingInput)
                {
                    GUI.Label(new Rect(width / 2 - 230, height / 2 - 110, 460, 45),
                        game.SourceSelection switch
                        {
                            1 => "WAITING FOR SIMULATION",
                            2 => "RADAR DEMO",
                            _ => "JUMP TO START",
                        }, heading);
                    GUI.Label(new Rect(width / 2 - 230, height / 2 - 54, 460, 50),
                        game.SourceSelection switch
                        {
                            1 => "Press SPACE or SIM JUMP to start the run.",
                            2 => "When the radar window is ready, move to start.",
                            _ => "Wait for READY in the camera window, then jump.",
                        }, small);
                }
                if (diagnostics) DrawDiagnostics(width, height);
                game.DrawRunFeedback(width,height,small);
            }
            else
            {
                DrawBackdrop(width, height);
                float left = Mathf.Max(76, (width - 1128) / 2);
                switch (page)
                {
                    case Page.Account: DrawAccount(left, height); break;
                    case Page.Levels: DrawLevels(left, width, height); break;
                    case Page.Settings: DrawSettings(left, height); break;
                    case Page.Controls: DrawControls(left, height); break;
                    default: DrawHome(left, height); break;
                }
                GUI.Label(new Rect(left, height - 42, 600, 22), "NEON / LINK     •     RADAR PLATFORM PROTOTYPE", caption);
            }
            if (showFps)
                GUI.Label(new Rect(width - 100, height - 36, 84, 22),
                    Mathf.RoundToInt(1 / Mathf.Max(Time.smoothDeltaTime, 0.001f)) + " FPS", caption);
        }
        finally { GUI.matrix = previous; GUI.color = previousColor; GUI.enabled = previousEnabled; }
    }

    private void DrawBackdrop(float width, float height)
    {
        Fill(new Rect(0, 0, width, height), background);
        Color previous = GUI.color;
        GUI.color = previous * new Color(1, 1, 1, 0.62f);
        if (backdrop != null) GUI.DrawTexture(new Rect(0, 0, width, height), backdrop, ScaleMode.ScaleAndCrop);
        GUI.color = previous;
        // Şehir sağda açık kalır; yazıların arkasında yumuşak mor bir geçiş vardır.
        GUI.DrawTexture(new Rect(0, 0, width, height), menuShade, ScaleMode.StretchToFill);
        Fill(new Rect(0, height - 58, width, 58), new Color(0.055f, 0.025f, 0.13f, 0.76f));
        Fill(new Rect(0, height - 59, width, 1), new Color(0.9f, 0.3f, 0.8f, 0.4f));
    }

    private void LoadBackdrop()
    {
        // Giriş ve oyun aynı resmi kullanır; burada resim sabittir, oyunda NeonStage kaydırır.
        backdrop = Resources.Load<Texture2D>("NeonCityBackdrop");
        if (backdrop == null) backdrop = Resources.Load<Texture2D>("MenuBackdrop");
        if (menuShade != null) return;
        // Ayrı bir yeni görsel yerine küçük bir alfa dokusu: sol koyu/okunur, sağ şehir açık.
        menuShade = new Texture2D(128, 1, TextureFormat.RGBA32, false);
        menuShade.wrapMode = TextureWrapMode.Clamp;
        menuShade.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[128];
        for (int x = 0; x < pixels.Length; x++)
        {
            float blend = Mathf.SmoothStep(0, 1, (x / 127f - 0.15f) / 0.65f);
            pixels[x] = new Color(0.065f, 0.025f, 0.15f, Mathf.Lerp(0.94f, 0.05f, blend));
        }
        menuShade.SetPixels(pixels);
        menuShade.Apply(false, true);
    }

    private void DrawHome(float left, float height)
    {
        // Arayüz koordinatları OnGUI'deki 1280x720 ölçeğindedir; ekran büyüyünce birlikte ölçeklenir.
        float top = Mathf.Max(106, (height - 500) / 2);
        GUI.Label(new Rect(left + 3, top, 450, 24), "MOVE WITH THE SIGNAL", caption);
        GUI.Label(new Rect(left + 2, top + 36, 580, 88), "NEON / LINK", brandShadow);
        GUI.Label(new Rect(left, top + 34, 580, 88), "NEON / LINK", brand);
        Fill(new Rect(left + 3, top + 140, 48, 2), accent);
        Fill(new Rect(left + 57, top + 140, 16, 2), new Color(1, 0.3f, 0.75f));
        GUI.Label(new Rect(left + 3, top + 164, 410, 62), "Find your rhythm.\nMake the jump.", label);
        Rect play = new Rect(left, top + 258, 350, 50);
        Fill(play, new Color(0.2f, 0.09f, 0.35f, 0.65f));
        Fill(new Rect(play.x, play.y, 3, play.height), accent);
        if (MenuButton(new Rect(play.x + 18, play.y, play.width - 18, play.height), "PLAY  ›"))
            page = account.CanPlay ? Page.Levels : Page.Account;
        if(!account.IsAuthenticated && MenuButton(new Rect(left,top+312,350,42),account.IsGuest ? "CONTINUE AS GUEST" : "PLAY AS GUEST")) { account.StartGuestSession(); page=Page.Levels; }
        if (MenuButton(new Rect(left, top + 360, 350, 42), "SETTINGS")) page = Page.Settings;
        if (MenuButton(new Rect(left, top + 408, 350, 42), "HOW TO PLAY")) page = Page.Controls;
        if (MenuButton(new Rect(left, top + 456, 350, 42), "QUIT")) Quit();
    }

    // Kalın kart/gölge yerine resmin üstünde sade, saydam form.
    private void DrawAccount(float left, float height)
    {
        float top = Mathf.Max(95, (height - 510) / 2);
        if (TextButton(new Rect(left, top - 45, 110, 30), "‹  BACK")) { password = ""; page = Page.Home; }
        GUI.Label(new Rect(left, top, 450, 30), "NEON / LINK", caption);
        GUI.Label(new Rect(left - 2, top + 38, 450, 56), registering ? "CREATE ACCOUNT" : "SIGN IN", heading);
        GUI.Label(new Rect(left, top + 108, 400, 30), registering ? "Your next run starts here." : "Continue your run.", small);
        GUI.enabled = !account.IsBusy;
        userName = Input(new Rect(left, top + 172, 380, 52), "USERNAME", "username", userName, false, 32);
        password = Input(new Rect(left, top + 278, 380, 52), "PASSWORD", "password", password, true, 128);
        GUI.Label(new Rect(left, top + 344, 380, 28), "8–128 characters", caption);
        if (ActionButton(new Rect(left, top + 394, 380, 48), account.IsBusy ? "CONNECTING…" : registering ? "CREATE ACCOUNT" : "SIGN IN"))
            account.Authenticate(userName, password, registering);
        if (TextButton(new Rect(left, top + 454, 380, 32), registering ? "Already have an account?  Sign in" : "New here?  Create an account"))
            registering = !registering;
        GUI.enabled = true;
        GUI.Label(new Rect(left, top + 500, 430, 60), account.Message, small);
        if (!account.IsBusy && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return
            && (GUI.GetNameOfFocusedControl() == "username" || GUI.GetNameOfFocusedControl() == "password"))
        {
            account.Authenticate(userName, password, registering);
            Event.current.Use();
        }
    }

    private string Input(Rect rect, string text, string control, string value, bool secret, int length)
    {
        GUI.Label(new Rect(rect.x, rect.y - 28, rect.width, 22), text, caption);
        bool hover = rect.Contains(Event.current.mousePosition);
        // Tüm GUIStyle durumları aynı: Unity'nin varsayılan kabartma/hover dokuları kullanılmaz.
        Fill(rect, new Color(0.16f, 0.08f, 0.26f, hover ? 0.72f : 0.55f));
        Fill(new Rect(rect.x, rect.yMax - 1, rect.width, 1), new Color(0.65f, 0.87f, 0.94f, hover ? 0.55f : 0.25f));
        GUI.SetNextControlName(control);
        return secret ? GUI.PasswordField(rect, value, '•', length, field) : GUI.TextField(rect, value, length, field);
    }

    private void DrawLevels(float left,float width,float height)
    {
        float top=Mathf.Max(100,(height-490)/2);
        GUI.enabled=!account.IsBusy;
        if(TextButton(new Rect(left,top-48,120,30),"‹  HOME")) page=Page.Home;
        if(TextButton(new Rect(width-left-150,top-48,150,30),account.IsGuest ? "LEAVE GUEST" : "SIGN OUT")) account.Logout();
        GUI.Label(new Rect(left,top,720,54),history ? "RECENT RUNS" : "ROOFTOP MAP",heading);
        GUI.Label(new Rect(left,top+62,880,28),account.DisplayName+"  /  "+(history ? "Your latest five results." : "LEFT / RIGHT to explore. ENTER to start."),small);
        if(history) DrawHistory(left,top+125);
        else
        {
            HandleMapKeys();
            for(int i=1;i<PrototypeLevels.Count;i++)
                MapConnection(MapPoint(left,top,i),MapPoint(left,top,i+1),account.IsLevelUnlocked(i+1));
            for(int i=1;i<=PrototypeLevels.Count;i++)
            {
                Vector2 point=MapPoint(left,top,i);
                bool unlocked=account.IsLevelUnlocked(i),completed=account.IsLevelCompleted(i),selected=mapFocus==i;
                Color color=completed ? new Color(.7f,1,.3f) : unlocked ? accent : new Color(.45f,.38f,.56f);
                Rect node=new Rect(point.x-26,point.y-26,52,52);
                if(selected) Fill(new Rect(point.x-34,point.y+31,68,2),color);
                Color previous=GUI.color; GUI.color=color; GUI.DrawTexture(node,MapDot()); GUI.color=previous;
                GUI.Label(new Rect(point.x-11,point.y-15,40,32),i.ToString("00"),label);
                GUI.Label(new Rect(point.x-60,point.y-55,120,22),completed ? "COMPLETED" : unlocked ? "UNLOCKED" : "LOCKED",caption);
                string legend=i switch {1=>"SPIKES / PAD",2=>"LAUNCH / LASER",3=>"GATE / BRIDGE",4=>"STEPS / CHAIN",_=>"TUNNEL / FINAL"};
                GUI.Label(new Rect(point.x-70,point.y+48,166,20),legend,caption);
                if(GUI.Button(node,GUIContent.none,GUIStyle.none)) FocusLevel(i);
            }
            var level=PrototypeLevels.Get(mapFocus);
            GUI.Label(new Rect(left,top+285,620,32),mapFocus.ToString("00")+" / "+level.Name,label);
            GUI.Label(new Rect(left,top+317,600,22),"REQUIRED JUMPS / "+level.RequiredJumps+"  ·  FREE BOUNCES SEPARATE",caption);
            int best=account.BestScore(mapFocus);
            int legacy=account.LegacyBestScore(mapFocus);
            int courseTwo=account.CourseTwoBestScore(mapFocus);
            GUI.Label(new Rect(left+650,top+270,360,22),"BONUS COURSE BEST / "+(best>0 ? best.ToString() : "—"),caption);
            GUI.Label(new Rect(left+650,top+294,360,22),"COURSE 2 BEST / "+(courseTwo>0 ? courseTwo.ToString() : "—"),caption);
            GUI.Label(new Rect(left+650,top+318,360,22),"LEGACY BEST / "+(legacy>0 ? legacy.ToString() : "—"),caption);
            GUI.Label(new Rect(left,top+341,940,24),level.Hint,caption);
            int source=GUI.Toolbar(new Rect(left,top+370,620,38),game.SourceSelection,inputNames,button);
            if(source!=game.SourceSelection) { game.Sound?.PlayClick(); game.SelectSource(source); }
            GUI.Label(new Rect(left,top+414,930,34),SourceHint(),caption);
            GUI.enabled=!account.IsBusy && account.IsLevelUnlocked(mapFocus);
            if(ActionButton(new Rect(left,top+455,250,44),account.IsLevelUnlocked(mapFocus) ? "START RUN / "+mapFocus.ToString("00") : "COMPLETE PREVIOUS RUN")) StartSelectedLevel();
        }
        GUI.enabled=!account.IsBusy;
        if(TextButton(new Rect(left+285,top+460,170,32),history ? "MAP" : "RECENT RUNS")) history=!history;
        if(account.IsAuthenticated && TextButton(new Rect(left+480,top+460,120,32),"REFRESH")) account.Refresh();
        GUI.enabled=true;
        GUI.Label(new Rect(left,top+514,930,40),account.Message,caption);
    }
    private void FocusLevel(int number)
    {
        mapFocus=Mathf.Clamp(number,1,PrototypeLevels.Count);
        if(account.IsLevelUnlocked(mapFocus)) game.SelectLevel(mapFocus);
    }
    private void StartSelectedLevel()
    {
        if(!account.IsLevelUnlocked(mapFocus) || !game.SelectLevel(mapFocus)) return;
        game.RetryRun(); if(game.HasStarted) page=Page.Run;
    }
    private void HandleMapKeys()
    {
        Event e=Event.current;
        if(account.IsBusy || e.type!=EventType.KeyDown) return;
        if(e.keyCode==KeyCode.LeftArrow) FocusLevel(mapFocus-1);
        else if(e.keyCode==KeyCode.RightArrow) FocusLevel(mapFocus+1);
        else if(e.keyCode==KeyCode.Return || e.keyCode==KeyCode.KeypadEnter) StartSelectedLevel();
        else return;
        e.Use();
    }
    // Sade harita: aynı hizada beş düğüm, ok ve simge kalabalığı yok.
    private static Vector2 MapPoint(float left,float top,int number) => new Vector2(left+75+(number-1)*184,top+175);
    private static void MapConnection(Vector2 from,Vector2 to,bool unlocked)
    {
        Vector2 direction=(to-from).normalized;
        Vector2 start=from+direction*32,end=to-direction*32;
        Color color=unlocked ? new Color(.2f,.95f,.9f,.8f) : new Color(.55f,.4f,.7f,.32f);
        float length=Vector2.Distance(start,end);
        if(unlocked) MapLine(start,end,color,3);
        else for(float d=0;d<length;d+=16) MapLine(start+direction*d,start+direction*Mathf.Min(d+8,length),color,2);
    }
    private Texture2D MapDot()
    {
        if(mapDot!=null) return mapDot;
        const int size=64; var colors=new Color[size*size];
        for(int y=0;y<size;y++) for(int x=0;x<size;x++)
        {
            float radius=Vector2.Distance(new Vector2(x,y),Vector2.one*31.5f);
            colors[y*size+x]=radius<28 ? new Color(1,1,1,radius>25 ? .9f : .18f) : Color.clear;
        }
        mapDot=new Texture2D(size,size,TextureFormat.RGBA32,false); mapDot.SetPixels(colors); mapDot.Apply(false,true); return mapDot;
    }
    private static void MapLine(Vector2 start,Vector2 end,Color color,float thickness=2)
    {
        Matrix4x4 matrix=GUI.matrix;
        // Yerel dönüşü mevcut ekran ölçeğinin sağına uygula; 1080p'de pivot iki kez ölçeklenmesin.
        GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(start.x,start.y,0),
            Quaternion.Euler(0,0,Mathf.Atan2(end.y-start.y,end.x-start.x)*Mathf.Rad2Deg),Vector3.one);
        Fill(new Rect(0,-thickness/2,Vector2.Distance(start,end),thickness),color);
        GUI.matrix=matrix;
    }
    private static void MapIcon(Vector2 p,PrototypeLevels.HazardType type,Color color)
    {
        if(type==PrototypeLevels.HazardType.Spikes)
        { MapLine(p+new Vector2(-9,7),p+new Vector2(0,-7),color); MapLine(p+new Vector2(0,-7),p+new Vector2(9,7),color); }
        else if(type==PrototypeLevels.HazardType.Gap)
        { MapLine(p+new Vector2(-11,-4),p+new Vector2(-4,-4),color); MapLine(p+new Vector2(4,-4),p+new Vector2(11,-4),color); MapLine(p+new Vector2(-4,-4),p+new Vector2(-4,5),color); }
        else if(type==PrototypeLevels.HazardType.SawRoller)
        {
            for(int i=0;i<12;i++)
            { float a=i*Mathf.PI/6,b=(i+1)*Mathf.PI/6; MapLine(p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*9,p+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*9,color); }
            MapLine(p-Vector2.up*5,p+Vector2.up*5,color);
        }
        else if(type==PrototypeLevels.HazardType.Drone)
        { MapLine(p+Vector2.left*10,p+Vector2.up*7,color); MapLine(p+Vector2.up*7,p+Vector2.right*10,color); MapLine(p+Vector2.right*10,p-Vector2.up*7,color); MapLine(p-Vector2.up*7,p+Vector2.left*10,color); }
        else
        {
            MapLine(p+new Vector2(-9,-7),p+new Vector2(-9,7),color); MapLine(p+new Vector2(9,-7),p+new Vector2(9,7),color);
            MapLine(p+Vector2.left*9,p+Vector2.right*9,color);
            if(type==PrototypeLevels.HazardType.PulseGate) MapLine(p-Vector2.up*7,p+Vector2.up*7,color);
            if(type==PrototypeLevels.HazardType.CrumbleTile) MapLine(p+new Vector2(-5,7),p+new Vector2(3,-7),color);
            if(type==PrototypeLevels.HazardType.BouncePad) MapLine(p+new Vector2(-7,2),p+new Vector2(0,-5),color);
        }
    }

    private string SourceHint()
    {
        if (game.IsCameraPractice) return "Open the Python camera window and follow its framing instructions.";

        return game.SourceSelection == 2 ? "Motion demo: the radar can react to movements other than jumps. Select CAMERA for jump tracking."
            : game.SourceSelection == 1 ? "After the countdown, press SPACE or SIM JUMP. Python simulator events also work."
            : "Automatic movement. Press SPACE to jump. Press R to return to run selection.";
    }

    // HUD tamamen saydamdır. İlerleme çizgisi, yüzdelik gösterge ve geniş üst kart yoktur.
    private void DrawHud(float width, float height)
    {
        GUI.Label(new Rect(36, 28, 330, 26), game.LevelNumber.ToString("00") + "  /  " + game.LevelName, caption);
        GUI.Label(new Rect(36, 56, 270, 24), account.DisplayName, small);
        GUI.Label(new Rect(width/2-230,30,460,28),"SCORE "+game.Score+"   BONUS +"+game.BonusScore+"   x"+game.PassMultiplier,small);
        GUI.enabled = !account.IsBusy;
        if (game.IsRunning && TextButton(new Rect(width - 328, 26, 90, 30), "RETRY")) game.RetryRun();
        if (TextButton(new Rect(width - 225, 26, 90, 30), "MENU")) { game.ReturnToLobby(); page = Page.Levels; }
        GUI.enabled = true;
        if (TextButton(new Rect(width - 122, 26, 90, 30), "DEBUG")) diagnostics = !diagnostics;
        GUI.Label(new Rect(36, height - 42, 350, 22), game.SourceLabel, caption);
        if (game.SourceSelection == 1 && game.IsRunning)
        {
            GUI.enabled = game.CanSimulateJump;
            if (ActionButton(new Rect(36, height - 108, 210, 46), "SIM JUMP  /  SPACE")) game.SimulateJump();
            GUI.enabled = true;
        }
        if (game.SourceSelection != 0 && game.IsRunning)
            GUI.Label(new Rect(36, 92, width - 310, 62), game.InputStatus, small);
    }

    private void DrawResult(float width, float height)
    {
        float left = (width - 530) / 2, top = (height - 300) / 2;
        Fill(new Rect(left - 28, top - 22, 586, 350), new Color(0.015f, 0.025f, 0.055f, 0.72f));
        bool completed = game.ResultText == "Finish reached!";
        GUI.Label(new Rect(left, top, 530, 50), completed ? (game.LevelNumber == PrototypeLevels.Count ? "FINAL RUN COMPLETE" : "RUN COMPLETE") : "TRY AGAIN", heading);
        GUI.Label(new Rect(left, top + 66, 530, 30), "SCORE  " + game.Score + "   /   JUMPS  " + game.JumpCount + "   /   PADS  " + game.PadBounces, small);
        GUI.Label(new Rect(left, top + 104, 530, 28), game.ResultText, small);
        GUI.Label(new Rect(left, top + 136, 530, 32), account.Message, small);
        GUI.enabled = !account.IsBusy;
        if (ActionButton(new Rect(left, top + 174, 245, 44), "RETRY")) game.RetryRun();
        if (TextButton(new Rect(left + 275, top + 180, 245, 32), "MAP")) { game.ReturnToLobby(); page = Page.Levels; }
        if (game.CanAdvance && ActionButton(new Rect(left, top + 236, 530, 44), "NEXT / MAP  /  " + (game.LevelNumber + 1).ToString("00"))) { game.NextLevel(); mapFocus=game.LevelNumber; page=Page.Levels; history=false; }
        GUI.enabled = true;
    }

    private void DrawHistory(float left, float top)
    {
        GUI.Label(new Rect(left, top, 920, 24), "DATE / LEVEL                      SCORE                  TIME                   RESULT / COURSE", caption);
        if (account.Results.Length == 0) GUI.Label(new Rect(left, top + 45, 800, 30), "No runs yet. Your first result will appear here.", small);
        for (int i = 0; i < account.Results.Length && i < 5; i++)
        {
            var result = account.Results[i];
            DateTime date;
            string stamp = DateTime.TryParse(result.createdAtUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out date) ? date.ToLocalTime().ToString("dd MMM  HH:mm", CultureInfo.InvariantCulture) : "—";
            float y = top + 42 + i * 34;
            GUI.Label(new Rect(left, y, 230, 28), stamp + " / " + result.levelNumber.ToString("00"), small);
            GUI.Label(new Rect(left + 240, y, 130, 28), result.score.ToString(), small);
            GUI.Label(new Rect(left + 420, y, 130, 28), (result.durationMs / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " s", small);
            GUI.Label(new Rect(left + 600, y, 300, 28), (result.completed ? "COMPLETE" : "NOT COMPLETED")
                +(result.courseVersion==1 ? " / LEGACY" : result.courseVersion==2 ? " / COURSE 2" : " / BONUS"), small);
        }
    }

    private void DrawSettings(float left, float height)
    {
        float top = (height - 400) / 2;
        if (TextButton(new Rect(left, top - 60, 120, 32), "‹  HOME")) page = Page.Home;
        GUI.Label(new Rect(left, top, 500, 60), "SETTINGS", heading);
        GUI.Label(new Rect(left, top + 92, 400, 32), "Frame rate display", label);
        if (TextButton(new Rect(left + 280, top + 92, 110, 32), showFps ? "ON" : "OFF"))
        {
            showFps = !showFps;
            PlayerPrefs.SetInt("NeonLink.ShowFPS", showFps ? 1 : 0);
            PlayerPrefs.Save();
        }
        var sound = game.Sound;
        if (sound != null)
        {
            float master = AudioSlider(left, top + 146, "MASTER", sound.MasterVolume);
            float music = AudioSlider(left, top + 194, "MUSIC", sound.MusicVolume);
            float effects = AudioSlider(left, top + 242, "EFFECTS", sound.EffectsVolume);
            if (master != sound.MasterVolume || music != sound.MusicVolume || effects != sound.EffectsVolume)
                sound.SetVolumes(master, music, effects);
            if (TextButton(new Rect(left, top + 296, 180, 36), sound.Muted ? "UNMUTE AUDIO" : "MUTE AUDIO")) sound.SetMuted(!sound.Muted);
            if (TextButton(new Rect(left + 200, top + 296, 180, 36), "TEST EFFECT")) sound.PreviewEffect();
            GUI.Label(new Rect(left, top + 347, 600, 38), sound.HasMusic ? "MUSIC TRACK / READY" : "Music track not added yet. Sound effects are ready.", small);
            // Disk yazımı sürükleme boyunca değil, ses ayarı bırakılınca yapılır.
            if (Event.current.type == EventType.MouseUp) PlayerPrefs.Save();
        }
    }

    private float AudioSlider(float left, float y, string title, float value)
    {
        GUI.Label(new Rect(left, y, 150, 28), title, small);
        float next = GUI.HorizontalSlider(new Rect(left + 180, y + 8, 240, 20), value, 0, 1);
        GUI.Label(new Rect(left + 442, y, 90, 28), Mathf.RoundToInt(next * 100) + "%", small);
        return next;
    }

    private void DrawControls(float left, float height)
    {
        float top = (height - 450) / 2;
        if (TextButton(new Rect(left, top - 50, 120, 32), "‹  HOME")) page = Page.Home;
        GUI.Label(new Rect(left, top, 520, 60), "HOW TO PLAY", heading);
        GUI.Label(new Rect(left, top + 95, 450, 330),
            "Keep moving. Jump at the right moment.\n\nKEYBOARD\nSPACE to jump. R to reset.\n\nRADAR\nConnect the sensor and run the Python radar bridge. Detection is experimental.\n\nSIMULATION\nSPACE or SIM JUMP to jump. Python simulator events also work.", small);
    }

    private void DrawDiagnostics(float width, float height)
    {
        Fill(new Rect(width - 440, height - 252, 408, 192), new Color(0.01f, 0.02f, 0.04f, 0.72f));
        GUI.Label(new Rect(width - 424, height - 238, 376, 170), game.DiagnosticText, small);
    }

    private bool MenuButton(Rect rect, string text)
    {
        bool hover = GUI.enabled && rect.Contains(Event.current.mousePosition);
        if (hover) Fill(new Rect(rect.x - 18, rect.y + 14, 3, 22), accent);
        bool pressed = GUI.Button(rect, text, menu);
        if (pressed) game.Sound?.PlayClick();
        return pressed;
    }

    private bool TextButton(Rect rect, string text)
    {
        if (GUI.enabled && rect.Contains(Event.current.mousePosition)) Fill(rect, new Color(0.65f, 0.88f, 1, 0.045f));
        bool pressed = GUI.Button(rect, text, button);
        if (pressed) game.Sound?.PlayClick();
        return pressed;
    }

    private bool ActionButton(Rect rect, string text)
    {
        bool hover = GUI.enabled && rect.Contains(Event.current.mousePosition);
        Fill(rect, new Color(accent.r, accent.g, accent.b, GUI.enabled ? (hover ? 0.26f : 0.16f) : 0.06f));
        Fill(new Rect(rect.x, rect.yMax - 1, rect.width, 1), new Color(accent.r, accent.g, accent.b, GUI.enabled ? 0.8f : 0.2f));
        bool pressed = GUI.Button(rect, text, button);
        if (pressed) game.Sound?.PlayClick();
        return pressed;
    }

    // Stiller varsayılan Unity düğme/alan görünümünü miras almaz.
    private GUIStyle TextStyle(int size, Color color, TextAnchor alignment = TextAnchor.UpperLeft)
    {
        GUIStyle style = new GUIStyle { font = GUI.skin.font, fontSize = size, alignment = alignment, wordWrap = true };
        foreach (var state in new[] { style.normal, style.hover, style.active, style.focused,
            style.onNormal, style.onHover, style.onActive, style.onFocused })
        { state.background = null; state.textColor = color; }
        return style;
    }

    private void CreateStyles()
    {
        Color white = new Color(0.96f, 0.94f, 1);
        label = TextStyle(22, white);
        small = TextStyle(16, new Color(0.8f, 0.82f, 0.94f));
        caption = TextStyle(13, new Color(0.72f, 0.75f, 0.9f));
        heading = TextStyle(38, white); heading.fontStyle = FontStyle.Bold;
        brand = TextStyle(66, white); brand.fontStyle = FontStyle.Bold;
        brandShadow = TextStyle(66, new Color(1, 0.25f, 0.7f, 0.5f)); brandShadow.fontStyle = FontStyle.Bold;
        menu = TextStyle(25, white, TextAnchor.MiddleLeft); menu.hover.textColor = accent;
        button = TextStyle(15, white, TextAnchor.MiddleCenter);
        button.hover.textColor = button.onNormal.textColor = button.onHover.textColor = accent;
        field = TextStyle(22, white, TextAnchor.MiddleLeft);
        field.padding = new RectOffset(12, 12, 0, 0); field.wordWrap = false;
        number = TextStyle(92, white, TextAnchor.MiddleCenter);
    }

    private static void Fill(Rect rect, Color color)
    {
        Color previous = GUI.color; GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnDestroy()
    {
        if (menuShade != null) Destroy(menuShade);
        if (mapDot != null) Destroy(mapDot);
    }
}
