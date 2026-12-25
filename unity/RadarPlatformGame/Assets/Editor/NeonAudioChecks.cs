using System;
using System.Reflection;
using UnityEngine;

// PrototypeLevelChecks'in ayrı test projesinde çalışır; donanım veya gerçek SQL kullanmaz.
public static class NeonAudioChecks
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("AUDIO CHECK FAILED: " + message);
        Debug.Log("AUDIO PASS: " + message);
    }

    public static void Verify(NeonAudio sound)
    {
        Check(sound != null, "audio controller exists");
        foreach (string name in new[] { "Jump", "Land", "Bounce", "Hit", "Finish", "Click", "Tick", "Go", "Pass", "Combo" })
        {
            var clip = Resources.Load<AudioClip>("Audio/Effects/" + name);
            Check(clip != null && clip.samples > 0 && clip.channels == 1 && clip.length < 1.2f,
                  name + " imports as a short mono audio clip");
        }
        var effects = (AudioSource)typeof(NeonAudio).GetField("effects", Flags).GetValue(sound);
        var music = (AudioSource)typeof(NeonAudio).GetField("music", Flags).GetValue(sound);
        var tension = (AudioSource)typeof(NeonAudio).GetField("tension", Flags).GetValue(sound);
        var accent = (AudioSource)typeof(NeonAudio).GetField("accent", Flags).GetValue(sound);
        var menuMusic = (AudioSource)typeof(NeonAudio).GetField("menuMusic", Flags).GetValue(sound);
        float master = sound.MasterVolume, track = sound.MusicVolume, sfx = sound.EffectsVolume;
        bool muted = sound.Muted;
        try
        {
            sound.SetMuted(false);
            sound.SetVolumes(.5f, .4f, .6f);
            Check(Mathf.Abs(effects.volume - .3f) < .001f, "master and effects gain combine");
            Check(sound.HasMenuMusic && Mathf.Abs(menuMusic.volume-.14f)<.001f && music.volume==0,
                  "dedicated menu track uses music settings while the game loop stays silent");
            sound.SetMuted(true);
            Check(effects.volume == 0 && accent.volume==0 && music.volume == 0 && tension.volume == 0 && menuMusic.volume==0, "mute silences all sources");
            sound.SetMuted(false);
            Check(Mathf.Abs(effects.volume - .3f) < .001f, "unmute restores the previous gain");
            sound.SetVolumes(-1, 2, 2);
            Check(sound.MasterVolume == 0 && sound.MusicVolume == 1 && sound.EffectsVolume == 1,
                  "volume range is clamped");
            Check(music.loop && music.spatialBlend == 0 && effects.spatialBlend == 0,
                  "music loops and both sources are 2D");
            var trackAsset = Resources.Load<AudioClip>("Audio/Music/NeonMusic");
            Check(sound.HasMusic == (trackAsset != null) && music.clip == trackAsset,
                  "optional soundtrack is loaded when present");
            if (trackAsset != null)
                Check(trackAsset.channels == 2 && trackAsset.length > 10 && music.loop,
                      "background soundtrack imports as a looping stereo clip");
            Check(NeonAudio.ThreatAt(float.PositiveInfinity) == 0 && NeonAudio.ThreatAt(3) == 0,
                  "safe distance keeps tension quiet");
            Check(NeonAudio.ThreatAt(.1f) == 1 && NeonAudio.ThreatAt(1) > NeonAudio.ThreatAt(2),
                  "tension grows as time to the obstacle decreases");
            Check(sound.HasTensionLayer && tension.clip.samples == music.clip.samples
                && tension.clip.frequency == music.clip.frequency && tension.loop,
                "companion layer has the same loop clock");
            sound.SetVolumes(.5f, .4f, .6f);
            for (int i=0;i<80;i++) sound.SetMusicContext(true, 1);
            Check(sound.TensionLevel > .5f && tension.volume > 0, "active danger fades the tension layer in");
            Check(menuMusic.volume==0,"gameplay crossfade completely releases the menu track");
            Check(music.pitch == 1 && tension.pitch == 1, "danger preserves the original tempo and pitch");
            sound.SetMuted(true);
            Check(tension.volume == 0, "mute also silences active danger");
            sound.SetMuted(false);
            for (int i=0;i<400;i++) sound.SetMusicContext(false, 1);
            Check(sound.TensionLevel < .001f, "lobby and first-event wait fade tension out");
            sound.ResetRun();
            Check(NeonAudio.PassPitch(1)==1 && NeonAudio.PassPitch(5)==NeonAudio.PassPitch(9)
                && NeonAudio.PassPitch(3)>NeonAudio.PassPitch(2),"pass pitch rises and caps at x5");
            sound.PlayPass(1); sound.PlayCombo(); sound.PlayJump(); sound.PlayPass(5);
            var voices=(AudioSource[])typeof(NeonAudio).GetField("voices",Flags).GetValue(sound);
            Check(voices.Length==2 && music.pitch==1 && tension.pitch==1,"effect spam is limited to two voices without retuning music");
            sound.SetMuted(true); Check(accent.volume==0 && effects.volume==0,"mute covers both effect voices");
            sound.SetMuted(false); sound.ResetRun();
            Check(sound.TensionLevel == 0 && tension.volume == 0, "retry clears tension immediately");
            for(int i=0;i<100;i++) sound.SetMusicContext(true,0,true);
            Check(Mathf.Abs(music.volume-.2f)<.001f,"active gameplay music retains the original master x music level");
            for(int i=0;i<100;i++) sound.SetMusicContext(false,0,false);
            Check(music.volume==0 && menuMusic.volume>0 && menuMusic.loop && menuMusic.clip.channels==2,
                "returning to the menu restores its own stereo loop");
        }
        finally { sound.ResetRun(); sound.SetVolumes(master, track, sfx); sound.SetMuted(muted); }
    }
}
