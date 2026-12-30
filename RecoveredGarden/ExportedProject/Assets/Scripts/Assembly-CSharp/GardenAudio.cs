using UnityEngine;

// Main.Awake owns this component. There is no second listener or persistent singleton.
[RequireComponent(typeof(AudioSource)), DisallowMultipleComponent]
public sealed class GardenAudio : MonoBehaviour
{
    private const string MusicKey = "Garden.Audio.Music";
    private const string EffectsKey = "Garden.Audio.Effects";
    private static GardenAudio instance;
    public static float Music { get; private set; } = 1;
    public static float Effects { get; private set; } = 1;
    private AudioSource music, effects, water;
    private float originalLevel;
    // The only level is reloaded on return to the title. Never retain scene objects here.
    private static AudioClip shutter, leaf, fit, prune, ambience;
    private float waterGain, waterTarget, nextWaterCheck, nextVoiceCheck;
    private bool waterRunning, hasAmbience;
    private bool entered;
    private float exitLevel = 1f;
    private book[] books;
    private FragmentCombineInteract[] repairs;
    private bool[] turning;
    private int[] pages;
    private bool opened, repairing, wired, nativeShutter;
    private VideoReadInteract bookFocus;
    private float lastBookPrompt, bookExpiry;
    private bool preparingBook, readingBook;
    private bool pendingBook;
    private float readyForMedia;
    private float lastCut = -10;
    private float nextWrapSound;
    private AudioSource AddSource(string label)
    {
        var child = new GameObject(label);
        child.transform.SetParent(transform, false);
        var audio = child.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 0f;
        audio.dopplerLevel = 0f;
        return audio;
    }

    private void Awake()
    {
        instance = this;
        music = GetComponent<AudioSource>();
        originalLevel = music.volume;
        Music = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1));
        Effects = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, 1));
        if (gameObject.scene.name != "level0")
        {
            music.volume = Music * originalLevel;
            return;
        }
        music.loop = true;
        originalLevel *= .64f;
        music.volume = Music * originalLevel;
        effects = AddSource("C0_G12_Foley");
        effects.volume = Effects;
        water = AddSource("C0_G12_Water");
        water.loop = true;
        water.volume = 0;
        // All five imports have Preload Audio Data enabled. Warm them once before input.
        if (!ambience) ambience = Resources.Load<AudioClip>("C0Audio/Water");
        if (!shutter) shutter = Resources.Load<AudioClip>("C0Audio/Shutter");
        if (!leaf) leaf = Resources.Load<AudioClip>("C0Audio/Leaf");
        if (!fit) fit = Resources.Load<AudioClip>("C0Audio/Fit");
        if (!prune) prune = Resources.Load<AudioClip>("C0Audio/Prune");
        water.clip = ambience;
        hasAmbience = ambience != null;
    }

    private void OnApplicationQuit()
    {
        shutter = leaf = fit = prune = ambience = null;
    }

    private void Start()
    {
        if (!effects) return;
        var lens = FindObjectOfType<PhotoSystem>(true);
        nativeShutter = lens && lens.shutterSound && lens.audioSource;
        repairs = FindObjectsOfType<FragmentCombineInteract>(true);
        for (int i = 0; i < repairs.Length; ++i)
            if (repairs[i].gameObject.scene != gameObject.scene || repairs[i].combineSound) repairs[i] = null;
        BindRepairs(Effects > 0f);
        books = FindObjectsOfType<book>(true);
        turning = new bool[books.Length];
        pages = new int[books.Length];
        wired = true;
    }

    private void OnEnable()
    {
        if (effects) PhotoSystem.OnPhotoTakenSuccess += Photo;
    }

    private void OnDisable()
    {
        PhotoSystem.OnPhotoTakenSuccess -= Photo;
        ClearBook();
        StopWater();
        if (effects) effects.Stop();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (water) Destroy(water.gameObject);
        if (effects) Destroy(effects.gameObject);
    }

    private void Play(AudioClip clip, float level)
    {
        if (clip && effects && isActiveAndEnabled && Effects > 0)
            effects.PlayOneShot(clip, level);
    }

    private void BindRepairs(bool audible)
    {
        // PlayClipAtPoint creates a transient object, even with a gain of zero.
        // Only bind our default, leaving authored and subsequently replaced clips alone.
        if (repairs == null) return;
        foreach (var piece in repairs)
        {
            if (!piece) continue;
            if (!piece.combineSound || piece.combineSound == fit) piece.combineSound = audible ? fit : null;
        }
    }
    private void Photo(string target) { if (!nativeShutter) Play(shutter, .78f); }

    // Optionally called by the gameplay group at the successful cut, never on a prompt.
    public static void Prune()
    {
        if (!instance || Time.unscaledTime - instance.lastCut < .16f) return;
        instance.lastCut = Time.unscaledTime;
        instance.Play(prune, .82f);
    }

    private void LateUpdate()
    {
        if (!wired) return;
        bool playing = GardenUiInput.Playing;
        // The initial title has no outgoing scene. Only fade during a return.
        if (!playing)
        {
            if (!ReferenceEquals(bookFocus, null)) ClearBook();
            if (entered && exitLevel > 0f)
            {
                exitLevel = Mathf.MoveTowards(exitLevel, 0f, Mathf.Min(Time.unscaledDeltaTime, .04f) * 12.5f);
                music.volume = Music * originalLevel * exitLevel;
                effects.volume = Effects * exitLevel;
                if (waterRunning && water) water.volume = waterGain * exitLevel;
                if (exitLevel == 0f) StopWater();
            }
            opened = repairing = false;
            return;
        }
        // A resumed visit may already be standing at the reading desk. Keep the
        // first decoder warmup away from scene activation and restored UI work.
        if (!entered) readyForMedia = Time.unscaledTime + .18f;
        entered = true;
        if (exitLevel < 1f)
        {
            exitLevel = 1f;
            music.volume = Music * originalLevel;
            effects.volume = Effects;
            if (waterRunning && water) water.volume = waterGain;
        }
        // Focus is already computed by Move3D. Do not search the scene or scan for distance.
        var hint = Move3D.Active?.CurrentAction as VideoReadInteract;
        if (!ReferenceEquals(hint, null) || !ReferenceEquals(bookFocus, null)) UpdateBook(hint);
        bool nowOpen = AlbumManager.Instance && AlbumManager.Instance.IsOpen;
        if (nowOpen && !opened) Play(leaf, .7f);
        opened = nowOpen;
        bool active = AlembicPhotoEventListener.IsRepairing;
        if (repairing && !active) Play(fit, .85f);
        repairing = active;
        for (int i=0; i<books.Length; ++i)
        {
            var page = books[i];
            if (!page || !page.isActiveAndEnabled) { turning[i] = false; pages[i] = 0; continue; }
            if (!turning[i] && (page.IsTurning || pages[i] != page.Page))
            {
                // Animated turns always sound. The instant last/first jump can
                // repeat on every key press, so group just those paper tails.
                if (page.IsTurning || Time.unscaledTime >= nextWrapSound)
                {
                    Play(leaf, .78f);
                    nextWrapSound = Time.unscaledTime + .24f;
                }
            }
            pages[i] = page.Page;
            turning[i] = page.IsTurning;
        }
        if (hasAmbience && Effects > 0f) UpdateWater();
    }

    private void UpdateBook(VideoReadInteract hint)
    {
        float now = Time.unscaledTime;
        if (!bookFocus)
        {
            if (!ReferenceEquals(bookFocus, null)) ClearBook();
            if (!hint || !hint.isActiveAndEnabled || !GardenUiInput.WorldVisible) return;
            bookFocus = hint;
            lastBookPrompt = now;
            pendingBook = true;
        }
        if (GardenUiInput.OwnedBy(bookFocus))
        {
            // The existing interaction now owns Play, Stop, skip and timeout.
            preparingBook = pendingBook = false;
            readingBook = true;
            return;
        }
        if (readingBook)
        {
            ReleaseBook();
            lastBookPrompt = now;
        }
        if (hint == bookFocus && hint.isActiveAndEnabled && GardenUiInput.WorldVisible)
        {
            lastBookPrompt = now;
            if (pendingBook && now >= readyForMedia)
            {
                var player = hint.videoPlayer;
                if (!player || !player.isActiveAndEnabled || !player.clip || player.isPlaying || player.isPrepared) return;
                pendingBook = false;
                bookExpiry = now + 12f;
                preparingBook = true;
                player.audioOutputMode = UnityEngine.Video.VideoAudioOutputMode.None;
                player.Prepare();
            }
        }
        // Ignore one-frame focus changes. A stationary prompt never restarts a decoder.
        if (now - lastBookPrompt > .45f || !bookFocus.isActiveAndEnabled) ClearBook();
        else if (preparingBook && now >= bookExpiry) ReleaseBook();
    }

    private void ReleaseBook()
    {
        var player = bookFocus.videoPlayer;
        if (player && !player.isPlaying)
        {
            if (preparingBook) player.Stop();
            var target = player.targetTexture;
            if (target && !player.isPrepared && target.IsCreated()) target.Release();
        }
        preparingBook = readingBook = false;
    }

    private void ClearBook()
    {
        if ((preparingBook || readingBook) && bookFocus && !GardenUiInput.OwnedBy(bookFocus)) ReleaseBook();
        bookFocus = null;
        pendingBook = preparingBook = readingBook = false;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && preparingBook && !GardenUiInput.OwnedBy(bookFocus)) ClearBook();
    }

    private void StopWater()
    {
        if (water)
        {
            if (waterRunning) water.Stop();
            if (waterGain > 0f) water.volume = 0f;
        }
        waterRunning = false;
        waterGain = waterTarget = nextWaterCheck = nextVoiceCheck = 0f;
    }

    private void UpdateWater()
    {
        // Only the envelope needs frame-rate updates. Distance and modal UI can be
        // sampled at 20 Hz. Avoid crossing the native audio boundary at steady gain.
        float now = Time.unscaledTime;
        if (now >= nextWaterCheck)
        {
            nextWaterCheck = now + .05f;
            waterTarget = 0f;
            var player = Move3D.Active;
            if (player)
            {
                float z = player.transform.position.z;
                float near = Mathf.Clamp01(Mathf.Min((-z - 10f)/12f, (z + 68f)/14f));
                // Suppress repeated decoder starts near the inaudible edge. The 1%
                // threshold is 12–14 cm, with a lower exit threshold to avoid chatter.
                if (near > (waterRunning ? .003f : .01f))
                {
                    var clock = TimeManager.Instance;
                    bool lush = clock && clock.CurrentState == TimeManager.TimeState.Prosperity;
                    waterTarget = near * Effects * (lush ? .52f : .28f) * (GardenUiInput.WorldVisible ? 1f : .45f);
                }
            }
        }
        if (waterTarget <= 0f && !waterRunning) return;
        // Reacquire a lost voice after suspension, without issuing Play every frame.
        if (waterTarget > 0f && now >= nextVoiceCheck)
        {
            nextVoiceCheck = now + .5f;
            if (!water) { hasAmbience = false; return; }
            if (!AudioListener.pause && (!waterRunning || !water.isPlaying))
            {
                if (waterGain > 0f) water.volume = waterGain = 0f;
                water.Play();
                waterRunning = true;
            }
        }
        if (!waterRunning) return;
        if (waterGain == waterTarget)
        {
            if (waterGain == 0f) StopWater();
            return;
        }
        if (!water) { waterRunning = hasAmbience = false; return; }
        // A long frame during a load must not jump straight to full ambience.
        float step = Mathf.Min(Time.unscaledDeltaTime, .05f) * .45f;
        waterGain = Mathf.MoveTowards(waterGain, waterTarget, step);
        water.volume = waterGain;
        if (waterGain == 0f) StopWater();
    }

    public static void SetMusic(float value)
    {
        Music = Mathf.Clamp01(value);
        if (instance && instance.music) instance.music.volume = Music * instance.originalLevel * instance.exitLevel;
        PlayerPrefs.SetFloat(MusicKey, Music);
    }

    public static void SetEffects(float value)
    {
        bool audible = Effects > 0f;
        Effects = Mathf.Clamp01(value);
        if (instance && instance.effects)
        {
            instance.effects.volume = Effects * instance.exitLevel;
            if (audible != (Effects > 0f)) instance.BindRepairs(Effects > 0f);
            instance.nextWaterCheck = 0f;
            if (Effects <= 0f)
            {
                // A quick unmute must not replay the tail of a previous interaction.
                instance.effects.Stop();
                instance.StopWater();
            }
        }
        PlayerPrefs.SetFloat(EffectsKey, Effects);
    }
}
