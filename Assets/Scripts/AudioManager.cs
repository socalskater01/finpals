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

    // A soft plucked note (the toys: clam drums, tide harp), `semitones` above middle-ish C.
    // Synthesised once; a few voices so notes can ring together (a chord).
    static AudioClip pluck;
    AudioSource[] notes;
    int nextNote;
    public void PlayNote(int semitones)
    {
        if (sfx == null) return;
        if (pluck == null)
        {
            int rate = 44100, n = rate * 7 / 10;
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, f = 261.63f;
                float env = Mathf.Exp(-t * 5.5f) * Mathf.Min(1f, t * 400f);
                d[i] = env * 0.32f * (Mathf.Sin(2f * Mathf.PI * f * t) + 0.35f * Mathf.Sin(4f * Mathf.PI * f * t) + 0.12f * Mathf.Sin(6f * Mathf.PI * f * t));
            }
            pluck = AudioClip.Create("pluck", n, 1, rate, false);
            pluck.SetData(d, 0);
        }
        if (notes == null)
        {
            notes = new AudioSource[4];
            for (int i = 0; i < notes.Length; i++) { notes[i] = gameObject.AddComponent<AudioSource>(); notes[i].playOnAwake = false; }
        }
        var src = notes[nextNote]; nextNote = (nextNote + 1) % notes.Length;
        src.volume = sfx.volume * 0.8f;
        src.pitch = Mathf.Pow(2f, semitones / 12f);
        src.PlayOneShot(pluck);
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
