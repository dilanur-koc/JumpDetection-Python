using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Ayrı bir Unity test projesinde -batchmode -executeMethod PrototypeLevelChecks.Run.
// Gerçek PhysX 2D/UDP kullanır; kamera/radar donanımı ve hesap API'sine erişmez.
public static class PrototypeLevelChecks
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static JumpPrototype game;
    private static GameAccountClient account;
    private static long sequence;
    private static int scenario, phase;
    private static double started;
    private static string previewPath;
    private static int captureFrame;
    private static HttpListener fakeApi;
    private static volatile string postedBody;
    // JsonUtility alanları çalışma anında doldurur.
#pragma warning disable 0649
    [Serializable] private sealed class PostedResult
    {
        public int levelNumber, score, durationMs, courseVersion;
        public string inputSource;
        public bool completed;
    }
#pragma warning restore 0649
    private static string Output => Path.Combine(Application.temporaryCachePath, "NeonLevelChecks");
    private static readonly float[][] Takeoffs = {
        new[]{3.3f,11.8f,28.4f,40.3f,48.3f,54.4f,60.9f},
        new[]{9.4f,17.4f,26.4f,34.9f,46.5f,55.2f,68.4f,74.9f},
        new[]{7.2f,15.5f,27.3f,37.8f,52.4f,60.4f,68.4f,74.9f},
        new[]{.4f,17.5f,27.5f,46.8f,55.3f,63.3f,71.3f,82.4f,88.9f},
        new[]{.6f,8.6f,16.6f,24.4f,36.2f,43.6f,63.1f,83.6f,91.6f,100.4f,106.9f}
    };
    private static object Get(object target, string name) => target.GetType().GetField(name, Flags).GetValue(target);
    private static void Set(object target, string name, object value) => target.GetType().GetField(name, Flags).SetValue(target, value);
    private static void Call(object target, string name) => target.GetType().GetMethod(name, Flags).Invoke(target, null);
    private static void Check(bool condition, string text)
    {
        if (!condition) throw new Exception(text);
        Debug.Log("LEVEL PASS: " + text);
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run checks in an isolated batchmode project.");
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Isolated five level test").AddComponent<JumpPrototype>();
        var view = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
        view.position = new Rect(0, 0, 1280, 760);
        view.Show(); SetViewSize(1280,720);
        scenario = phase = 0;
        started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup - started > 160) throw new Exception("Level checks timed out.");
            if (!EditorApplication.isPlaying || Time.frameCount < 10) return;
            if (game == null)
            {
                game = UnityEngine.Object.FindAnyObjectByType<JumpPrototype>();
                if (game == null) return;
                game.enabled = false; // Fizik adımlarını aşağıda kontrollü biçimde çağırıyoruz.
                Physics2D.simulationMode = SimulationMode2D.Script;
                account = (GameAccountClient)Get(game, "account");
                account.StartGuestSession();
                Set(account, "baseUrl", "http://127.0.0.1:15069");
                Set(game, "udpPort", 15065);
                Set(game, "hadSession", true);
                Directory.CreateDirectory(Output);
                game.ReturnToLobby();
                CheckProgress();
                CheckComboData();
                CheckPadStartGuards();
                CheckImmediateRejump();
                NeonAudioChecks.Verify(game.Sound);
                CheckAudioApproach();
                ObstaclePassChecks.Verify(game);
            }
            if (scenario < 20)
            {
                int source = scenario / 5, level = scenario % 5 + 1;
                RunCourse(level, source);
                scenario++;
                return; // Destroy kuyruğunun boşalması için sonraki görüntü karesini bekle.
            }
            // Yalnız toplam sayıyı karşılaştırma: her planlı girdiyi tek tek çıkar.
            // Klavye ve daha hızlı kamera yolu bu girdisiz turu bitirememeli.
            int mandatory=0; foreach(var schedule in Takeoffs) mandatory+=schedule.Length;
            if(scenario<20+mandatory*2)
            {
                int trial=scenario-20, source=trial<mandatory ? 0 : 3, omitted=trial%mandatory, level=1;
                while(omitted>=Takeoffs[level-1].Length) omitted-=Takeoffs[level++-1].Length;
                RunCourse(level,source,omitted); scenario++; return;
            }
            if (phase == 0)
            {
                Check(UnityEngine.Object.FindObjectsByType<NeonStage>().Length == 1,
                    "level changes leave one stage and one trail");
                Check(UnityEngine.Object.FindObjectsByType<TrailRenderer>().Length == 1,
                    "no trail component accumulates between levels");
                CheckHazardRules();
                Check(UnityEngine.Object.FindObjectsByType<NeonAudio>().Length == 1
                    && game.GetComponents<AudioSource>().Length == 5,
                    "level changes keep one audio controller and five sources (two effects voices)");
                CheckCollisionAndRetry();
                // Yalnız bellekte yanıt veren sahte uç: gerçek API/SQL hesabına yazılmaz.
                fakeApi = new HttpListener();
                fakeApi.Prefixes.Add("http://127.0.0.1:15069/");
                fakeApi.Start();
                new Thread(() => {
                    try
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            var context = fakeApi.GetContext();
                            bool post = context.Request.HttpMethod == "POST";
                            if (post)
                                using (var reader = new StreamReader(context.Request.InputStream)) postedBody = reader.ReadToEnd();
                            string reply=context.Request.Url.AbsolutePath=="/api/progress" ? "[{\"levelNumber\":1,\"isCompleted\":true,\"bestScore\":350,\"legacyBestScore\":1000,\"bonusBestScore\":2400},{\"levelNumber\":2,\"isCompleted\":false,\"bestScore\":350,\"legacyBestScore\":900,\"bonusBestScore\":2100}]" : "[]";
                            byte[] bytes = Encoding.UTF8.GetBytes(post ? "{}" : reply);
                            context.Response.StatusCode = 200;
                            context.Response.ContentType = "application/json";
                            context.Response.ContentLength64 = bytes.Length;
                            context.Response.OutputStream.Write(bytes, 0, bytes.Length);
                            context.Response.Close();
                        }
                    }
                    catch (HttpListenerException) { }
                    catch (ObjectDisposedException) { }
                }) { IsBackground = true }.Start();
                account.Logout();
                typeof(GameAccountClient).GetProperty("User").SetValue(account,new GameAccountClient.Profile{id=1,userName="isolated-test"});
                Set(account,"accessToken","dummy-no-api-access");
                Set(account,"expiresAtUtc",DateTime.UtcNow.AddHours(1));
                account.SaveRound(5,4000,6000,"camera",true);
                phase = 1;
            }
            else if (phase == 1 && !account.IsBusy)
            {
                var posted = postedBody == null ? null : JsonUtility.FromJson<PostedResult>(postedBody);
                Check(posted != null && posted.levelNumber == 5 && posted.score == 4000 && posted.completed
                    && posted.durationMs == 6000 && posted.inputSource == "camera" && posted.courseVersion==3, "SaveRound posts camera source and selected level to the mock API");
                fakeApi.Stop();
                var ui = UnityEngine.Object.FindAnyObjectByType<PrototypeInterface>();
                game.ReturnToLobby(); game.SelectLevel(1);
                Check(account.BestScore(2)==2100 && account.CourseTwoBestScore(2)==350 && account.LegacyBestScore(2)==900,"three score generations remain separate");
                CheckMapLayout(ui);
                Set(ui,"mapFocus",2);
                Set(ui, "hadSession", true);
                var page = typeof(PrototypeInterface).GetField("page", Flags);
                page.SetValue(ui, Enum.Parse(page.FieldType, "Levels"));
                previewPath = Path.Combine(Output, "combo-map-1280x720.png");
                if(File.Exists(previewPath)) File.Delete(previewPath);
                ScreenCapture.CaptureScreenshot(previewPath);
                phase = 2;
            }
            else if (phase == 2 && File.Exists(previewPath))
            {
                CheckPngSize(previewPath,1280,720); SetViewSize(1920,1080);
                captureFrame=Time.frameCount; phase=20;
            }
            else if(phase==20 && Time.frameCount>captureFrame+4)
            {
                previewPath=Path.Combine(Output,"combo-map-1920x1080.png");
                if(File.Exists(previewPath)) File.Delete(previewPath);
                ScreenCapture.CaptureScreenshot(previewPath); phase=21;
            }
            else if(phase==21 && File.Exists(previewPath))
            {
                CheckPngSize(previewPath,1920,1080);
                var ui=UnityEngine.Object.FindAnyObjectByType<PrototypeInterface>();
                Set(ui,"mapFocus",4); Call(ui,"StartSelectedLevel");
                Check(!game.HasStarted,"START stays closed on a locked node");
                captureFrame=Time.frameCount; phase=22;
            }
            else if(phase==22 && Time.frameCount>captureFrame+3)
            {
                previewPath=Path.Combine(Output,"combo-map-locked-1920x1080.png");
                if(File.Exists(previewPath)) File.Delete(previewPath);
                ScreenCapture.CaptureScreenshot(previewPath); phase=23;
            }
            else if(phase==23 && File.Exists(previewPath))
            {
                account.Logout(); account.StartGuestSession();
                for(int i=1;i<5;i++) account.SaveRound(i,1000,0,"simulator",true);
                UnityEngine.Object.FindAnyObjectByType<PrototypeInterface>().enabled=false;
                PrepareCapture(3,33,"gaps-and-crumble.png"); phase=3;
            }
            else if((phase==3 || phase==5 || phase==7) && Time.frameCount>captureFrame+4)
            { ScreenCapture.CaptureScreenshot(previewPath); phase++; }
            else if(phase==4 && File.Exists(previewPath))
            { PrepareCapture(5,0,"drone-and-rooftops.png"); phase=5; }
            else if(phase==6 && File.Exists(previewPath))
            { PrepareCapture(2,7,"neon-hazards.png"); phase=7; }
            else if(phase==8 && File.Exists(previewPath))
            {
                Debug.Log("LEVEL CHECKS ALL PASSED / previews: "+Output);
                EditorApplication.update-=Tick; EditorApplication.Exit(0);
            }
        }
        catch (Exception error)
        {
            fakeApi?.Stop();
            Debug.LogException(error);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(1);
        }
    }

    private static Type EditorType(string name)
    {
        foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies())
        { var type=assembly.GetType("UnityEditor."+name); if(type!=null) return type; }
        throw new Exception("Editor type not found: "+name);
    }
    private static void SetViewSize(int width,int height)
    {
        var sizes=EditorType("GameViewSizes");
        var singleton=typeof(ScriptableSingleton<>).MakeGenericType(sizes).GetProperty("instance").GetValue(null);
        var method=sizes.GetMethod("GetGroup");
        var group=method.Invoke(singleton,new[]{Enum.Parse(method.GetParameters()[0].ParameterType,"Standalone")});
        var sizeType=EditorType("GameViewSize"); var kind=EditorType("GameViewSizeType");
        var constructor=sizeType.GetConstructor(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new[]{kind,typeof(int),typeof(int),typeof(string)},null);
        object size=constructor.Invoke(new object[]{Enum.Parse(kind,"FixedResolution"),width,height,"NEON checks "+width+"x"+height});
        group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});
        int index=(int)group.GetType().GetMethod("GetBuiltinCount").Invoke(group,null)+(int)group.GetType().GetMethod("GetCustomCount").Invoke(group,null)-1;
        var view=EditorWindow.GetWindow(EditorType("GameView"));
        view.GetType().GetProperty("selectedSizeIndex",Flags).SetValue(view,index); view.Repaint();
    }
    private static void CheckPngSize(string path,int width,int height)
    {
        var texture=new Texture2D(2,2);
        try { texture.LoadImage(File.ReadAllBytes(path)); Check(texture.width==width && texture.height==height,"map rendered at "+width+"x"+height); }
        finally { UnityEngine.Object.Destroy(texture); }
    }

    private static void Send(int source)
    {
        if (source == 0) { Call(game, "RequestJump"); return; }
        string name = source == 1 ? "simulator" : source == 2 ? "radar" : "camera";
        string evidence = source == 1 ? "simulated" : source == 2 ? "motion_candidate" : "camera_estimate";
        string json = "{\"schema_version\":1,\"event_type\":\"jump_request\",\"source\":\"" + name
            + "\",\"evidence\":\"" + evidence + "\",\"experimental\":" + (source == 1 ? "false" : "true")
            + ",\"session_id\":\"0123456789abcdef0123456789abcdef\",\"sequence\":" + (++sequence)
            + ",\"sent_at_unix_ms\":" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + "}";
        using (var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
            socket.SendTo(Encoding.UTF8.GetBytes(json), new IPEndPoint(IPAddress.Loopback, 15065));
        Call(game, "ReceiveEvents");
    }

    private static void Step()
    {
        Call(game, "FixedUpdate");
        if (game.IsRunning && game.HasStarted && !game.AwaitingInput && game.Countdown <= 0)
        {
            var body = (Rigidbody2D)Get(game, "player");
            float speed = 3.25f * PrototypeLevels.Get(game.LevelNumber).SpeedMultiplier;
            float maximum = game.SourceSelection == 3 ? speed * 1.2f : speed;
            // Temas sürtünmesi Simulate sırasında hızı azaltabilir; hedef atamasını önce ölç.
            if (body.linearVelocity.x < speed - .01f || body.linearVelocity.x > maximum + .01f)
                throw new Exception("Unexpected target speed on level " + game.LevelNumber + ": " + body.linearVelocity.x);
        }
        Physics2D.Simulate(.02f);
        Call(Get(game, "stage"), "LateUpdate");
    }

    private static void CheckComboData()
    {
        float[] speeds={1.03f,1.08f,1.13f,1.18f,1.23f};
        Check((float)Get(game,"moveSpeed")==3.25f && (float)Get(game,"jumpSpeed")==11.5f && (float)Get(game,"gravityScale")==2.5f,"base physics values unchanged");
        for(int n=1;n<=5;n++)
        {
            var level=PrototypeLevels.Get(n);
            Check(level.Combos.Count>=2 && level.Combos.Count<=3 && level.SpeedMultiplier==speeds[n-1],"combo count and approved speed for level "+n);
            int required=0; float end=-100;
            foreach(var combo in level.Combos)
            {
                Check(combo.StartX>end && combo.EndX>combo.StartX,"ordered separated combo "+combo.Name);
                end=combo.EndX; required+=combo.RequiredJumps;
                foreach(var tile in combo.Hazards)
                    if(tile.Type==PrototypeLevels.HazardType.CrumbleTile)
                        Check(tile.Period>(tile.Width+.8f)/(3.25f*level.SpeedMultiplier-.15f),"tile delay lets the entire square run across at level "+n);
            }
            Check(required==level.RequiredJumps,"mandatory jump count matches combos on level "+n);
        }
    }

    private static void CheckProgress()
    {
        Check(account.IsLevelUnlocked(1) && !account.IsLevelUnlocked(2),"new guest has only level one unlocked");
        Check(!game.SelectLevel(2),"locked level rejected by SelectLevel");
        account.SaveRound(1,500,1000,"camera",false);
        Check(!account.IsLevelUnlocked(2),"failed camera run does not unlock next level");
        account.SaveRound(1,1000,1000,"camera",true);
        account.StartGuestSession();
        Check(account.IsLevelUnlocked(2),"returning to guest menu preserves the existing session");
        for(int i=0;i<7;i++) account.SaveRound(1,100+i,1000,"camera",false);
        Check(account.IsLevelUnlocked(2) && account.BestScore(1)==1000 && account.Results.Length==5,"completion and best score survive recent-five trimming");
        account.Logout(); account.StartGuestSession(); game.ReturnToLobby();
        Check(!account.IsLevelUnlocked(2) && account.Results.Length==0,"guest progress ends with session");
    }
    private static void CheckMapLayout(PrototypeInterface ui)
    {
        var method=typeof(PrototypeInterface).GetMethod("MapPoint",BindingFlags.Static|BindingFlags.NonPublic);
        var points=new List<Vector2>();
        for(int n=1;n<=5;n++) points.Add((Vector2)method.Invoke(null,new object[]{76f,115f,n}));
        for(int i=0;i<4;i++)
        {
            Vector2 a=points[i],b=points[i+1];
            Check(b.x>a.x && Mathf.Approximately(b.y,a.y),"map nodes share one straight left-to-right row");
            Check(b.x-a.x>166,"map captions do not overlap adjacent nodes");
        }
        Set(ui,"mapFocus",4); Call(ui,"StartSelectedLevel");
        Check(!game.HasStarted,"locked node cannot start through the UI flow");
    }
    // Önceki 1 saniyelik oyun kilidi geri gelmesin: ilk iniş adımında tekrar kalkılmalı.
    // Kamera/radar burada donanım değil, doğrulanan sentetik UDP paketleridir.
    private static void CheckImmediateRejump()
    {
        void Advance() { Call(game,"FixedUpdate"); Physics2D.Simulate(.02f); }
        for(int source=0;source<4;source++)
        {
            game.ReturnToLobby(); game.SelectLevel(1); game.SelectSource(source);
            game.RetryRun(); Set(game,"runStartsAt",Time.time-1); Set(game,"autoRun",false);
            var body=(Rigidbody2D)Get(game,"player");
            var character=(PrototypeCharacter)Get(game,"character");
            for(int i=0;i<10;i++) Advance();
            Send(source); Advance();
            Check(game.JumpCount==1,"first request applied, source "+source);
            Send(source); Advance();
            Check(game.JumpCount==1,"airborne request cannot cause double jump, source "+source);
            for(int repeat=0;repeat<2;repeat++)
            {
                int steps=0;
                while((!character.IsGrounded || body.linearVelocity.y>.05f) && steps++<150) Advance();
                Check(steps<150 && game.GroundedSeconds<.1f,"first landing found without settling delay, source "+source);
                Send(source); Advance();
                Check(game.JumpCount==repeat+2 && body.linearVelocity.y>0,"jump accepted immediately after landing, source "+source);
            }
            // Kullanıcı girdisinden bağımsız pedden sonra da aynı serbestlik geçerli.
            body.position=new Vector2(FirstPad().X,FirstPad().SurfaceY+.4f); body.linearVelocity=Vector2.zero;
            Physics2D.SyncTransforms(); Advance();
            Check(game.PadBounces==1 && game.JumpCount==3,"pad does not increment Applied, source "+source);
            int landed=0;
            while((!character.IsGrounded || body.linearVelocity.y>.05f) && landed++<150) Advance();
            Check(landed<150 && game.GroundedSeconds<.1f,"pad landing found without settling delay, source "+source);
            Send(source); Advance();
            Check(game.JumpCount==4 && body.linearVelocity.y>0,"immediate player jump after pad, source "+source);
            Set(game,"autoRun",true); game.ReturnToLobby();
        }
    }
    private static void CheckAudioApproach()
    {
        game.ReturnToLobby(); game.SelectLevel(1);
        var body=(Rigidbody2D)Get(game,"player");
        Vector2 position=body.position, velocity=body.linearVelocity;
        float At(float x)
        {
            body.position=new Vector2(x,position.y); body.linearVelocity=Vector2.zero;
            Physics2D.SyncTransforms();
            return (float)typeof(JumpPrototype).GetMethod("MusicThreat",Flags).Invoke(game,null);
        }
        try
        {
            Check(At(-8)==0,"audio stays calm far from hazards");
            float near=At(3.8f);
            Check(near>.95f,"audio tension rises before the first spike");
            Check(At(6.2f)<near,"passed spike releases audio tension");
            Check(At(19.9f)==0,"automatic pad alone does not trigger danger music");
            Check(At(PrototypeLevels.Get(1).FinishX+4)==0,"hazards behind the player do not sustain tension");
        }
        finally { body.position=position; body.linearVelocity=velocity; Physics2D.SyncTransforms(); }
    }

    private static PrototypeLevels.Hazard FirstPad()
    {
        foreach(var hazard in PrototypeLevels.Get(1).Hazards)
            if(hazard.Type==PrototypeLevels.HazardType.BouncePad) return hazard;
        throw new Exception("Level one must introduce a pad.");
    }
    private static void CheckPadStartGuards()
    {
        game.ReturnToLobby(); game.SelectLevel(1); game.SelectSource(1);
        var body=(Rigidbody2D)Get(game,"player");
        void OnPad() { body.position=new Vector2(FirstPad().X,FirstPad().SurfaceY+.4f); body.linearVelocity=Vector2.zero; Physics2D.SyncTransforms(); }
        OnPad(); for(int i=0;i<15;i++) Step();
        Check(game.PadBounces==0 && game.JumpCount==0 && game.RoundElapsed==0,"pad cannot fire before START RUN");
        game.RetryRun(); OnPad(); for(int i=0;i<15;i++) Step();
        Check(game.PadBounces==0 && game.Countdown>0,"pad cannot fire during countdown");
        Set(game,"runStartsAt",Time.time-1); for(int i=0;i<15;i++) Step();
        Check(game.PadBounces==0 && game.AwaitingInput,"pad cannot bypass the first input wait");
        game.ReturnToLobby();
    }
    private static void CheckHazardRules()
    {
        var all=new List<NeonHazard>((List<NeonHazard>)Get(game,"hazards"));
        var seen=new HashSet<PrototypeLevels.HazardType>(); foreach(var h in all) seen.Add(h.Definition.Type);
        for(int n=1;n<=PrototypeLevels.Count;n++) foreach(var d in PrototypeLevels.Get(n).Hazards)
            if(seen.Add(d.Type)) all.Add((NeonHazard)typeof(JumpPrototype).GetMethod("CreateObstacle",Flags).Invoke(game,new object[]{d}));
        var kinds=new HashSet<PrototypeLevels.HazardType>();
        var body=(Rigidbody2D)Get(game,"player"); var player=(Collider2D)Get(game,"playerCollider");
        body.simulated=true;
        foreach(var h in all)
        {
            kinds.Add(h.Definition.Type); h.ResetState();
            Vector3 initial=h.transform.position;
            h.Tick(.73f,null); Vector3 expected=h.transform.position;
            h.ResetState(); h.Tick(.73f,null);
            Check(Vector3.Distance(h.transform.position,expected)<.0001f,"retry phase deterministic: "+h.Definition.Type);
            if(h.Definition.Type==PrototypeLevels.HazardType.PulseGate)
            {
                bool open=false,closed=false,warning=false;
                for(float t=0;t<h.Definition.Period;t+=.04f) { h.Tick(t,null); open|=!h.GateClosed; closed|=h.GateClosed; warning|=h.Warning; }
                Check(open && closed && warning,"gate has open, warning and closed windows");
            }
            if(h.Definition.Type==PrototypeLevels.HazardType.Drone)
                Check(initial.y-h.Definition.Range-h.Definition.Height/2>h.Definition.SurfaceY+.85f,"drone leaves a running path below at every phase");
            if(h.Definition.Type==PrototypeLevels.HazardType.CrumbleTile)
            {
                h.Tick(h.Definition.Period+5,null);
                Check(!h.Collapsed && !h.Warning,"tile timer does not start without contact");
                h.ResetState(); body.position=new Vector2(h.Definition.X,h.Definition.SurfaceY+.4f);
                Physics2D.SyncTransforms(); Physics2D.Simulate(.02f); h.Tick(0,player);
                Vector3 colliderPosition=h.Shape.transform.position;
                h.Tick(h.Definition.Period*.5f,player);
                if(h.Art!=null) Check(h.Art.transform.localPosition!=Vector3.zero && h.Shape.transform.position==colliderPosition,"tile shakes visually without moving its collider");
                h.Tick(h.Definition.Period+.1f,player);
                Check(h.Collapsed && !h.Shape.enabled,"crumble tile disappears after landing delay");
                h.ResetState(); Check(!h.Collapsed && h.Shape.enabled,"retry restores collapsed tile");
            }
            h.ResetState();
            if(h.Definition.Type==PrototypeLevels.HazardType.Gap)
            {
                foreach(var span in (List<Vector2>)Get(game,"groundSegments"))
                    Check(span.y<=h.Definition.X-h.Definition.Width/2+.001f || span.x>=h.Definition.X+h.Definition.Width/2-.001f,"gap has no hidden supporting roof");
                body.position=new Vector2(h.Definition.X,h.Definition.SurfaceY-.8f); Physics2D.SyncTransforms();
                Check(h.FallCause(player)=="Fell into gap","gap reports its own fall cause");
            }
            if(h.Definition.Type==PrototypeLevels.HazardType.BouncePad)
            {
                body.position=new Vector2(h.Definition.X,h.Definition.SurfaceY+.4f); Physics2D.SyncTransforms();
                Vector3 scale=h.Art!=null ? h.Art.transform.localScale : Vector3.one;
                Check(h.TryBounce(player,true,0) && !h.TryBounce(player,true,0),"pad bounces once per run");
                h.Tick(.12f,null);
                if(h.Art!=null) Check(h.Art.transform.localScale.y<scale.y,"pad compresses briefly after activation");
                h.Tick(.4f,null); h.ResetState();
                if(h.Art!=null) Check(h.Art.transform.localScale==scale && !h.PadUsed,"retry restores pad shape and activation state");
            }
            if(h.Definition.Type==PrototypeLevels.HazardType.MovingBlock)
            {
                h.Tick(.5f,null); float first=h.transform.position.x; h.Tick(.6f,null);
                Check(Mathf.Abs(h.transform.position.x-first-4*h.Definition.Range/h.Definition.Period*.1f)<.001f,"moving block uses constant speed between turns");
            }
            if(h.Shape!=null && h.Definition.Type!=PrototypeLevels.HazardType.CrumbleTile && h.Definition.Type!=PrototypeLevels.HazardType.BouncePad)
            {
                h.Tick(h.Definition.Period*.75f-h.Definition.Phase,null); Physics2D.SyncTransforms();
                body.position=h.Shape.bounds.center; Physics2D.SyncTransforms();
                string expectedHit=h.Definition.Type switch {
                    PrototypeLevels.HazardType.Block=>"Obstacle hit",PrototypeLevels.HazardType.Spikes=>"Spiked",
                    PrototypeLevels.HazardType.LaserFence=>"Laser hit",PrototypeLevels.HazardType.PulseGate=>"Gate closed",
                    PrototypeLevels.HazardType.MovingBlock=>"Crushed",PrototypeLevels.HazardType.Drone=>"Drone hit",_=>"Sawed"};
                Check(h.Hit(player)==expectedHit,"typed collision: "+expectedHit);
                if(h.Definition.Type==PrototypeLevels.HazardType.PulseGate)
                { h.Tick(h.Definition.Period-h.Definition.Phase,null); Check(h.Hit(player)==null,"open gate is harmless even while overlapping"); }
                if(h.Definition.Type==PrototypeLevels.HazardType.Spikes)
                { body.position=new Vector2(h.Definition.X,h.Definition.SurfaceY-1); Physics2D.SyncTransforms(); Check(h.Hit(player)==null,"spike underside is harmless"); }
            }
            h.ResetState();
        }
        Check(kinds.Count==10,"existing ten types remain supported across the combos"); body.simulated=false;
    }

    private static void PrepareCapture(int level,float cameraX,string file)
    {
        game.ReturnToLobby(); game.SelectLevel(level);
        var body=(Rigidbody2D)Get(game,"player"); body.simulated=false; body.interpolation=RigidbodyInterpolation2D.None;
        body.position=new Vector2(cameraX-4,-1.6f); body.transform.position=body.position;
        var camera=(Camera)Get(game,"gameCamera"); camera.transform.position=new Vector3(cameraX,0,-10);
        camera.orthographicSize=5.2f; camera.aspect=1280f/720;
        game.SetWorldVisible(true); Call(Get(game,"stage"),"LateUpdate");
        var ground=(Material)Get(game,"groundMaterial");
        ground.SetVector("_SpotCenter",new Vector4(cameraX,0,0,0));
        ground.SetVector("_SpotRadii",new Vector4(7.5f,5.625f,0,0)); ground.SetFloat("_Ambient",.25f);
        // SpriteRenderer güncellemeleri ve ertelenen Destroy, gerçek görüntü karelerinde işlensin.
        previewPath=Path.Combine(Output,file); if(File.Exists(previewPath)) File.Delete(previewPath);
        captureFrame=Time.frameCount;
    }

    private static void CheckCollisionAndRetry()
    {
        game.ReturnToLobby(); game.SelectLevel(2); game.SelectSource(3); game.RetryRun();
        Set(game, "runStartsAt", Time.time - 1);
        var body = (Rigidbody2D)Get(game, "player");
        body.position = new Vector2(36.5f, -1.59f);
        var tracker=(ObstaclePassTracker)Get(game,"passes");
        var announce=(Action<ObstaclePassTracker.Notice>)Get(game,"passNotice");
        tracker.Observe(new Bounds(new Vector3(20,0,0),new Vector3(.8f,.8f,0)),true,announce);
        int bonusBeforeHit=game.BonusScore,appliedBeforeHit=game.JumpCount;
        Physics2D.SyncTransforms(); Physics2D.Simulate(.02f);
        Call(game, "FixedUpdate");
        Check(game.BonusScore==bonusBeforeHit && game.PassMultiplier==0 && game.JumpCount==appliedBeforeHit,
            "collision takes precedence over passes and resets streak without changing Applied");
        Check(!game.IsRunning && !game.CanAdvance && game.Progress < 1, "collision ends the run without unlocking NEXT RUN");
        game.NextLevel();
        Check(game.LevelNumber == 2 && !game.IsRunning, "NEXT RUN cannot skip a failed level");
        game.RetryRun();
        Check(game.BonusScore==0 && game.PassedObstacles==0 && game.ClearedCombos==0 && game.PassMultiplier==0,
            "real Retry clears pass/combo scores and multiplier");
        Check(game.LevelNumber == 2 && game.IsRunning && game.Countdown > 0 && game.JumpCount == 0
            && Mathf.Abs(body.position.x + 8) < .001f, "retry after collision resets the same level");
        game.ReturnToLobby();
    }

    private static void RunCourse(int level, int source, int omitted=-1)
    {
        game.ReturnToLobby(); account.Logout(); account.StartGuestSession();
        for(int previous=1;previous<level;previous++) account.SaveRound(previous,1000,0,"simulator",true);
        game.ReturnToLobby();
        Check(game.SelectLevel(level), "select level " + level);
        Check(!game.SelectLevel(0) && !game.SelectLevel(6), "invalid levels rejected");
        game.SelectSource(source);
        game.RetryRun();
        Check(game.LevelNumber == level && game.JumpCount == 0, "retry keeps level and resets jumps");
        Check(!game.SelectLevel(level == 5 ? 1 : level + 1), "level cannot change during a run");
        Set(game, "runStartsAt", Time.time - 1);
        var body = (Rigidbody2D)Get(game, "player");
        var character = (PrototypeCharacter)Get(game, "character");
        var definition = PrototypeLevels.Get(level);
        for (int i = 0; i < 20; i++) Step();
        if (source == 0)
            Check(!game.AwaitingInput && game.JumpCount == 0 && body.position.x > -8,
                "keyboard moves after countdown without automatic jumps on level " + level);
        else
            Check(game.AwaitingInput && game.JumpCount == 0 && Mathf.Abs(body.position.x + 8) < .001f,
                "source " + source + " waits for first event on level " + level);
        int starter=source==0 ? 0 : 1;
        if(source!=0)
        {
            Send(source); Step(); Send(source); Step();
            Check(game.JumpCount==1,"airborne extra event is not applied");
        }
        float[] takeoffs = Takeoffs[level - 1];
        int next = 0;
        var landedDecks = new HashSet<Collider2D>();
        var landedTiles = new HashSet<NeonHazard>();
        var runtime=(List<NeonHazard>)Get(game,"hazards");
        float minRearm=100,landedAt=0,landedX=0,minDistance=100;
        bool landedSinceJump=false;
        int previousApplied=game.JumpCount;
        int stalledSteps=0;
        float previousX=body.position.x;
        var decks = (List<Collider2D>)Get(game, "platforms");
        for (int step = 0; step < 3500 && body.position.x < definition.FinishX; step++)
        {
            foreach(var tile in runtime)
                if(tile.Definition.Type==PrototypeLevels.HazardType.CrumbleTile && tile.Touches((Collider2D)Get(game,"playerCollider"))) landedTiles.Add(tile);
            // Kalkıştan kalan temas bir kare sürebilir; yükselirken bunu iniş sayma.
            if(!character.IsGrounded || body.linearVelocity.y>.05f) landedSinceJump=false;
            else if(!landedSinceJump) { landedSinceJump=true; landedAt=game.RoundElapsed; landedX=body.position.x; }
            foreach (Collider2D deck in decks)
                if (((Collider2D)Get(game, "playerCollider")).IsTouching(deck)) landedDecks.Add(deck);
            if (next < takeoffs.Length && body.position.x >= takeoffs[next] && character.IsGrounded && body.linearVelocity.y<=.05f)
            {
                if(next!=omitted) Send(source);
                next++;
            }
            Step();
            stalledSteps=body.position.x<=previousX+.001f ? stalledSteps+1 : 0;
            previousX=body.position.x;
            // Platforma çıkış atlanırsa karakter yan yüzeyde kalabilir: bu da girdisiz
            // tamamlanabilen bir yol değildir. Sonsuz tur yerine sabit konumu doğrula.
            if(omitted>=0 && next>omitted && stalledSteps>=75)
            {
                Check(!game.CanAdvance && !account.IsLevelCompleted(level),
                    "mandatory omission blocks route: level "+level+" source "+source+" jump "+(omitted+1)+" pos="+body.position);
                return;
            }
            if(game.JumpCount>previousApplied)
            {
                if(landedSinceJump)
                { minRearm=Mathf.Min(minRearm,game.RoundElapsed-landedAt); minDistance=Mathf.Min(minDistance,body.position.x-landedX); }
                previousApplied=game.JumpCount; landedSinceJump=false;
            }
            if (!game.IsRunning)
            {
                if(omitted>=0)
                {
                    Check(game.ResultText!="Finish reached!" && !game.CanAdvance && !account.IsLevelCompleted(level),
                        "mandatory omission fails: level "+level+" source "+source+" jump "+(omitted+1)+" / "+game.ResultText);
                    return;
                }
                throw new Exception("Level " + level + " source " + source + " at " + body.position
                    + " next takeoff " + next + " / " + game.ResultText);
            }
        }
        Check(omitted<0,"omitting required jump "+(omitted+1)+" must not finish level "+level+" source "+source);
        Check(body.position.x >= definition.FinishX && next == takeoffs.Length && game.JumpCount == takeoffs.Length + starter && takeoffs.Length==definition.RequiredJumps,
            "level " + level + " source " + source + " finishes with requested jumps only; pos="+body.position+" next="+next+" applied="+game.JumpCount+" expected="+(takeoffs.Length+starter));
        var missed = new List<string>();
        foreach (var deck in decks) if (!landedDecks.Contains(deck)) missed.Add(deck.name);
        Check(landedDecks.Count == decks.Count, "level " + level + " source " + source + " lands on every platform piece; missed: " + string.Join(",", missed));
        var camera = (Camera)Get(game, "gameCamera");
        int expectedPads=0,expectedTiles=0;
        foreach(var h in runtime) { if(h.Definition.Type==PrototypeLevels.HazardType.BouncePad) expectedPads++; if(h.Definition.Type==PrototypeLevels.HazardType.CrumbleTile) expectedTiles++; }
        Check(game.PadBounces==expectedPads,"pad count separate from Applied, level "+level+" source "+source);
        Check(landedTiles.Count==expectedTiles,"land on crumble tiles, level "+level+" source "+source);
        Debug.Log("DENSE COURSE level "+level+" source "+source+" seconds="+game.RoundElapsed.ToString("0.00")+" minGrounded="+minRearm.ToString("0.00")+" minGroundDistance="+minDistance.ToString("0.00"));
        Check(minRearm>=.45f,"course leaves readable landing space without an input cooldown, level "+level+" source "+source);
        camera.transform.position = new Vector3(definition.FinishX - 2, 0, -10);
        Call(Get(game, "stage"), "LateUpdate");
        var backdrop = (SpriteRenderer)Get(Get(game, "stage"), "cityBackdrop");
        float halfWidth = camera.orthographicSize * camera.aspect;
        Check(backdrop.bounds.min.x <= camera.transform.position.x - halfWidth
            && backdrop.bounds.max.x >= camera.transform.position.x + halfWidth, "panorama covers level " + level + " finish");
        Call(game,"FixedUpdate");
        int rewardHazards=runtime.Count-expectedPads, expectedBonus=500*definition.Combos.Count;
        for(int n=1;n<=rewardHazards;n++) expectedBonus+=100*Mathf.Min(5,n);
        Check(game.PassedObstacles==rewardHazards && game.ClearedCombos==definition.Combos.Count
            && game.BonusScore==expectedBonus && game.Score==1000+expectedBonus,
            "all pass/combo bonuses included at finish, level "+level+" source "+source+" score="+game.Score);
        Check(account.BestScore(level)==game.Score,"guest best includes road plus bonus");
        Check(!game.IsRunning && game.ResultText=="Finish reached!" && account.IsLevelCompleted(level),"completion updates map progress");
        if(level<5)
        {
            Check(game.CanAdvance,"NEXT available after completion"); game.NextLevel();
            Check(game.LevelNumber==level+1 && !game.HasStarted && game.Countdown==0,"NEXT selects next node without starting a run");
        }
        else Check(!game.CanAdvance,"no sixth level");
    }
}
