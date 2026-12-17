using UnityEngine;

// Yalnız ses çıkışı: fizik, girdi kaynakları ve algılama eşiklerini değiştirmez.
[DisallowMultipleComponent]
public sealed class NeonAudio : MonoBehaviour
{
    private const string Key = "NeonLink.Audio.";
    private AudioSource effects, music;
    private AudioClip jump, land, bounce, hit, finish, click, tick, go;
    private bool wasGrounded = true, countdownActive;
    private int previousTick;
    private float musicIntensity = .7f;
    public float MasterVolume { get; private set; }
    public float MusicVolume { get; private set; }
    public float EffectsVolume { get; private set; }
    public bool Muted { get; private set; }
    public bool HasMusic => music != null && music.clip != null;

    public void Initialize(Camera camera, AudioClip soundtrack)
    {
        // Kodla kurulan kamera başlangıçta AudioListener içermeyebilir.
        if (FindAnyObjectByType<AudioListener>() == null) camera.gameObject.AddComponent<AudioListener>();
        effects = gameObject.AddComponent<AudioSource>();
        music = gameObject.AddComponent<AudioSource>();
        foreach (var source in new[] { effects, music })
        {
            source.playOnAwake = false;
            source.spatialBlend = 0; // Kare ilerledikçe ses uzaklaşmaz.
            source.dopplerLevel = 0;
        }
        effects.priority = 64; music.priority = 128; music.loop = true;
        jump = Load("Jump"); land = Load("Land"); bounce = Load("Bounce"); hit = Load("Hit");
        finish = Load("Finish"); click = Load("Click"); tick = Load("Tick"); go = Load("Go");
        MasterVolume = ReadVolume("Master", .75f);
        MusicVolume = ReadVolume("Music", .4f);
        EffectsVolume = ReadVolume("Effects", .7f);
        Muted = PlayerPrefs.GetInt(Key + "Muted", 0) == 1;
        // Suno dosyası Inspector'dan atanabilir veya bu Resources yoluna konabilir.
        music.clip = soundtrack != null ? soundtrack : Resources.Load<AudioClip>("Audio/Music/NeonMusic");
        ApplyVolumes();
        if (HasMusic) music.Play();
    }

    private static float ReadVolume(string name, float fallback)
    {
        float value = PlayerPrefs.GetFloat(Key + name, fallback);
        return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp01(value);
    }
    private static AudioClip Load(string name) => Resources.Load<AudioClip>("Audio/Effects/" + name);
    private void Play(AudioClip clip, float gain = 1)
    {
        if (effects != null && clip != null && !Muted && MasterVolume > 0 && EffectsVolume > 0)
            effects.PlayOneShot(clip, gain);
    }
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
    public void ResetRun() { wasGrounded = true; countdownActive = false; previousTick = 0; }
    public void EndRun(bool completed) { countdownActive = false; Play(completed ? finish : hit); }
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
        if (muted && effects != null) effects.Stop();
        ApplyVolumes();
    }
    private void ApplyVolumes()
    {
        if (effects != null) effects.volume = Muted ? 0 : MasterVolume * EffectsVolume;
        float level = MasterVolume * MusicVolume * musicIntensity;
        if (music != null) music.volume = Muted ? 0 : level;
    }
    public void SetMusicContext(bool playing)
    {
        musicIntensity = Mathf.MoveTowards(musicIntensity, playing ? 1 : .7f, Time.unscaledDeltaTime * .6f);
        ApplyVolumes();
    }
    private void OnApplicationPause(bool paused) { if (paused) PlayerPrefs.Save(); }
    private void OnDestroy() { PlayerPrefs.Save(); }
}
