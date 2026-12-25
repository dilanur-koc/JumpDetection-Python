using UnityEngine;

// Yalnız ses çıkışı: fizik, girdi kaynakları ve algılama eşiklerini değiştirmez.
[DisallowMultipleComponent]
public sealed class NeonAudio : MonoBehaviour
{
    private const string Key = "NeonLink.Audio.";
    private AudioSource effects, accent, music, tension, menuMusic;
    private AudioSource[] voices;
    private readonly float[] voiceUntil=new float[2];
    private readonly int[] voicePriority=new int[2];
    private AudioClip jump, land, bounce, hit, finish, click, tick, go, pass, combo;
    private bool wasGrounded = true, countdownActive;
    private int previousTick;
    private float musicIntensity = .7f;
    private float menuMix=1;
    public float MasterVolume { get; private set; }
    public float MusicVolume { get; private set; }
    public float EffectsVolume { get; private set; }
    public bool Muted { get; private set; }
    public bool HasMusic => music != null && music.clip != null;
    public bool HasTensionLayer => tension != null && tension.clip != null;
    public bool HasMenuMusic => menuMusic!=null && menuMusic.clip!=null;
    public float TensionLevel { get; private set; }

    public void Initialize(Camera camera, AudioClip soundtrack)
    {
        // Kodla kurulan kamera başlangıçta AudioListener içermeyebilir.
        if (FindAnyObjectByType<AudioListener>() == null) camera.gameObject.AddComponent<AudioListener>();
        effects = gameObject.AddComponent<AudioSource>();
        accent = gameObject.AddComponent<AudioSource>();
        voices=new[]{effects,accent};
        music = gameObject.AddComponent<AudioSource>();
        tension = gameObject.AddComponent<AudioSource>();
        menuMusic = gameObject.AddComponent<AudioSource>();
        foreach (var source in new[] { effects, accent, music, tension, menuMusic })
        {
            source.playOnAwake = false;
            source.spatialBlend = 0; // Kare ilerledikçe ses uzaklaşmaz.
            source.dopplerLevel = 0;
        }
        effects.priority = 64; music.priority = 128; music.loop = true;
        tension.priority = 100; tension.loop = true;
        menuMusic.priority=128; menuMusic.loop=true;
        menuMusic.clip=Resources.Load<AudioClip>("Audio/Music/NeonMenu");
        if(!HasMenuMusic) menuMix=0;
        jump = Load("Jump"); land = Load("Land"); bounce = Load("Bounce"); hit = Load("Hit");
        finish = Load("Finish"); click = Load("Click"); tick = Load("Tick"); go = Load("Go");
        pass=Load("Pass"); combo=Load("Combo");
        MasterVolume = ReadVolume("Master", .75f);
        MusicVolume = ReadVolume("Music", .4f);
        EffectsVolume = ReadVolume("Effects", .7f);
        Muted = PlayerPrefs.GetInt(Key + "Muted", 0) == 1;
        // Suno dosyası Inspector'dan atanabilir veya bu Resources yoluna konabilir.
        music.clip = soundtrack != null ? soundtrack : Resources.Load<AudioClip>("Audio/Music/NeonMusic");
        var companion = Resources.Load<AudioClip>("Audio/Music/NeonTension");
        // Gerilim katmanı yalnız aynı uzunluk/saatteki özgün döngüyle eşleşir.
        // Farklı tempolu Suno parçasına uyumsuz bir ritim zorla bindirilmez.
        if (soundtrack == null && HasMusic && companion != null
            && companion.samples == music.clip.samples && companion.frequency == music.clip.frequency)
            tension.clip = companion;
        ApplyVolumes();
        if (HasMusic || HasMenuMusic)
        {
            // Aynı DSP anında başlayıp sessizken de ilerlerler; ritim hızlanmaz.
            double start = AudioSettings.dspTime + .1;
            if(HasMusic) music.PlayScheduled(start);
            if (HasTensionLayer) tension.PlayScheduled(start);
            if(HasMenuMusic) menuMusic.PlayScheduled(start);
        }
    }

    private static float ReadVolume(string name, float fallback)
    {
        float value = PlayerPrefs.GetFloat(Key + name, fallback);
        return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp01(value);
    }
    private static AudioClip Load(string name) => Resources.Load<AudioClip>("Audio/Effects/" + name);
    private void Play(AudioClip clip, float gain = 1)
        => PlayEffect(clip,gain,1,3);
    private void PlayEffect(AudioClip clip,float gain,float pitch,int priority)
    {
        if(voices==null || clip==null || Muted || MasterVolume<=0 || EffectsVolume<=0) return;
        int slot=-1;
        for(int i=0;i<voices.Length;i++)
            if(Time.unscaledTime>=voiceUntil[i]) { slot=i; break; }
        if(slot<0)
        {
            slot=voicePriority[0]<=voicePriority[1] ? 0 : 1;
            if(voicePriority[slot]>priority) return;
        }
        // İki ses yuvası sınırı: müzik pitch'i ve diğer yuvada çalan zıplama etkilenmez.
        var voice=voices[slot]; voice.Stop(); voice.pitch=pitch;
        voiceUntil[slot]=Time.unscaledTime+clip.length/pitch; voicePriority[slot]=priority;
        voice.PlayOneShot(clip,gain);
    }
    public static float PassPitch(int multiplier) => 1+.075f*(Mathf.Clamp(multiplier,1,5)-1);
    public void PlayPass(int multiplier) => PlayEffect(pass,.8f,PassPitch(multiplier),1);
    public void PlayCombo() => PlayEffect(combo,.7f,1,2);
    public void PlayJump() => Play(jump);
    public void PlayBounce() => Play(bounce);
    public void PlayClick() => Play(click, .65f);
    public void PreviewEffect() => Play(jump);
    public void ObserveGround(bool grounded)
    {
        // İlk yerleştirme sessizdir; yalnız havadan zemine geçiş ses çıkarır.
        if (grounded && !wasGrounded) Play(land, .7f);
        wasGrounded = grounded;
    }
    private void StopEffects()
    {
        if(voices==null) return;
        for(int i=0;i<voices.Length;i++) { voices[i].Stop(); voiceUntil[i]=0; voicePriority[i]=0; }
    }
    public void ResetRun() { StopEffects(); wasGrounded = true; countdownActive = false; previousTick = 0; TensionLevel = 0; ApplyVolumes(); }
    public void EndRun(bool completed) { countdownActive = false; TensionLevel = 0; ApplyVolumes(); Play(completed ? finish : hit); }
    public void ObserveCountdown(float remaining, bool active)
    {
        if (!active) { countdownActive = false; previousTick = 0; return; }
        int number = Mathf.CeilToInt(remaining);
        if (number > 0)
        {
            if (number != previousTick) Play(tick, .65f);
            countdownActive = true;
        }
        else if (countdownActive) { Play(go, .8f); countdownActive = false; }
        previousTick = number;
    }
    public void SetVolumes(float master, float soundtrack, float sfx)
    {
        MasterVolume = Mathf.Clamp01(master); MusicVolume = Mathf.Clamp01(soundtrack); EffectsVolume = Mathf.Clamp01(sfx);
        PlayerPrefs.SetFloat(Key + "Master", MasterVolume);
        PlayerPrefs.SetFloat(Key + "Music", MusicVolume);
        PlayerPrefs.SetFloat(Key + "Effects", EffectsVolume);
        ApplyVolumes();
    }
    public void SetMuted(bool muted)
    {
        Muted = muted; PlayerPrefs.SetInt(Key + "Muted", muted ? 1 : 0);
        if (muted) StopEffects();
        ApplyVolumes();
    }
    private void ApplyVolumes()
    {
        if (effects != null) effects.volume = Muted ? 0 : MasterVolume * EffectsVolume;
        if (accent != null) accent.volume = Muted ? 0 : MasterVolume * EffectsVolume;
        float level = MasterVolume * MusicVolume * musicIntensity;
        // Oyun karışımı/seviyesi aynıdır; menüye geçerken yalnız iki parça çapraz solar.
        if (music != null) music.volume = Muted ? 0 : level * (1-menuMix) * (1 - (HasTensionLayer ? .14f * TensionLevel : 0));
        if (tension != null) tension.volume = Muted ? 0 : level * (1-menuMix) * .85f * TensionLevel;
        if(menuMusic!=null) menuMusic.volume=Muted ? 0 : MasterVolume*MusicVolume*.7f*menuMix;
    }
    // Engelin yatay uzaklığı hızla zamana çevrilir: tüm bölümlerde aynı uyarı süresi.
    public static float ThreatAt(float secondsToHazard)
    {
        if (float.IsNaN(secondsToHazard)) return 0;
        return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.4f, .25f, secondsToHazard));
    }
    public void SetMusicContext(bool playing, float threat = 0, bool inRun = true)
    {
        menuMix=Mathf.MoveTowards(menuMix,HasMenuMusic && !inRun ? 1 : 0,Time.unscaledDeltaTime*3);
        musicIntensity = Mathf.MoveTowards(musicIntensity, playing ? 1 : .7f, Time.unscaledDeltaTime * .6f);
        float target = playing ? Mathf.Clamp01(threat) : 0;
        float rate = target > TensionLevel ? 7 : 2.5f;
        TensionLevel = Mathf.Lerp(TensionLevel, target, 1 - Mathf.Exp(-rate * Time.unscaledDeltaTime));
        ApplyVolumes();
    }
    private void OnApplicationPause(bool paused) { if (paused) PlayerPrefs.Save(); }
    private void OnDestroy() { PlayerPrefs.Save(); }
}
