using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Görsel katman: arka plan, platform ışıkları, engel yüzeyi ve zıplama efektleri.
// Rigidbody hızını, zıplama sayısını veya kamera/radar kararlarını değiştirmez.
public sealed class NeonStage : MonoBehaviour
{
    private static readonly Color Cyan = new Color(0.15f, 0.95f, 1);
    private static readonly Color Pink = new Color(1, 0.25f, 0.7f);
    private static readonly Color Lime = new Color(0.7f, 1, 0.3f);
    private Sprite square;
    private Material sharedMaterial;
    private Camera view;
    private Rigidbody2D actor;
    private PrototypeCharacter character;
    private Transform city;
    private Transform sky;
    private TrailRenderer trail;
    private ParticleSystem sparks;
    private Texture2D skyTexture;
    private Sprite skySprite;
    private Sprite citySprite;
    private SpriteRenderer cityBackdrop;
    private Texture2D hazardTexture;
    private Sprite hazardSprite;
    private VolumeProfile glowProfile;
    private readonly Dictionary<PrototypeLevels.HazardType,Sprite> hazardArt = new Dictionary<PrototypeLevels.HazardType,Sprite>();
    private IReadOnlyList<Vector2> roofSegments;
    private bool wasGrounded = true;
    private int nextPulse;
    private readonly Pulse[] pulses = new Pulse[8];

    // Her zıplamada yeni nesne üretmek yerine sekiz halkayı sırayla yeniden kullanırız.
    // center dünya konumudur; kare ilerlese de halka kalkış noktasında kalır.
    private sealed class Pulse
    {
        public LineRenderer line;
        public LineRenderer halo;
        public readonly Vector3[] points = new Vector3[33];
        public Vector2 center;
        public Color color;
        public float started;
        public float strength;
        public float duration, radius;
    }

    public void Initialize(Sprite sprite, Material material, Camera camera, Rigidbody2D player,
        PrototypeCharacter playerCharacter, IReadOnlyList<Collider2D> platforms, IReadOnlyList<Collider2D> obstacles,
        float finishX, IReadOnlyList<NeonHazard> hazards=null, IReadOnlyList<Vector2> segments=null,
        IReadOnlyList<PrototypeLevels.Combo> combos=null)
    {
        roofSegments=segments;
        square = sprite;
        sharedMaterial = material;
        view = camera;
        actor = player;
        character = playerCharacter;
        CreateSky();
        CreateCity();
        CreateCourseLights(platforms, obstacles, finishX);
        if(hazards!=null) foreach(var hazard in hazards) CreateHazardVisual(hazard);
        if(combos!=null) CreateComboHints(combos);
        CreateEffects();
        CreateNeonGlow();
    }

    private SpriteRenderer Panel(string title, Transform parent, Vector2 position,
        Vector2 size, Color color, int order)
    {
        GameObject item = new GameObject(title);
        item.transform.SetParent(parent, false);
        item.transform.localPosition = position;
        item.transform.localScale = new Vector3(size.x, size.y, 1);
        SpriteRenderer image = item.AddComponent<SpriteRenderer>();
        image.sprite = square;
        image.sharedMaterial = sharedMaterial;
        image.color = color;
        image.sortingOrder = order;
        return image;
    }

    private LineRenderer Line(string title, Color color, float width, int order, params Vector3[] points)
    {
        GameObject item = new GameObject(title);
        item.transform.SetParent(transform, false);
        LineRenderer line = item.AddComponent<LineRenderer>();
        line.sharedMaterial = sharedMaterial;
        line.useWorldSpace = true;
        line.widthMultiplier = width;
        line.startColor = line.endColor = color;
        line.sortingOrder = order;
        line.numCornerVertices = 2;
        line.numCapVertices = 2;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.positionCount = points.Length;
        line.SetPositions(points);
        return line;
    }

    private void CreateSky()
    {
        // Panoramanın arkasındaki sade mor geçiş, saydam resmi doldurur.
        // Texture2D'nin ikinci boyutu dikeydir; alt ve üst renk burada ayarlanır.
        const int height = 128;
        skyTexture = new Texture2D(1, height, TextureFormat.RGBA32, false);
        skyTexture.name = "Neon dusk";
        skyTexture.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[height];
        for (int y = 0; y < height; y++)
        {
            float t = y / (height - 1f);
            pixels[y] = Color.Lerp(new Color(0.16f, 0.055f, 0.26f),
                new Color(0.075f, 0.045f, 0.16f), t);
        }
        skyTexture.SetPixels(pixels);
        skyTexture.Apply(false, true);
        skySprite = Sprite.Create(skyTexture, new Rect(0, 0, 1, height), Vector2.one * 0.5f, 1);
        SpriteRenderer skyImage = Panel("Neon skyline sky", transform, new Vector2(14, 3),
            new Vector2(100, 24f / height), Color.white, -50);
        skyImage.sprite = skySprite;
        sky = skyImage.transform;
    }

    private void CreateCity()
    {
        city = new GameObject("Distant neon city").transform;
        city.SetParent(transform, false);
        Texture2D panorama = Resources.Load<Texture2D>("NeonCityBackdrop");
        // Resources.Load yolunda uzantı kullanılmaz. Dosya Assets/Resources/NeonCityBackdrop.png'dir.
        // Sprite yalnız resmi çizer; şehir için Collider oluşturulmaz.
        if (panorama != null)
        {
            citySprite = Sprite.Create(panorama, new Rect(0, 0, panorama.width, panorama.height),
                Vector2.one * 0.5f, 100);
            cityBackdrop = Panel("Pixel neon panorama", city, new Vector2(6.5f, 0.25f),
                Vector2.one, new Color(1, 1, 1, 0.58f), -40);
            // Son renk bileşeni alfa: 0 tamamen saydam, 1 tamamen opak. Burada %58 opaktır.
            cityBackdrop.sprite = citySprite;
            FitPanorama();
            return;
        }

        // Görsel bulunamazsa şehir silüetiyle çalışmaya devam eder.
        var random = new System.Random(42);
        for (int i = 0; i < 23; i++)
        {
            float x = -18 + i * 3;
            float height = 2.2f + (float)random.NextDouble() * 4.2f;
            float width = 1.4f + (float)random.NextDouble() * 1.2f;
            Color accent = i % 3 == 0 ? Pink : Cyan;
            Panel("City tower", city, new Vector2(x, -2 + height * 0.5f),
                new Vector2(width, height), new Color(0.055f, 0.09f, 0.2f), -35);
            Panel("Tower neon edge", city, new Vector2(x - width * 0.5f, -2 + height * 0.5f),
                new Vector2(0.025f, height), new Color(accent.r, accent.g, accent.b, 0.3f), -34);
            for (int row = 0; row < Mathf.FloorToInt(height / 0.55f); row++)
                for (int column = 0; column < 3; column++)
                {
                    if (random.Next(3) == 0) continue;
                    Panel("Tower window", city, new Vector2(x - width * 0.28f + column * width * 0.28f,
                        -1.65f + row * 0.55f), new Vector2(width * 0.12f, 0.14f),
                        new Color(accent.r, accent.g, accent.b, 0.5f), -33);
                }
            Panel("Tower antenna", city, new Vector2(x, -2 + height + 0.35f),
                new Vector2(0.025f, 0.7f), new Color(accent.r, accent.g, accent.b, 0.5f), -34);
        }
    }

    private void FitPanorama()
    {
        if (cityBackdrop == null) return;
        // Geniş Game pencerelerinde de kenar açılmadan, oranı korunarak büyür.
        float height = Mathf.Max(12.5f, view.orthographicSize * 2 + 1);
        float width = view.orthographicSize * 2 * view.aspect + 18;
        float scale = Mathf.Max(height / citySprite.bounds.size.y, width / citySprite.bounds.size.x);
        cityBackdrop.transform.localScale = Vector3.one * scale;
    }

    private void CreateCourseLights(IReadOnlyList<Collider2D> platforms, IReadOnlyList<Collider2D> obstacles, float finishX)
    {
        // Çizgilerin sıralaması arkadan öne: şehir -40, zemin -2, ışıklar 0/1/2.
        // Zeminin üst kenarı kalır; altındaki kesik işaretler özellikle çizilmez.
        if(roofSegments!=null)
            foreach(var span in roofSegments)
                Line("Roof cyan edge",new Color(Cyan.r,Cyan.g,Cyan.b,.55f),.035f,0,new Vector3(span.x,-1.99f),new Vector3(span.y,-1.99f));
        else
            Line("Runway cyan edge",new Color(Cyan.r,Cyan.g,Cyan.b,.55f),.035f,0,new Vector3(-12,-1.99f),new Vector3(finishX+8,-1.99f));
        foreach (Collider2D platform in platforms) CreatePlatformLights(platform.bounds);
        CreateHazardArt(obstacles);
        Line("Finish portal", Lime, 0.07f, 2,
            new Vector3(finishX - 0.5f, -2), new Vector3(finishX - 0.5f, 0.8f),
            new Vector3(finishX + 0.5f, 0.8f), new Vector3(finishX + 0.5f, -2));
        Line("Finish portal halo", new Color(Lime.r, Lime.g, Lime.b, 0.16f), 0.25f, 1,
            new Vector3(finishX - 0.5f, -2), new Vector3(finishX - 0.5f, 0.8f),
            new Vector3(finishX + 0.5f, 0.8f), new Vector3(finishX + 0.5f, -2));
    }

    private void CreateHazardArt(IReadOnlyList<Collider2D> obstacles)
    {
        // Tek ortak doku tüm engellerde kullanılır. Collider'lar JumpPrototype'ta kalır.
        // Merkezde dolgu, kenarda pah/ışık, dışta saydam parıltı hesaplanır.
        const int size = 112;
        Color[] pixels = new Color[size * size];
        Color rim = new Color(1, 0.53f, 0.8f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - 55.5f), dy = Mathf.Abs(y - 55.5f);
                // Pahlı köşeler ve tek parça, yumuşak renk geçişli yüzey; iç çizgi yoktur.
                float edge = Mathf.Max(Mathf.Max(dx, dy) - 39.5f, (dx + dy - 71) * 0.7071f);
                Color color;
                if (edge <= 0)
                {
                    float height = Mathf.Clamp01((y - 16) / 79f);
                    color = Color.Lerp(new Color(0.19f, 0.035f, 0.16f),
                        new Color(0.6f, 0.15f, 0.4f), height * height);
                    float bevel = 1 - Mathf.Clamp01((-edge - 2) / 6);
                    float light = y > 55 || x < 55 ? 0.48f : 0.17f;
                    color = Color.Lerp(color, rim, edge > -2 ? 0.95f : bevel * light);
                    color.a = 1;
                }
                else
                {
                    color = Pink;
                    color.a = Mathf.Exp(-edge * 0.32f) * 0.24f;
                }
                pixels[y * size + x] = color;
            }
        hazardTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        hazardTexture.name = "Neon bevel hazard";
        hazardTexture.filterMode = FilterMode.Bilinear;
        hazardTexture.wrapMode = TextureWrapMode.Clamp;
        hazardTexture.SetPixels(pixels);
        hazardTexture.Apply(false, true);
        // 80 piksellik ana yüzey, mevcut 0.8 birimlik çarpışma alanıyla aynı boydadır.
        hazardSprite = Sprite.Create(hazardTexture, new Rect(0, 0, size, size), Vector2.one * 0.5f, 80);
        foreach (Collider2D obstacle in obstacles)
        {
            SpriteRenderer image = obstacle.GetComponent<SpriteRenderer>();
            image.sprite = hazardSprite;
            image.color = Color.white;
            image.sortingOrder = 2;
        }
    }

    // Her türün sade silüeti farklıdır; mevcut şehir/HUD ve kareye dokunulmaz.
    private void CreateHazardVisual(NeonHazard hazard)
    {
        var d=hazard.Definition;
        var type=d.Type;
        if(type==PrototypeLevels.HazardType.Block) return;
        if(type==PrototypeLevels.HazardType.Gap)
        {
            foreach(float side in new[]{-1f,1f})
                Panel("Gap edge",transform,new Vector2(d.X+side*d.Width/2,d.SurfaceY-.12f),new Vector2(.07f,.24f),Pink,2);
            return;
        }
        if(!hazardArt.TryGetValue(type,out Sprite art))
        {
            art=DrawHazard(type); hazardArt.Add(type,art);
        }
        var visual=new GameObject(type+" neon art"); visual.transform.SetParent(hazard.transform,false);
        var renderer=visual.AddComponent<SpriteRenderer>(); renderer.sprite=art; renderer.sharedMaterial=sharedMaterial;
        renderer.sortingOrder=2;
        if(type==PrototypeLevels.HazardType.BouncePad) visual.transform.localScale=new Vector3(1,3,1);
        hazard.Art=renderer;
        if(type==PrototypeLevels.HazardType.PulseGate)
            foreach(float side in new[]{-1f,1f})
                Line("Gate post",Cyan,.035f,2,new Vector3(d.X+side*(d.Width/2+.08f),d.SurfaceY),new Vector3(d.X+side*(d.Width/2+.08f),d.SurfaceY+d.Height));
        hazard.Tick(0,null);
    }
    private Sprite DrawHazard(PrototypeLevels.HazardType type)
    {
        const int size=128;
        var pixels=new Color[size*size];
        for(int y=0;y<size;y++) for(int x=0;x<size;x++)
        {
            float u=(x+.5f)/size,v=(y+.5f)/size, dx=u-.5f,dy=v-.5f;
            Color color=Color.clear;
            switch(type)
            {
                case PrototypeLevels.HazardType.Spikes:
                    float triangle=1-Mathf.Abs(Mathf.Repeat(u*3,1)*2-1);
                    if(v<triangle*.92f) color=Color.Lerp(new Color(.32f,.04f,.23f),Pink,v);
                    if(Mathf.Abs(v-triangle*.92f)<.045f) color=new Color(1,.65f,.85f);
                    break;
                case PrototypeLevels.HazardType.LaserFence:
                    if(Mathf.Abs(dy)<.075f) color=new Color(1,.6f,.85f);
                    else if(Mathf.Abs(dy)<.18f) color=new Color(1,.2f,.6f,.22f);
                    if((u<.055f || u>.945f) && v<.8f) color=Cyan;
                    break;
                case PrototypeLevels.HazardType.PulseGate:
                    color=new Color(.7f,.16f,.9f,.5f);
                    if(u<.04f || u>.96f || v<.04f || v>.96f || Mathf.Abs(dx)<.04f) color=new Color(1,.48f,.82f);
                    break;
                case PrototypeLevels.HazardType.Drone:
                    if(Mathf.Abs(dx)+Mathf.Abs(dy)*.8f<.4f) color=Color.Lerp(new Color(.17f,.09f,.32f),Cyan,v);
                    if(Mathf.Abs(dy)<.055f && Mathf.Abs(dx)<.46f) color=new Color(.5f,1,1);
                    if(dx*dx+dy*dy<.025f) color=Pink;
                    break;
                case PrototypeLevels.HazardType.SawRoller:
                    float radius=Mathf.Sqrt(dx*dx+dy*dy), angle=Mathf.Atan2(dy,dx);
                    float teeth=.39f+.065f*Mathf.Cos(angle*12);
                    if(radius<teeth) color=radius>.29f ? new Color(1,.56f,.8f) : new Color(.35f,.08f,.3f);
                    if(radius<.09f) color=Cyan;
                    break;
                case PrototypeLevels.HazardType.BouncePad:
                    if(v<.35f) color=Cyan;
                    if(Mathf.Abs(v-(.92f-Mathf.Abs(dx)*1.3f))<.09f) color=Lime;
                    break;
                case PrototypeLevels.HazardType.CrumbleTile:
                    color=new Color(.12f,.27f,.35f);
                    if(v>.86f) color=new Color(1,.66f,.3f);
                    if(Mathf.Abs(v-(.5f+.18f*Mathf.Sin(u*25)))<.04f) color=new Color(.035f,.045f,.09f);
                    break;
                default:
                    color=Color.Lerp(new Color(.25f,.07f,.24f),Pink,v*.5f);
                    if(u<.04f || u>.96f || v<.04f || v>.96f) color=new Color(1,.55f,.82f);
                    break;
            }
            pixels[y*size+x]=color;
        }
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,false); texture.name=type+" procedural neon";
        texture.filterMode=FilterMode.Bilinear; texture.SetPixels(pixels); texture.Apply(false,true);
        return Sprite.Create(texture,new Rect(0,0,size,size),Vector2.one*.5f,size);
    }

    private void CreatePlatformLights(Bounds deck)
    {
        // Ölçüleri collider sınırlarından alırız; platform yüksekliği değişince ışık ve ayakları da uyar.
        Line("Upper deck glow", Cyan, 0.06f, 2,
            new Vector3(deck.min.x, deck.max.y), new Vector3(deck.max.x, deck.max.y));
        Line("Upper deck glow halo", new Color(Cyan.r, Cyan.g, Cyan.b, 0.15f), 0.22f, 1,
            new Vector3(deck.min.x, deck.max.y), new Vector3(deck.max.x, deck.max.y));
        for (float x = deck.min.x + 0.4f; x < deck.max.x; x += 1.25f)
            Panel("Upper deck light", transform, new Vector2(x, deck.center.y),
                new Vector2(0.55f, 0.045f), Cyan, 2);
        for (float x = deck.min.x + 1; x < deck.max.x; x += 4)
        {
            float supportHeight = deck.min.y + 2;
            float supportY = -2 + supportHeight * 0.5f;
            Panel("Deck support", transform, new Vector2(x, supportY),
                new Vector2(0.12f, supportHeight), new Color(0.08f, 0.35f, 0.47f), -3);
            Panel("Deck support light", transform, new Vector2(x, supportY),
                new Vector2(0.035f, supportHeight - 0.1f), new Color(Cyan.r, Cyan.g, Cyan.b, 0.4f), -2);
        }
    }

    private void CreateComboHints(IReadOnlyList<PrototypeLevels.Combo> combos)
    {
        foreach(var combo in combos)
        {
            if((combo.Kind!=PrototypeLevels.ComboKind.TrampolineLaunch && combo.Kind!=PrototypeLevels.ComboKind.FinalMix) || combo.Decks.Count==0) continue;
            foreach(var hazard in combo.Hazards)
            {
                if(hazard.Type!=PrototypeLevels.HazardType.BouncePad) continue;
                var deck=combo.Decks[0];
                Vector2 start=new Vector2(hazard.X+.4f,hazard.SurfaceY+.2f),target=new Vector2(deck.Left+1,deck.Top+.15f);
                Vector2 direction=(target-start).normalized,normal=new Vector2(-direction.y,direction.x);
                Vector2 tip=Vector2.Lerp(start,target,.5f)+direction*.2f;
                Line("Launch landing hint",new Color(Lime.r,Lime.g,Lime.b,.65f),.045f,1,
                    tip-direction*.22f+normal*.12f,tip,tip-direction*.22f-normal*.12f);
                break;
            }
        }
    }

    private void CreateEffects()
    {
        // TrailRenderer karenin arkasında kısa bir iz bırakır. time, izin saniye cinsinden ömrüdür.
        // İz parkura aittir: bölüm değişince eski iz de kökle birlikte temizlenir.
        GameObject trailObject = new GameObject("Neon trail");
        trailObject.transform.SetParent(transform, false);
        trailObject.transform.position = actor.transform.position;
        trail = trailObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = sharedMaterial;
        trail.time = 0.16f;
        trail.minVertexDistance = 0.05f;
        trail.widthMultiplier = 0.16f;
        trail.startColor = new Color(Cyan.r, Cyan.g, Cyan.b, 0.6f);
        trail.endColor = new Color(Pink.r, Pink.g, Pink.b, 0);
        trail.sortingOrder = 1;
        trail.emitting = false;
        trail.shadowCastingMode = ShadowCastingMode.Off;

        GameObject particles = new GameObject("Neon sparks");
        // Otomatik parçacık yayılımı kapalıdır; yalnız EmitJump/iniş/bitiş çağrıları parçacık üretir.
        // World simülasyonu kıvılcımların kareye yapışmadan kalkış yerinden dağılmasını sağlar.
        particles.transform.SetParent(transform, false);
        sparks = particles.AddComponent<ParticleSystem>();
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = sparks.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.28f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.065f);
        main.startSpeed = 0;
        main.gravityModifier = 0.25f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 96;
        var emission = sparks.emission;
        emission.enabled = false;
        var shape = sparks.shape;
        shape.enabled = false;
        var fade = sparks.colorOverLifetime;
        fade.enabled = true;
        Gradient fading = new Gradient();
        fading.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0.8f, 0), new GradientAlphaKey(0, 1) });
        fade.color = fading;
        // Parçacık ömrü boyunca alfa 0'a, boyut dörtte bire iner; aniden kaybolmaz.
        var size = sparks.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0.25f));
        ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = sharedMaterial;
        renderer.sortingOrder = 5;
        sparks.Play();
        for (int i = 0; i < pulses.Length; i++)
        {
            LineRenderer line = Line("Jump pulse", Cyan, 0.035f, 4, new Vector3[33]);
            line.enabled = false;
            LineRenderer halo = Line("Jump pulse halo", Cyan, 0.18f, 3, new Vector3[33]);
            halo.enabled = false;
            pulses[i] = new Pulse { line = line, halo = halo };
        }
    }

    private void CreateNeonGlow()
    {
        // Bloom yalnız parlak piksellerin çevresine yumuşak ışık yayar; ekranı aydınlatan fiziksel ışık değildir.
        view.allowHDR = true;
        view.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        GameObject lighting = new GameObject("Neon glow");
        lighting.transform.SetParent(transform, false);
        Volume volume = lighting.AddComponent<Volume>();
        volume.isGlobal = true;
        glowProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        Bloom bloom = glowProfile.Add<Bloom>(true);
        bloom.threshold.Override(0.6f);
        bloom.intensity.Override(0.7f);
        bloom.scatter.Override(0.6f);
        volume.sharedProfile = glowProfile;
    }

    public void EmitJump(Vector2 position)
    {
        // position karenin merkezidir. 0.38 aşağısı ayak hizasıdır (kare yüksekliği 0.8).
        // Kıvılcım sayısı 12; gerçek boyut, hız ve ömür EmitBurst içindeki jump dalında ayarlanır.
        EmitBurst(position - Vector2.up * 0.38f, new Color(0.3f, 1.25f, 1.5f), 12, 1, true);
    }

    public void EmitFinish(Vector2 position)
    {
        EmitBurst(position, Lime, 24);
    }

    public void EmitPass(Vector2 position) => EmitBurst(position,Cyan,10,.65f,false,.3f);
    public void EmitBounce(Vector2 position) => EmitBurst(position-Vector2.up*.38f,Lime,6,.55f);
    public void SetStreak(int multiplier)
    {
        if(trail==null) return;
        float boost=multiplier>=3 ? (multiplier-2)/3f : 0;
        trail.time=.16f+.11f*boost;
        trail.widthMultiplier=.16f+.03f*boost;
        trail.startColor=new Color(Cyan.r,Cyan.g,Cyan.b,.6f+.25f*boost);
    }

    private void EmitBurst(Vector2 position, Color color, int amount, float strength = 1, bool jump = false, float lifetime=0)
    {
        // Zıplama daha belirgin, iniş daha küçük ve kısadır. Halkayı ve kıvılcımları aynı noktada başlat.
        Pulse pulse = pulses[nextPulse];
        nextPulse = (nextPulse + 1) % pulses.Length;
        pulse.center = position;
        pulse.color = color;
        pulse.started = Time.time;
        pulse.strength = strength;
        pulse.duration = jump ? 0.45f : 0.3f;
        pulse.radius = jump ? 1.1f : 0.75f;
        pulse.line.widthMultiplier = jump ? 0.06f : 0.035f;
        pulse.line.enabled = true;
        pulse.halo.enabled = jump;
        for (int i = 0; i < amount; i++)
            sparks.Emit(new ParticleSystem.EmitParams {
                position = position + new Vector2(Random.Range(-0.16f, 0.16f), 0),
                velocity = new Vector3(Random.Range(-2.1f, 2.1f),
                    jump ? Random.Range(1.6f, 3.2f) : Random.Range(0.5f, 2.1f)) * strength,
                startColor = color,
                startSize = jump ? Random.Range(0.075f, 0.12f) : Random.Range(0.035f, 0.065f),
                startLifetime = lifetime>0 ? lifetime : jump ? Random.Range(0.32f, 0.46f) : Random.Range(0.18f, 0.28f),
            }, 1);
    }

    public void ResetEffects()
    {
        SetStreak(0);
        // RETRY sırasında önceki turdan iz, parçacık veya açık halka bırakma.
        if (trail != null)
        {
            trail.emitting = false;
            trail.transform.position = actor.position;
            trail.Clear();
        }
        if (sparks != null) sparks.Clear();
        foreach (Pulse pulse in pulses)
            if (pulse != null) { pulse.line.enabled = false; pulse.halo.enabled = false; }
        wasGrounded = true;
    }

    private void LateUpdate()
    {
        if (actor == null) return;
        float cameraX = view.transform.position.x;
        // Uzayan parkurda panorama kenarı açılmaz; merkez en fazla 8 birim geride kalır.
        city.localPosition = new Vector3(Mathf.Clamp(cameraX * .65f, cameraX - 14.5f, cameraX + 1.5f), 0, 0);
        sky.position = new Vector3(cameraX, 3, 0);
        trail.transform.position = actor.transform.position;
        // Kamera ile aynı miktarda kaymadığı için şehir daha yavaş akar (paralaks derinliği).
        FitPanorama();
        bool grounded = character.IsGrounded;
        trail.emitting = actor.simulated && Mathf.Abs(actor.linearVelocity.x) > 0.2f;
        if (actor.simulated && grounded && !wasGrounded)
            EmitBurst(actor.position - Vector2.up * 0.38f, Pink, 4, 0.5f);
        wasGrounded = grounded;
        foreach (Pulse pulse in pulses)
        {
            if (!pulse.line.enabled) continue;
            float age = (Time.time - pulse.started) / pulse.duration;
            // age 0→1 iken halka genişler ve solar. Tamamlanınca havuza geri döner.
            if (age >= 1)
            {
                pulse.line.enabled = false;
                pulse.halo.enabled = false;
                continue;
            }
            Color color = pulse.color;
            color.a = (1 - age) * 0.9f;
            pulse.line.startColor = pulse.line.endColor = color;
            color.a = (1 - age) * 0.18f;
            pulse.halo.startColor = pulse.halo.endColor = color;
            float radius = Mathf.Lerp(0.12f, pulse.radius, age) * pulse.strength;
            for (int i = 0; i < pulse.points.Length; i++)
            {
                float angle = i * Mathf.PI * 2 / (pulse.points.Length - 1);
                pulse.points[i] = new Vector3(pulse.center.x + Mathf.Cos(angle) * radius,
                    pulse.center.y + Mathf.Sin(angle) * radius * 0.22f);
            }
            pulse.line.SetPositions(pulse.points);
            if (pulse.halo.enabled) pulse.halo.SetPositions(pulse.points);
        }
    }

    private void OnDestroy()
    {
        // Çalışma anında üretilen dokuları/sprite'ları temizle. Resources'taki PNG'yi silme.
        foreach(var art in hazardArt.Values) { if(art!=null) { Destroy(art.texture); Destroy(art); } }
        if (skySprite != null) Destroy(skySprite);
        if (citySprite != null) Destroy(citySprite);
        if (skyTexture != null) Destroy(skyTexture);
        if (hazardSprite != null) Destroy(hazardSprite);
        if (hazardTexture != null) Destroy(hazardTexture);
        if (glowProfile != null) Destroy(glowProfile);
    }
}
