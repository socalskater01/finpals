using UnityEngine;

// Audio singleton: sound effects + the ambient music loop (all synthesised by audio_gen.py;
// swap any slot for your own files). Every clip is null-checked. All volume goes through
// GameSettings (master volume + mute), live. It survives scene changes, so the music keeps
// playing from the title screen into the tank.
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("SFX clips (optional — leave empty until you have files)")]
    public AudioClip feedClip;       // pellet dropped
    public AudioClip eatClip;        // fish chomp
    public AudioClip scatterClip;    // startle / scatter
    public AudioClip fryBornClip;    // a little chime
    public AudioClip buttonClip;     // UI button tap
    public AudioClip algaeWipeClip;  // wiping the glass
    public AudioClip bubbleClip;     // tapping the water, bubbles
    public AudioClip sparkleClip;    // the golden fish
    public AudioClip giftClip;       // a gift chest opening
    public AudioClip coinsClip;      // shells / pearls pouring out
    public AudioClip whooshClip;     // the bubble-wipe scene change

    [Header("Ambient (optional looping bubble/water bed)")]
    public AudioClip ambientLoop;
    [Range(0f, 1f)] public float ambientMix = 0.5f;

    AudioSource sfx;
    AudioSource amb;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false;
        amb = gameObject.AddComponent<AudioSource>(); amb.playOnAwake = false; amb.loop = true;

        GameSettings.EnsureLoaded();
        ApplyVolume();
        GameSettings.OnChanged += ApplyVolume;

        if (ambientLoop != null) { amb.clip = ambientLoop; amb.Play(); }
    }

    void OnDestroy() { GameSettings.OnChanged -= ApplyVolume; }

    // Live volume/mute.
    public void ApplyVolume()
    {
        float v = GameSettings.Muted ? 0f : GameSettings.MasterVolume;
        if (sfx != null) sfx.volume = v;
        if (amb != null) amb.volume = v * ambientMix;
    }

    public void PlaySfx(AudioClip clip)
    {
        if (clip == null || sfx == null) return;
        sfx.PlayOneShot(clip);   // sfx.volume already reflects settings
    }

    // Named helpers used by the game events.
    public void PlayFeed()      => PlaySfx(feedClip);
    public void PlayEat()       => PlaySfx(eatClip);
    public void PlayScatter()   => PlaySfx(scatterClip);
    public void PlayFryBorn()   => PlaySfx(fryBornClip);
    public void PlayButton()    => PlaySfx(buttonClip);
    public void PlayAlgaeWipe() => PlaySfx(algaeWipeClip);
    public void PlayBubble()    => PlaySfx(bubbleClip);
    public void PlaySparkle()   => PlaySfx(sparkleClip);
    public void PlayGift()      => PlaySfx(giftClip);
    public void PlayCoins()     => PlaySfx(coinsClip);
    public void PlayWhoosh()    => PlaySfx(whooshClip);
}
