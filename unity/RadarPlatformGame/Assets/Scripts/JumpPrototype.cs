using System;
using HazardType = PrototypeLevels.HazardType;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Boş bir GameObject'e eklenir. Sahne yalnız Play sırasında oluşturulur.
// Unity 6 içindir; radar girdisi fiziksel zıplama değil, deneysel hareket adayıdır.
[DisallowMultipleComponent]
public class JumpPrototype : MonoBehaviour
{
    // SerializeField, private bir değişkeni Unity Inspector'da düzenlenebilir yapar.
    // Sahneye kaydettiğin Inspector değeri, buradaki başlangıç değerinden önceliklidir.
    // Ayarları Play kapalıyken değiştirip sahneyi Ctrl+S ile kaydet.
    [SerializeField] private int udpPort = 5065;
    [Header("API bağlantısı")]
    [Tooltip("PowerShell'de çalışan ASP.NET Core API adresi.")]
    [SerializeField] private string apiBaseUrl = "http://localhost:5269";
    [SerializeField, InspectorName("Otomatik ilerleme")] private bool autoRun = true;
    [Header("Ses")]
    [Tooltip("Suno müziğini buraya sürükle; boşsa Resources/Audio/Music/NeonMusic yüklenir.")]
    [SerializeField] private AudioClip backgroundMusic;
    private NeonAudio sound;
    public NeonAudio Sound => sound;
    [Header("Hareket ayarları")]
    // Dünya birimi/saniye. Radar denemesinde tepki vermek için daha rahat ilerleme.
    [SerializeField, Min(0), InspectorName("İlerleme hızı")] private float moveSpeed = 3.25f;
    // Dünya birimi/saniye cinsinden ilk yukarı hız. Bu değer doğrudan yükseklik değildir.
    // Yaklaşık yükselme miktarı = jumpSpeed² / (2 * yerçekimi ivmesinin büyüklüğü).
    [Tooltip("İlk dikey hız. Artırınca kare daha yükseğe zıplar.")]
    [SerializeField, Min(0.1f), InspectorName("Zıplama gücü")] private float jumpSpeed = 11.5f;
    // Dikey ivme = Physics2D.gravity.y * gravityScale.
    // Örneğin dünya yerçekimi -9.81 ise 2.5 çarpanı yaklaşık -24.53 birim/saniye² verir.
    [Tooltip("Yerçekimi çarpanı. Artırınca kare daha çabuk düşer, aynı güçle daha az yükselir.")]
    [SerializeField, Min(0.1f), InspectorName("Yerçekimi çarpanı")] private float gravityScale = 2.5f;
    [Header("Cyberpunk renkleri")]
    [InspectorName("Kare kenar ışığı")]
    [SerializeField] private Color squareNeon = new Color(0.12f, 0.95f, 0.9f);
    [InspectorName("Kare iç dolgusu")]
    [SerializeField] private Color squareBody = new Color(0.16f, 0.52f, 0.62f);
    // Zemin dolgusu ve kamera arka planı aynı renk değişkenini kullanır.
    [InspectorName("Arka plan ve zemin")]
    [SerializeField] private Color backgroundColor = new Color(0.055f, 0.07f, 0.16f);
    [InspectorName("Engeller")]
    [SerializeField] private Color obstacleColor = new Color(1, 0.24f, 0.47f);
    [InspectorName("Bitiş çizgisi")]
    [SerializeField] private Color finishColor = new Color(0.65f, 1, 0.3f);
    [Header("Zemin ışığı")]
    [SerializeField, Range(3, 14), InspectorName("Zemin ışığının genişliği")] private float spotlightRadius = 7.5f;
    [SerializeField, Range(0, 0.5f), InspectorName("Uzak zeminin görünürlüğü")] private float distantVisibility = 0.25f;
    [SerializeField, Range(0, 0.2f), InspectorName("Karenin parıltısı")] private float squareGlow = 0.08f;
    // Seçilen kaynak yalnız zıplama isteğinin nereden geleceğini belirler.
    private enum InputSource { Keyboard, Simulator, Radar, Camera }
    private InputSource source = InputSource.Keyboard;
    private readonly string[] sourceNames = { "Keyboard", "Simulation", "Experimental radar", "Camera" };
    // Rigidbody2D hız ve yerçekimini, Collider2D yüzey temaslarını yönetir.
    private Rigidbody2D player;
    private Collider2D floor, playerCollider;
    private readonly List<Collider2D> walkableSurfaces = new List<Collider2D>();
    private readonly List<Collider2D> platforms = new List<Collider2D>();
    private readonly List<Collider2D> obstacles = new List<Collider2D>();
    private NeonStage stage;
    private ObstaclePassTracker passes;
    private readonly NeonRunFeedback feedback=new NeonRunFeedback();
    private Action<ObstaclePassTracker.Notice> passNotice;
    private Vector3 previousShake;
    private readonly List<NeonHazard> hazards = new List<NeonHazard>();
    private readonly List<Vector2> groundSegments = new List<Vector2>();
    private float roundElapsed;
    private float groundedSeconds = PrototypeLevels.RecoverySeconds;
    private int padBounces;
    private string fallCause;
    private int levelNumber = 1;
    private Transform courseRoot;
    private PrototypeLevels.Level CurrentLevel => PrototypeLevels.Get(levelNumber);
    private float FinishX => CurrentLevel.FinishX;
    private float RunSpeed => moveSpeed * CurrentLevel.SpeedMultiplier;
    private const float CameraAirSpeedMultiplier = 1.2f;
    // Sunumda hareketi anlatırken: moveSpeed yatay HIZ, jumpSpeed ilk dikey HIZ'dır.
    // Dikey İVME Unity yerçekimi * gravityScale'dir: -9.81 * 2.5 ≈ -24.53 birim/s².
    // Yatay hızlanma eğrisi yoktur; FixedUpdate her adımda hedef yatay hızı atar.
    private Camera gameCamera;
    private int worldCullingMask;
    private PrototypeCharacter character;
    private GameAccountClient account;
    private bool hadSession;
    private string roundInputSource = "keyboard";
    private Sprite sprite;
    private Sprite stageSurfaceSprite;
    private Texture2D stageSurfaceTexture;
    private int previousFrameTarget;
    private Material material, groundMaterial;
    private Socket socket;
    private readonly byte[] buffer = new byte[2049];
    // Her Python oturumu için son kabul edilen sıra numarası tutulur.
    private readonly Dictionary<string, long> sequences = new Dictionary<string, long>();
    private readonly LinkedList<string> sessions = new LinkedList<string>();
    private long selectedAt;
    private float horizontal;
    // jumpPending tek fizik adımında tüketilen istek, running turun devam durumudur.
    private bool jumpPending, running;
    private bool roundStarted;
    private bool waitingForInput;
    private float runStartsAt;
    private string jumpStatus = "No request";
    // UDP paketleri, kabul edilen istekler ve gerçekleşen zıplamalar ayrı sayılır.
    private int requests, jumps, udpPackets, localSimulationRequests;
    private string lastRejection = "—";
    private string result = "", connectionStatus = "Keyboard selected";

    // Python'ın JSON alanları aynı isimlerle bu C# nesnesine aktarılır.
    [Serializable]
    private class JumpMessage
    {
        public int schema_version;
        public string event_type, source, evidence, session_id;
        public bool experimental;
        public long sequence, sent_at_unix_ms;
    }

    // Bu sözleşme düz JSON'dur: sekiz bilinen alan ve yalnız basit değerler.
    // Alan kontrolü eksik alanların JsonUtility varsayılanlarıyla kabulünü önler.
    private static readonly Regex Field = new Regex(
        @"\G\s*""(?<key>[a-z_]+)""\s*:\s*(?<value>""[^""\\]*""|true|false|0|[1-9][0-9]*)\s*(?<end>,|})");
    private static readonly HashSet<string> FieldNames = new HashSet<string> {
        "schema_version", "event_type", "source", "evidence", "experimental",
        "session_id", "sequence", "sent_at_unix_ms"
    };

    // Unity, Play başladıktan sonra bu metodu bir kez çağırır.
    // Sahnedeki kamera, parkur ve kare burada oluşturulur.
    private void Start()
    {
        // PowerShell veya radar penceresi öndeyken de UDP istekleri zamanında işlenir.
        Application.runInBackground = true;
        previousFrameTarget = Application.targetFrameRate;
        Application.targetFrameRate = 120; // VSync açıksa ekranın yenileme hızı kullanılır.
        // Basit kutular dışarıdan görsel veya paket indirmeyi gerektirmez.
        sprite = Sprite.Create(Texture2D.whiteTexture,
            new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
            Vector2.one * 0.5f, Texture2D.whiteTexture.width);
        // Kare, engeller ve bitiş ortam ışığından bağımsız, kendi renklerinde çizilir.
        Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader != null) material = new Material(shader);
        // Merkezdeki ışık yalnız zemin panellerine ait ayrı malzemeye uygulanır.
        Shader groundShader = Resources.Load<Shader>("ScreenSpotlight2D");
        if (groundShader != null) groundMaterial = new Material(groundShader);
        Camera camera = Camera.main;
        if (camera == null)
        {
            camera = new GameObject("PrototypeCamera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.SetParent(transform, false);
        }
        camera.orthographic = true; // 2D görünümde uzaktaki nesneler küçülmez.
        gameCamera = camera;
        sound = gameObject.AddComponent<NeonAudio>();
        sound.Initialize(camera, backgroundMusic);
        worldCullingMask = camera.cullingMask;
        // Dar Game penceresinde başlangıç konumunun görünmesi için görüş alanını genişlet.
        camera.orthographicSize = Mathf.Max(6, 10 / Mathf.Max(camera.aspect, 0.01f));
        camera.transform.position = new Vector3(-6, 0, -10);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = backgroundColor;
        GameObject actor = new GameObject("Karakter");
        actor.transform.SetParent(transform, false);
        actor.transform.position = new Vector2(-8, -1.6f);
        BoxCollider2D actorCollider = actor.AddComponent<BoxCollider2D>();
        actorCollider.size = new Vector2(0.8f, 0.8f); // Karenin fiziksel genişliği ve yüksekliği.
        playerCollider = actorCollider;
        player = actor.AddComponent<Rigidbody2D>();
        player.gravityScale = gravityScale; // Yerçekimini Unity'nin fizik sistemi uygular.
        player.freezeRotation = true; // Görsel dönebilir, çarpışma gövdesi dik kalır.
        // Sürekli çarpışma denetimi hızlı hareket sırasında engellerin atlanmasını azaltır.
        player.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        player.interpolation = RigidbodyInterpolation2D.Interpolate; // Görüntüdeki hareketi yumuşatır.
        character = actor.AddComponent<PrototypeCharacter>();
        character.Initialize(player, playerCollider, walkableSurfaces, material, squareNeon, squareBody, squareGlow);
        BuildCourse();
        account = gameObject.AddComponent<GameAccountClient>();
        account.Initialize(apiBaseUrl);
        gameObject.AddComponent<PrototypeInterface>().Initialize(this, account, squareNeon, backgroundColor);
        RestartRound();
    }

    // Bölüm değişince yalnız parkur kökü yenilenir; kare, hesap ve arayüz aynı kalır.
    // Destroy kare sonunda çalıştığından eski kökü hemen kapatıp çarpışmalarını kaldırırız.
    private void BuildCourse()
    {
        if (courseRoot != null) { courseRoot.gameObject.SetActive(false); Destroy(courseRoot.gameObject); }
        walkableSurfaces.Clear(); platforms.Clear(); obstacles.Clear(); hazards.Clear(); groundSegments.Clear();
        if (stageSurfaceSprite != null) Destroy(stageSurfaceSprite);
        if (stageSurfaceTexture != null) Destroy(stageSurfaceTexture);
        courseRoot = new GameObject("Course " + levelNumber).transform;
        courseRoot.SetParent(transform, false);
        // Gerçek çukurlar: ana zemini boşlukların çevresinde ayrı collider'lara böleriz.
        var cuts = new List<PrototypeLevels.Hazard>();
        foreach(var h in CurrentLevel.Hazards) if(h.CutsRoof) cuts.Add(h);
        cuts.Sort((a,b)=>a.X.CompareTo(b.X));
        float start=-12;
        foreach(var cut in cuts) { AddGround(start,cut.X-cut.Width/2); start=cut.X+cut.Width/2; }
        AddGround(start,FinishX+8);
        CreateStageSurface();
        int index = 0;
        foreach (var deck in CurrentLevel.Decks)
            CreatePlatform("Platform " + (++index), deck.Left, deck.Right, deck.Top);
        foreach (var hazard in CurrentLevel.Hazards) hazards.Add(CreateObstacle(hazard));
        passes=new ObstaclePassTracker(hazards,CurrentLevel.Combos);
        passNotice=HandlePass;
        Physics2D.SyncTransforms();
        stage = courseRoot.gameObject.AddComponent<NeonStage>();
        stage.Initialize(sprite, material, gameCamera, player, character, platforms, obstacles, FinishX, hazards, groundSegments, CurrentLevel.Combos);
    }

    // Ortak dikdörtgen oluşturucu. solid=true olduğunda nesneye fizik yüzeyi eklenir.
    private GameObject Box(string title, Vector2 position, Vector2 size, Color color, bool solid)
    {
        GameObject box = new GameObject(title);
        box.transform.SetParent(courseRoot, false);
        box.transform.position = position;
        box.transform.localScale = new Vector3(size.x, size.y, 1);
        SpriteRenderer image = box.AddComponent<SpriteRenderer>();
        image.sprite = sprite;
        image.color = color;
        if (material != null) image.sharedMaterial = material;
        if (solid) box.AddComponent<BoxCollider2D>();
        return box;
    }

    private void CreatePlatform(string title, float left, float right, float top)
    {
        // top yürünebilir üst yüzeyin Y değeridir; kalınlık 0.5, merkez top - 0.25 olur.
        // Tek yönlü effector alttan geçişe izin verir. Üstüne inince zıplanabilir.
        GameObject deck = Box(title, new Vector2((left + right) * 0.5f, top - 0.25f),
            new Vector2(right - left, 0.5f), new Color(0.08f, 0.29f, 0.42f), true);
        BoxCollider2D collider = deck.GetComponent<BoxCollider2D>();
        collider.usedByEffector = true;
        PlatformEffector2D effector = deck.AddComponent<PlatformEffector2D>();
        effector.useOneWay = true;
        effector.useSideFriction = false;
        effector.useSideBounce = false;
        walkableSurfaces.Add(collider);
        platforms.Add(collider);
    }

    private void AddGround(float left,float right)
    {
        if(right-left<.02f) return;
        var roof=Box("Roof",new Vector2((left+right)/2,-2.25f),new Vector2(right-left,.5f),backgroundColor,true);
        roof.GetComponent<SpriteRenderer>().enabled=false;
        floor=roof.GetComponent<Collider2D>(); walkableSurfaces.Add(floor);
        groundSegments.Add(new Vector2(left,right));
    }
    private NeonHazard CreateObstacle(PrototypeLevels.Hazard d) => d.Type switch {
        HazardType.Block=>CreateBlock(d), HazardType.Spikes=>CreateSpikes(d),
        HazardType.LaserFence=>CreateLaserFence(d), HazardType.PulseGate=>CreatePulseGate(d),
        HazardType.Gap=>CreateGap(d), HazardType.MovingBlock=>CreateMovingBlock(d),
        HazardType.Drone=>CreateDrone(d), HazardType.SawRoller=>CreateSawRoller(d),
        HazardType.BouncePad=>CreateBouncePad(d), HazardType.CrumbleTile=>CreateCrumbleTile(d),
        _=>throw new ArgumentOutOfRangeException()
    };
    private NeonHazard MakeHazard(PrototypeLevels.Hazard d, float centerY, bool solid=false, bool circle=false)
    {
        var item=Box(d.Type.ToString(),new Vector2(d.X,centerY),new Vector2(d.Width,Mathf.Max(.01f,d.Height)),obstacleColor,solid);
        Collider2D shape=item.GetComponent<Collider2D>();
        if(shape==null) shape=circle ? (Collider2D)item.AddComponent<CircleCollider2D>() : item.AddComponent<BoxCollider2D>();
        shape.isTrigger=!solid;
        item.GetComponent<SpriteRenderer>().enabled=false;
        var hazard=item.AddComponent<NeonHazard>(); hazard.Initialize(d,shape); return hazard;
    }
    private NeonHazard CreateBlock(PrototypeLevels.Hazard d)
    {
        var h=MakeHazard(d,d.SurfaceY+d.Height/2,true);
        var image=h.GetComponent<SpriteRenderer>(); image.enabled=true;
        image.color=Color.Lerp(backgroundColor,obstacleColor,.55f);
        obstacles.Add(h.Shape); return h;
    }
    private NeonHazard CreateSpikes(PrototypeLevels.Hazard d)
    {
        var h=MakeHazard(d,d.SurfaceY+d.Height/2);
        // Yalnız üstteki uç bandı tehlikelidir; geniş taban veya alt yüz öldürmez.
        var shape=(BoxCollider2D)h.Shape; shape.size=new Vector2(.88f,.2f); shape.offset=new Vector2(0,.4f);
        return h;
    }
    private NeonHazard CreateLaserFence(PrototypeLevels.Hazard d)
    {
        var h=MakeHazard(d,d.SurfaceY+d.Height/2);
        ((BoxCollider2D)h.Shape).size=new Vector2(1,.16f); return h;
    }
    private NeonHazard CreatePulseGate(PrototypeLevels.Hazard d) => MakeHazard(d,d.SurfaceY+d.Height/2);
    private NeonHazard CreateGap(PrototypeLevels.Hazard d)
    {
        var item=new GameObject("Gap"); item.transform.SetParent(courseRoot,false); item.transform.position=new Vector2(d.X,d.SurfaceY);
        var h=item.AddComponent<NeonHazard>(); h.Initialize(d,null); return h;
    }
    private NeonHazard CreateMovingBlock(PrototypeLevels.Hazard d) => MakeHazard(d,d.SurfaceY+d.Height/2);
    private NeonHazard CreateDrone(PrototypeLevels.Hazard d) => MakeHazard(d,d.SurfaceY+1.65f,false,true);
    private NeonHazard CreateSawRoller(PrototypeLevels.Hazard d) => MakeHazard(d,d.SurfaceY+d.Height/2,false,true);
    private NeonHazard CreateBouncePad(PrototypeLevels.Hazard d) => MakeHazard(d,d.SurfaceY+d.Height/2);
    private NeonHazard CreateCrumbleTile(PrototypeLevels.Hazard d)
    {
        var h=MakeHazard(d,d.SurfaceY-d.Height/2,true);
        if(d.SurfaceY<=-1.99f)
        {
            // Düz köprünün yalnız üst kenarı taşır. Sanal komşular ek zemin üretmez;
            // parçaların ucunda yatay duvar normali oluşmasını engeller.
            var old=h.Shape; old.enabled=false; Destroy(old);
            var edge=h.gameObject.AddComponent<EdgeCollider2D>();
            edge.points=new[]{new Vector2(-.5f,.5f),new Vector2(.5f,.5f)};
            edge.useAdjacentStartPoint=edge.useAdjacentEndPoint=true;
            edge.adjacentStartPoint=new Vector2(-1,.5f); edge.adjacentEndPoint=new Vector2(1,.5f);
            h.Initialize(d,edge);
        }
        else
        {
            h.Shape.usedByEffector=true;
            var effector=h.gameObject.AddComponent<PlatformEffector2D>();
            effector.useOneWay=true; effector.surfaceArc=120;
            effector.useSideFriction=false; effector.useSideBounce=false;
        }
        walkableSurfaces.Add(h.Shape); return h;
    }

    // Tek, parlak çizgi yerine üst kenarı ve ön yüzeyi olan platform panelleri.
    // Çarpışma yüzeyi floor üzerindedir. Bu paneller yalnız görünümü oluşturur.
    private void CreateStageSurface()
    {
        // Bu doku ve ScreenSpotlight2D malzemesi görseldir; zemini taşıyan floor collider'ıdır.
        // Uzak yüzeyin saydamlaşması, karenin zeminden düşmesine neden olmaz.
        const int width = 192, height = 64;
        Color[] pixels = new Color[width * height];
        Color face = Color.Lerp(backgroundColor, new Color(0.13f, 0.26f, 0.36f), 0.8f);
        Color edge = Color.Lerp(squareNeon, Color.white, 0.25f);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Color color = Color.Lerp(face * 0.45f, face, y / 63f);
                if (y >= 59) color = Color.Lerp(face, edge, (y - 59) / 4f);
                if (x < 2 || x >= width - 2) color *= 0.28f;
                if ((x == 15 || x == width - 16) && y < 57) color *= 0.55f;
                color.a = 1;
                pixels[y * width + x] = color;
            }
        }
        stageSurfaceTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        stageSurfaceTexture.name = "Platform yuzeyi";
        stageSurfaceTexture.filterMode = FilterMode.Bilinear;
        stageSurfaceTexture.wrapMode = TextureWrapMode.Clamp;
        stageSurfaceTexture.SetPixels(pixels);
        stageSurfaceTexture.Apply(false, true);
        stageSurfaceSprite = Sprite.Create(stageSurfaceTexture, new Rect(0, 0, width, height), Vector2.one * 0.5f, 64);
        foreach(var span in groundSegments)
        for(float left=span.x;left<span.y;left+=3)
        {
            float panelWidth=Mathf.Min(3,span.y-left);
            GameObject panel=new GameObject("Platform paneli"); panel.transform.SetParent(courseRoot,false);
            panel.transform.position=new Vector2(left+panelWidth/2,-2.5f);
            panel.transform.localScale=new Vector3(panelWidth/3,1,1);
            var image=panel.AddComponent<SpriteRenderer>(); image.sprite=stageSurfaceSprite; image.sortingOrder=-2;
            image.sharedMaterial=groundMaterial!=null ? groundMaterial : material;
        }
    }

    // Her görüntü karesinde tuşları ve UDP paketlerini kontrol eder.
    // Fiziksel hız değişiklikleri aşağıdaki FixedUpdate içinde uygulanır.
    private void Update()
    {
        // Giriş formuna yazılan Space/R harfleri oyun komutu olarak kullanılmaz.
        bool signedIn = account != null && account.CanPlay;
        if (signedIn != hadSession) { hadSession = signedIn; RestartRound(); }
        if (!signedIn || account.IsBusy) { horizontal = 0; jumpPending = false; return; }
        bool space = false, restart = false;
        horizontal = 0;
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            // Sağ yön +1, sol yön -1. İki yön birlikte basılırsa sonuç 0 olur.
            horizontal = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0)
                - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0);
            space = keyboard.spaceKey.wasPressedThisFrame;
            restart = keyboard.rKey.wasPressedThisFrame;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        horizontal = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0)
            - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
        space = Input.GetKeyDown(KeyCode.Space);
        restart = Input.GetKeyDown(KeyCode.R);
#endif
        if (restart) RestartRound();
        if (source == InputSource.Keyboard && space) RequestJump();
        else if (source == InputSource.Simulator && space) SimulateJump();
        ReceiveEvents();
    }

    // Paketin kabulü ile fiziksel zıplama ayrı aşamalardır. Erken/geç istek nedeni görünür kalır.
    private void RequestJump()
    {
        if (!roundStarted) { jumpStatus = "Press START RUN first"; return; }
        if (!running) { jumpStatus = "Run already ended"; return; }
        if (Time.time < runStartsAt) { jumpStatus = "Countdown not finished"; return; }
        jumpPending = true;
        jumpStatus = "Queued for physics";
    }

    // Unity fizik adımlarında çalışır. Kare hızı değişse de fizik düzenli adımlarla ilerler.
    private void FixedUpdate()
    {
        // Akış: tur/çarpışma kontrolü → zemin teması → tek zıplama isteği → hızı uygula.
        // Engelin yaklaşması zıplama üretmez; yalnız klavye veya seçili kaynağın olayı üretir.
        if (account == null || !account.CanPlay || account.IsBusy) { jumpPending = false; return; }
        if (!running) { jumpPending = false; return; }
        if (!roundStarted || Time.time < runStartsAt) { jumpPending = false; return; }
        // Bir engele temas etmek, bitişi geçmek veya aşağı düşmek turu sonlandırır.
        foreach(var hazard in hazards)
            hazard.Tick(roundElapsed,playerCollider);
        Physics2D.SyncTransforms();
        foreach(var hazard in hazards)
        {
            string hit=hazard.Hit(playerCollider);
            if(hit!=null) { Finish(hit); return; }
            string cause=hazard.FallCause(playerCollider);
            if(cause!=null) fallCause=cause;
        }
        if(player.position.y < -5) { Finish(fallCause ?? "You fell"); return; }
        bool onFloor = character.IsGrounded;
        // Temas sonucu belirlendikten sonra ödüllendir; aynı adımda ölüm ve geçiş olmasın.
        // Bitişten önce çalışır: son engelin güvenli iniş bonusu kayda dahil edilir.
        if(!waitingForInput) passes.Observe(playerCollider.bounds,onFloor && player.linearVelocity.y<=.05f,passNotice);
        // Çukura düşerken yatayda bitişi geçmek başarı sayılmaz.
        if(player.position.x>=FinishX && player.position.y>=-1.8f) { Finish("Finish reached!"); return; }
        Vector2 velocity = player.linearVelocity;
        sound?.ObserveGround(onFloor);
        // Bu sayaç yalnız tanı içindir; iniş sonrasında zıplamayı geciktirmez.
        groundedSeconds=onFloor && velocity.y<=.05f ? groundedSeconds+Time.fixedDeltaTime : 0;
        if(onFloor) fallCause=null;
        // Radar/simülasyon hazır değilken kareyi engele yürütme.
        // İlk geçerli zıplama gerçekleştiğinde yürüyüş ve tur süresi birlikte başlar.
        if (waitingForInput && !jumpPending)
        {
            velocity.x = 0;
            player.linearVelocity = velocity;
            return;
        }
        // Yatay hız doğrudan hedef değere atanır. Kademeli yatay hızlanma uygulanmaz.
        // RunSpeed = Inspector'daki moveSpeed * seçilen bölümün hız çarpanı.
        // Otomatik modda +RunSpeed, manuel modda yön * RunSpeed kullanılır.
        velocity.x = waitingForInput ? 0 : (autoRun ? RunSpeed : horizontal * RunSpeed);
        bool jumpApplied = false;
        // İstek yalnız bu fizik adımında kullanılır; havada bekletilip inişte çalışmaz.
        // Zıplama için hem istek hem zemin teması gerekir. Havada ikinci kez zıplanmaz.
        if (jumpPending && onFloor && velocity.y <= 0.05f)
        {
            if(jumps>0 || padBounces>0) MinimumAppliedRecovery=Mathf.Min(MinimumAppliedRecovery,groundedSeconds);
            velocity.y = jumpSpeed; // Zıplamanın ilk dikey hızı burada uygulanır.
            jumpApplied = true;
            groundedSeconds=0;
            jumps++;
            stage.EmitJump(player.position);
            sound?.PlayJump();
            // Efekt, gerçek zemin kontrolünden sonra başlar; bir paketin gelmesi tek başına yetmez.
            jumpStatus = "Jump applied";
            if (waitingForInput)
            {
                waitingForInput = false;
                runStartsAt = Time.time;
                velocity.x = autoRun ? RunSpeed : horizontal * RunSpeed;
            }
        }
        else if (jumpPending)
            jumpStatus = !onFloor ? "No floor contact / airborne" : "Still moving upward";
        // Yardımcı ped, kullanıcı isteği değildir. Applied yerine ayrı sayaçta tutulur.
        if(!waitingForInput && !jumpApplied)
            foreach(var hazard in hazards)
                if(hazard.TryBounce(playerCollider,onFloor,velocity.y))
                { velocity.y=jumpSpeed; jumpApplied=true; groundedSeconds=0; padBounces++; stage.EmitBounce(player.position); sound?.PlayBounce(); break; }
        jumpPending = false;
        if(!waitingForInput) roundElapsed+=Time.fixedDeltaTime;
        // Kamera zıplamasında kare engelin üstünden biraz daha uzağa ilerlesin.
        if (source == InputSource.Camera && !waitingForInput && (!onFloor || jumpApplied))
            velocity.x *= CameraAirSpeedMultiplier;
        // Hız zaten birim/saniye cinsindedir. Burada deltaTime ile çarpılmaz.
        // Sonraki adımlarda yerçekimi dikey hızı azaltır, tepe noktasından sonra negatife çevirir.
        player.linearVelocity = velocity;
    }

    // Hareket hesaplandıktan sonra kamera kareyi biraz önden takip eder.
    private void LateUpdate()
    {
        if (player == null || gameCamera == null) return;
        sound?.ObserveCountdown(Countdown, roundStarted && running);
        bool musicActive = roundStarted && running && !waitingForInput && Countdown <= 0;
        sound?.SetMusicContext(musicActive, musicActive ? MusicThreat() : 0,roundStarted);
        Vector3 position = gameCamera.transform.position-previousShake;
        // transform.position, Rigidbody2D'nin görüntü kareleri arasındaki yumuşatılmış konumudur.
        // Kamerayı doğrudan fizik adımlarına bağlamak görüntüde küçük sıçramalar oluşturabilir.
        // Kamera girdisinde kare başlangıçta ekranın sağ tarafına ilerlesin.
        float lookAhead = source == InputSource.Camera ? -0.5f : 2f;
        float target = Mathf.Clamp(player.transform.position.x + lookAhead, -6, FinishX - 2);
        position.x = Mathf.Lerp(position.x, target, 1 - Mathf.Exp(-8 * Time.deltaTime));
        previousShake=feedback.CameraOffset;
        gameCamera.transform.position = position+previousShake;
        if (groundMaterial != null)
        {
            groundMaterial.SetVector("_SpotCenter", new Vector4(position.x, position.y, 0, 0));
            groundMaterial.SetVector("_SpotRadii", new Vector4(spotlightRadius, spotlightRadius * 0.75f, 0, 0));
            groundMaterial.SetFloat("_Ambient", distantVisibility);
        }
    }

    // Yalnız müzik yoğunluğunu hesaplar; engellerin davranışını veya girdiyi değiştirmez.
    private float MusicThreat()
    {
        float nearest = float.PositiveInfinity;
        float front = player.position.x + .4f;
        foreach (var hazard in hazards)
        {
            var d = hazard.Definition;
            if (d.Type == HazardType.BouncePad) continue;
            if (d.Type == HazardType.PulseGate && !hazard.GateClosed && !hazard.Warning) continue;
            float center = hazard.transform.position.x;
            if (center + d.Width / 2 < player.position.x - .4f) continue;
            nearest = Mathf.Min(nearest, Mathf.Max(0, center - d.Width / 2 - front));
        }
        float speed = Mathf.Max(RunSpeed, Mathf.Abs(player.linearVelocity.x));
        return NeonAudio.ThreatAt(nearest / Mathf.Max(.1f, speed));
    }

    private void HandlePass(ObstaclePassTracker.Notice notice)
    {
        if(notice.Combo) { feedback.Combo(); sound?.PlayCombo(); }
        else
        {
            feedback.Pass(notice.Points,notice.Multiplier,player.position);
            stage.EmitPass(notice.Position); stage.SetStreak(notice.Multiplier);
            sound?.PlayPass(notice.Multiplier);
        }
    }
    public void DrawRunFeedback(float width,float height,GUIStyle style) => feedback.Draw(gameCamera,width,height,style);

    // Tur sonunda kareyi dondurur ve sonucu ekrana aktarır.
    private void Finish(string message)
    {
        running = false;
        result = message;
        if(message!="Finish reached!") { feedback.Hit(passes.LoseStreak()); stage.SetStreak(0); }
        sound?.EndRun(message == "Finish reached!");
        player.linearVelocity = Vector2.zero;
        player.simulated = false;
        character.FinishPose(message=="Finish reached!");
        if (message=="Finish reached!") stage.EmitFinish(player.position);
        jumpPending = false;
        // Bitmiş tur bir kez kaydedilir. Sürüm 3: yol puanı + ayrı biriktirilen bonus.
        int duration = Mathf.RoundToInt(Mathf.Clamp((Time.time - runStartsAt) * 1000, 0, int.MaxValue));
        account.SaveRound(levelNumber,Score,duration,roundInputSource,player.position.x>=FinishX && player.position.y>=-1.8f);
    }

    // Yeni denemede konumu, hızı, görsel izi ve tur sayaçlarını başlangıca döndürür.
    private void RestartRound()
    {
        if (player == null) return;
        sound?.ResetRun();
        passes?.Reset(); feedback.Reset(); previousShake=Vector3.zero;
        if(account!=null && account.CanPlay && !account.IsLevelUnlocked(levelNumber)) { levelNumber=1; BuildCourse(); }
        player.simulated = account != null && account.CanPlay;
        player.position = new Vector2(-8, -1.6f);
        player.linearVelocity = Vector2.zero;
        character.ResetPose();
        if (stage != null) stage.ResetEffects();
        gameCamera.transform.position = new Vector3(-6, 0, -10);
        running = true;
        roundStarted = false;
        waitingForInput = false;
        jumpStatus = "No request";
        runStartsAt = Time.time;
        result = "";
        requests = jumps = localSimulationRequests = padBounces = 0;
        roundElapsed=0; groundedSeconds=PrototypeLevels.RecoverySeconds; MinimumAppliedRecovery=float.PositiveInfinity; fallCause=null;
        foreach(var hazard in hazards) hazard.ResetState();
        jumpPending = false;
        OpenReceiver();
    }

    // Seçili kaynak için yalnız bu bilgisayardaki 127.0.0.1 adresini dinler.
    private void OpenReceiver()
    {
        CloseReceiver();
        udpPackets = 0;
        lastRejection = "—";
        selectedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (account != null && !account.CanPlay) { connectionStatus = "Waiting for sign-in"; return; }
        if (source == InputSource.Keyboard) { connectionStatus = "Keyboard selected"; return; }
        try
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.ExclusiveAddressUse = true;
            socket.Bind(new IPEndPoint(IPAddress.Loopback, udpPort));
            socket.Blocking = false;
            connectionStatus = "Waiting for Python events · 127.0.0.1:" + udpPort;
        }
        catch (Exception exc) when (exc is SocketException || exc is ArgumentOutOfRangeException)
        {
            CloseReceiver();
            connectionStatus = "Receiver unavailable. Close the other receiver using this port.";
        }
    }

    // Soket bekleyerek oyunu durdurmaz. Paketi doğrular ve fizik adımına istek bırakır.
    private void ReceiveEvents()
    {
        if (socket == null) return;
        // Her karede en fazla 32 mesaj; ağ kuyruğu oyun döngüsünü kilitlemez.
        for (int i = 0; i < 32; i++)
        {
            try
            {
                EndPoint sender = new IPEndPoint(IPAddress.Any, 0);
                int length = socket.ReceiveFrom(buffer, ref sender);
                udpPackets++;
                if (length == 0 || length > 2048)
                {
                    lastRejection = "Invalid packet size";
                    continue;
                }
                JumpMessage message = Validate(Encoding.UTF8.GetString(buffer, 0, length));
                if (message == null) continue;
                requests++;
                connectionStatus = "Event received · " + sourceNames[(int)source];
                RequestJump();
            }
            catch (SocketException exc)
            {
                if (exc.SocketErrorCode == SocketError.WouldBlock) break;
                if (exc.SocketErrorCode == SocketError.MessageSize)
                {
                    udpPackets++;
                    lastRejection = "Packet too large";
                    continue;
                }
                CloseReceiver();
                connectionStatus = "Receiver stopped: " + exc.SocketErrorCode;
                break;
            }
        }
    }

    // Alanları, kaynak bilgisini, zamanı ve olay sırasını kontrol eder.
    private JumpMessage Validate(string json)
    {
        if (!HasExpectedFields(json)) return Reject("Invalid JSON fields or types");
        JumpMessage message;
        try { message = JsonUtility.FromJson<JumpMessage>(json); }
        catch (ArgumentException) { return Reject("Invalid JSON"); }
        if (message == null || message.schema_version != 1 || message.event_type != "jump_request"
            || message.sequence < 1 || message.session_id == null
            || !Regex.IsMatch(message.session_id, "\\A[0-9a-f]{32}\\z")) return Reject("Invalid event, session or sequence");
        (string wanted, string evidence, bool experimental) = source switch
        {
            InputSource.Simulator => ("simulator", "simulated", false),
            InputSource.Radar => ("radar", "motion_candidate", true),
            InputSource.Camera => ("camera", "camera_estimate", true),
            _ => ("", "", false),
        };
        if (source == InputSource.Keyboard || message.source != wanted || message.evidence != evidence
            || message.experimental != experimental) return Reject("Selected source mismatch");
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        // 1 saniyeden eski olaylar elenir. Gelecek zamana en fazla 250 ms tolerans vardır.
        if (message.sent_at_unix_ms <= now - 1000) return Reject("Packet older than 1 second");
        if (message.sent_at_unix_ms > now + 250) return Reject("Future packet timestamp");
        if (message.sent_at_unix_ms < selectedAt) return Reject("Packet sent before source selection");
        long previous;
        if (sequences.TryGetValue(message.session_id, out previous) && message.sequence <= previous) return Reject("Duplicate or old sequence");
        // Aynı oturumda geriye giden/yinelenen sıra numarası yeniden zıplatmaz.
        sequences[message.session_id] = message.sequence;
        sessions.Remove(message.session_id);
        sessions.AddLast(message.session_id);
        if (sessions.Count > 64)
        {
            sequences.Remove(sessions.First.Value);
            sessions.RemoveFirst();
        }
        return message;
    }

    // Ret nedenini Game ekranındaki tanı satırına bırakır.
    private JumpMessage Reject(string reason)
    {
        lastRejection = reason;
        return null;
    }

    // JSON'un beklenen sekiz alanı yalnız birer kez içerdiğini ve türlerini doğrular.
    private static bool HasExpectedFields(string json)
    {
        int index = 0;
        while (index < json.Length && char.IsWhiteSpace(json[index])) index++;
        if (index == json.Length || json[index++] != '{') return false;
        HashSet<string> seen = new HashSet<string>();
        while (index < json.Length)
        {
            Match match = Field.Match(json, index);
            if (!match.Success) return false;
            string key = match.Groups["key"].Value, value = match.Groups["value"].Value;
            if (!FieldNames.Contains(key) || !seen.Add(key)) return false;
            bool numeric = key == "schema_version" || key == "sequence" || key == "sent_at_unix_ms";
            if (key == "experimental") { if (value != "true" && value != "false") return false; }
            else if (numeric)
            {
                long number;
                if (!long.TryParse(value, out number)) return false;
                if (key == "schema_version" && number != 1) return false;
            }
            else if (value[0] != '"') return false;
            index = match.Index + match.Length;
            if (match.Groups["end"].Value == "}")
                return seen.Count == FieldNames.Count && string.IsNullOrWhiteSpace(json.Substring(index));
        }
        return false;
    }

    // PrototypeInterface yalnız bu okuma özelliklerini ve kontrollü metotları kullanır.
    public bool HasStarted => roundStarted;
    public int LevelNumber => levelNumber;
    public string LevelName => CurrentLevel.Name;
    public bool CanAdvance => roundStarted && !running && result=="Finish reached!" && levelNumber<PrototypeLevels.Count && account.IsLevelUnlocked(levelNumber+1);
    public bool IsRunning => running;
    public float Progress => player == null ? 0 : Mathf.Clamp01((player.position.x + 8) / (FinishX + 8));
    public int RoadScore => Mathf.RoundToInt(Progress * 1000);
    public int BonusScore => passes==null ? 0 : passes.Bonus;
    public int Score => RoadScore+BonusScore;
    public int PassMultiplier => passes==null ? 0 : passes.Multiplier;
    public int PassedObstacles => passes==null ? 0 : passes.PassedCount;
    public int ClearedCombos => passes==null ? 0 : passes.ComboCount;
    public int JumpCount => jumps;
    public int PadBounces => padBounces;
    public float RoundElapsed => roundElapsed;
    public float GroundedSeconds => groundedSeconds;
    public float MinimumAppliedRecovery { get; private set; } = float.PositiveInfinity;
    public float RecoveryDistance => CurrentLevel.RecoveryDistance(moveSpeed);
    public float Countdown => roundStarted ? Mathf.Max(0, runStartsAt - Time.time) : 0;
    public bool AwaitingInput => roundStarted && running && waitingForInput && Countdown <= 0;
    public string ResultText => result;
    public int SourceSelection => (int)source;
    // Tam ekran menü resmi açıkken arkasında kalan parkur gereksiz yere çizilmez.
    public void SetWorldVisible(bool visible)
    {
        if (gameCamera != null) gameCamera.cullingMask = visible ? worldCullingMask : 0;
    }
    public bool IsCameraPractice => source == InputSource.Camera;
    public string SourceLabel => source switch
    {
        InputSource.Radar => "RADAR",
        InputSource.Simulator => "SIM",
        InputSource.Camera => "CAMERA",
        _ => "KEYBOARD",
    };
    public string DiagnosticText => "Input / " + sourceNames[(int)source]
        + "\nRaw UDP " + udpPackets + " · Accepted " + requests + " · Jumps " + jumps
        + "\n" + connectionStatus + "\nLast rejection / " + lastRejection
        + "\nPad bounces " + padBounces + " · Local SIM " + localSimulationRequests + " · Jump status / " + jumpStatus
        + "\nRun / " + (!roundStarted ? "Not started" : !running ? "Finished" : Countdown > 0 ? "Countdown" : waitingForInput ? "Waiting for first event" : "Active")
        + " · Floor / " + (character != null && character.IsGrounded ? "yes" : "no")
        + "\nDisplay / approx. " + Mathf.RoundToInt(1 / Mathf.Max(Time.smoothDeltaTime, 0.001f)) + " FPS";

    // Yerel simülasyon, UDP üreticisi açmadan aynı tur/fizik kontrollerini sınar.
    // Radar modunda bu yol kapalıdır; gerçek algılama gibi gösterilmez.
    public bool CanSimulateJump => source == InputSource.Simulator && account != null
        && account.CanPlay && !account.IsBusy && roundStarted && running && Countdown <= 0;
    public void SimulateJump()
    {
        if (!CanSimulateJump) return;
        localSimulationRequests++;
        RequestJump();
    }
    public string InputStatus => connectionStatus + " · " + jumpStatus;

    public void SelectSource(int selection)
    {
        if (selection < 0 || selection >= sourceNames.Length || (running && roundStarted)) return;
        source = (InputSource)selection;
        jumpPending = false;
        OpenReceiver();
    }

    public void ReturnToLobby()
    {
        if (account == null || account.IsBusy) return;
        RestartRound();
    }

    public bool SelectLevel(int number)
    {
        if (account == null || !account.CanPlay || account.IsBusy || (running && roundStarted)
            || number < 1 || number > PrototypeLevels.Count || !account.IsLevelUnlocked(number)) return false;
        if (levelNumber != number) { levelNumber = number; BuildCourse(); }
        RestartRound();
        return true;
    }

    public void NextLevel()
    {
        // NEXT seçimi hazırlar; geri sayım haritada START RUN seçilince başlar.
        if (!CanAdvance) return;
        SelectLevel(levelNumber+1);
    }

    public void RetryRun()
    {
        if (account == null || !account.CanPlay || account.IsBusy || !account.IsLevelUnlocked(levelNumber)) return;
        RestartRound();
        roundStarted = true;
        waitingForInput = source != InputSource.Keyboard;
        runStartsAt = Time.time + 3;
        roundInputSource = source.ToString().ToLowerInvariant();
    }

    // Bileşen kapatıldığında port serbest bırakılır, yeniden açılınca alıcı kurulur.
    private void OnEnable() { if (player != null) OpenReceiver(); }
    private void OnDisable() { jumpPending = false; CloseReceiver(); }
    private void CloseReceiver()
    {
        if (socket != null) { socket.Close(); socket = null; }
    }
    // Play biterken kodla üretilen kaynakları temizleyerek belleği serbest bırakır.
    private void OnDestroy()
    {
        CloseReceiver();
        if (sprite != null) Destroy(sprite);
        if (stageSurfaceSprite != null) Destroy(stageSurfaceSprite);
        if (stageSurfaceTexture != null) Destroy(stageSurfaceTexture);
        if (material != null) Destroy(material);
        if (groundMaterial != null) Destroy(groundMaterial);
        Application.targetFrameRate = previousFrameTarget;
    }
}
