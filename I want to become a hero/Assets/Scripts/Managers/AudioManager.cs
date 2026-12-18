using System.Collections;
using Sirenix.OdinInspector;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// 소리 담당 (씬이 바뀌어도 유지)
//   BGM : PlayBgm(clip) → 같은 곡이 나오는 중이면 이어서, 다른 곡이면 크로스페이드, null이면 페이드 아웃
//   효과음: PlaySfx(clip)
// 씬에 따로 넣지 않아도 SceneBgm이 Ensure()로 만들어 준다
public class AudioManager : PersistentSingleton<AudioManager>
{
    [Title("볼륨")]
    [SerializeField, Range(0f, 1f)] float bgmVolume = 0.3f;
    [SerializeField, Range(0f, 1f)] float sfxVolume = 1f;
    [SerializeField, Min(0.01f)] float fadeTime = 1f;   // 곡이 바뀔 때 크로스페이드 시간

    [Title("대사 중 BGM 로우패스필터")]
    [SerializeField, Range(200f, 5000f)] float muffledCutoff = 600f;   // 낮을수록 먹먹함 (말풍선이 떠 있는 동안)
    [SerializeField, Min(0.01f)] float muffleFade = 0.3f;              // 먹먹해지고 풀리는 시간
    [SerializeField, Min(0f)] float releaseDelay = 0.8f;   // 말풍선이 닫힌 뒤 이 시간 동안 새 대사가 없으면 원래대로
    [SerializeField, Range(0f, 1f)] float duckVolume = 0.5f;   // 대사 중 BGM 볼륨 배율 (낮을수록 작아짐)
    readonly float[] bgmBase = new float[2];                   // 크로스페이드가 정한 기준 볼륨
    float bgmDuck = 1f;                                        // 지금 적용 중인 배율
    readonly HashSet<object> muffleOwners = new HashSet<object>();   // 먹먹하게 해 달라고 한 곳들 (하나라도 있으면 유지)
    static readonly object DefaultMuffleOwner = new object();         // owner를 안 넘긴 호출 (말풍선)
    AudioLowPassFilter bgmLpf;
    Coroutine muffling;

    readonly AudioSource[] bgm = new AudioSource[2];    // 두 개를 번갈아 써서 크로스페이드
    AudioSource sfx;
    int cur;                 // 지금 나오는 쪽
    AudioClip curClip;
    Coroutine fading;

    // ----- 효과음 -----
    [Title("효과음")]
    [SerializeField, Range(0f, 1f)] float sfxHeadroom = 0.8f;   // 전체 여유 볼륨 (소리가 겹쳐도 깨지지 않게)
    [SerializeField, Min(2)] int voiceCount = 12;               // 동시에 낼 수 있는 효과음 수
    [SerializeField, Min(0f)] float crowdPenalty = 0.12f;       // 이미 나는 소리 1개당 새 소리 볼륨 감소 비율
    [SerializeField, Min(0.1f)] float gemResetTime = 0.6f;      // 젬이 이만큼 안 들어오면 음계가 처음으로

    static readonly int[] gemScale = { 0, 2, 4, 5, 7, 9, 11, 12 };   // 도레미파솔라시도 (반음 수)

    SfxLibrary lib;
    AudioSource[] voices;
    Sfx[] voiceSfx;
    float[] voiceStart;
    float[] lastPlay;
    int[] lastClip;
    int gemStep;
    float lastGem;
    readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    // 버튼마다 다른 클릭음을 쓰고 싶을 때 등록 (등록 안 한 버튼은 Sfx.Click)
    readonly Dictionary<UnityEngine.UI.Button, Sfx> buttonSfx = new Dictionary<UnityEngine.UI.Button, Sfx>();
    public static void SetButtonSfx(UnityEngine.UI.Button b, Sfx id) => Ensure().buttonSfx[b] = id;

    // 없으면 만들어서 돌려준다
    public static AudioManager Ensure()
    {
        if (!HasInstance) new GameObject("AudioManager").AddComponent<AudioManager>();
        return Instance;
    }

    protected override void Awake()
    {
        base.Awake();
        if (Instance != this) return;   // 중복이라 지워지는 쪽

        // BGM만 따로 자식 오브젝트에 둔다 (로우패스 필터가 효과음까지 먹먹하게 만들지 않게)
        GameObject bgmObj = new GameObject("Bgm");
        bgmObj.transform.SetParent(transform, false);
        for (int i = 0; i < bgm.Length; i++)
        {
            bgm[i] = bgmObj.AddComponent<AudioSource>();
            bgm[i].playOnAwake = false;
            bgm[i].loop = true;
            bgm[i].volume = 0f;
        }
        bgmLpf = bgmObj.AddComponent<AudioLowPassFilter>();   // 소스들보다 나중에 붙여야 필터가 적용됨
        bgmLpf.cutoffFrequency = 22000f;
        bgmLpf.enabled = false;   // 평소엔 꺼 둠 (CPU 절약)
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;

        lib = Resources.Load<SfxLibrary>("SfxLibrary");
        if (lib == null) Debug.LogWarning("[AudioManager] Resources/SfxLibrary 에셋이 없습니다 (메뉴 Tools > 효과음 > 라이브러리 만들기 + 불러오기)");

        int n = Mathf.Max(2, voiceCount);
        voices = new AudioSource[n];
        voiceSfx = new Sfx[n];
        voiceStart = new float[n];
        for (int i = 0; i < n; i++)
        {
            voices[i] = gameObject.AddComponent<AudioSource>();
            voices[i].playOnAwake = false;
            voices[i].loop = false;
        }

        int kinds = System.Enum.GetValues(typeof(Sfx)).Length;
        lastPlay = new float[kinds];
        lastClip = new int[kinds];
        for (int i = 0; i < kinds; i++) { lastPlay[i] = -99f; lastClip[i] = -1; }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        AudioManager.SetBgmMuffled(false);
    }

    // clip이 null이면 BGM을 끈다
    public void PlayBgm(AudioClip clip)
    {
        if (clip == curClip && (clip == null || bgm[cur].isPlaying)) return;   // 이미 그 곡 → 이어서
        curClip = clip;
        if (fading != null) StopCoroutine(fading);
        fading = StartCoroutine(Crossfade(clip));
    }

    public void StopBgm() => PlayBgm(null);

    // 기준 볼륨 × 대사 중 배율을 적용 (볼륨이 바뀌는 코루틴에서만 부름)
    void ApplyBgmVolume()
    {
        for (int i = 0; i < bgm.Length; i++)
            bgm[i].volume = bgmBase[i] * bgmDuck;
    }

    public static void SetBgmMuffled(bool on, object owner = null)
    {
        if (HasInstance) Instance.Muffle(on, owner ?? DefaultMuffleOwner);
    }

    void Muffle(bool on, object owner)
    {
        if (on) muffleOwners.Add(owner);
        else muffleOwners.Remove(owner);

        if (muffling != null) StopCoroutine(muffling);
        bool delayed = !on && ReferenceEquals(owner, DefaultMuffleOwner);   // 말풍선만 늦게 풀고, UI 패널은 바로 풀기
        muffling = StartCoroutine(MuffleRoutine(muffleOwners.Count > 0 ? muffledCutoff : 22000f, delayed));   // 한 곳이라도 남아 있으면 계속 먹먹
    }

    IEnumerator MuffleRoutine(float target, bool delayed)
    {
        bool on = target < 22000f;
        float duckTarget = on ? duckVolume : 1f;
        if (!on && delayed) yield return new WaitForSecondsRealtime(releaseDelay);   // 새 말풍선이 뜨면 이 코루틴이 취소됨

        bgmLpf.enabled = true;
        float from = bgmLpf.cutoffFrequency;
        float duckFrom = bgmDuck;
        for (float t = 0f; t < muffleFade; t += Time.unscaledDeltaTime)
        {
            float k = t / muffleFade;
            bgmLpf.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(from), Mathf.Log(target), k));
            bgmDuck = Mathf.Lerp(duckFrom, duckTarget, k);
            ApplyBgmVolume();
            yield return null;
        }
        bgmLpf.cutoffFrequency = target;
        bgmDuck = duckTarget;
        ApplyBgmVolume();
        if (!on) bgmLpf.enabled = false;
        muffling = null;
    }

    IEnumerator Crossfade(AudioClip clip)
    {
        int fi = cur;
        cur = 1 - cur;
        int ti = cur;
        AudioSource to = bgm[ti];

        if (clip != null)
        {
            to.clip = clip;
            bgmBase[ti] = 0f;
            to.volume = 0f;
            to.Play();
        }

        float fromStart = bgmBase[fi];
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            float k = t / fadeTime;
            bgmBase[fi] = Mathf.Lerp(fromStart, 0f, k);
            if (clip != null) bgmBase[ti] = Mathf.Lerp(0f, bgmVolume, k);
            ApplyBgmVolume();
            yield return null;
        }

        bgm[fi].Stop();
        bgmBase[fi] = 0f;
        if (clip != null) bgmBase[ti] = bgmVolume;
        ApplyBgmVolume();
        fading = null;
    }

    // 효과음 한 번 재생 (volume은 곡마다 크기가 다를 때 보정용)
    public void PlaySfx(AudioClip clip, float volume = 1f)
    {
        if (clip == null) return;
        sfx.PlayOneShot(clip, volume * sfxVolume);
    }

    // ===== 효과음 =====

    // 어디서든: AudioManager.Play(Sfx.Hit);
    public static void Play(Sfx id, float volume = 1f, float pitch = 0f)
        => Ensure().PlayVoice(id, volume, pitch);

    // 경험치 젬 소리: 먹을 때마다 한 음씩 올라가고, 높은 도에서 멈춘다
    public static void PlayGem() => Ensure().PlayGemStep();

    // 그 종류의 소리를 서서히 줄여서 끔 (엘리베이터 이동음처럼 길게 나는 소리용)
    public static void Stop(Sfx id, float fade = 0.15f)
    {
        if (HasInstance) Instance.StopVoices(id, fade);
    }

    void StopVoices(Sfx id, float fade)
    {
        for (int i = 0; i < voices.Length; i++)
            if (voices[i].isPlaying && voiceSfx[i] == id) StartCoroutine(FadeOutVoice(voices[i], fade));
    }

    IEnumerator FadeOutVoice(AudioSource src, float fade)
    {
        AudioClip clip = src.clip;
        float from = src.volume;
        for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
        {
            if (!src.isPlaying || src.clip != clip) yield break;   // 그 사이 다른 소리가 이 채널을 쓰면 건드리지 않음
            src.volume = Mathf.Lerp(from, 0f, t / fade);
            yield return null;
        }
        if (src.clip == clip) src.Stop();
    }

    void PlayGemStep()
    {
        float now = Time.unscaledTime;
        if (now - lastGem > gemResetTime) gemStep = 0;   // 잠깐 쉬었으면 처음 음부터
        lastGem = now;

        int semitones = gemScale[Mathf.Min(gemStep, gemScale.Length - 1)];
        gemStep++;
        PlayVoice(Sfx.GemCollect, 1f, Mathf.Pow(2f, semitones / 12f));
    }

    void PlayVoice(Sfx id, float volume, float pitch)
    {
        if (lib == null) return;
        SfxLibrary.Entry e = lib.Get(id);
        if (e == null || e.clips == null || e.clips.Length == 0) return;

        int k = (int)id;
        float now = Time.unscaledTime;
        if (now - lastPlay[k] < e.cooldown) return;   // 너무 붙어서 나는 같은 소리는 건너뜀

        AudioClip clip = PickClip(e, k);
        if (clip == null) return;
        lastPlay[k] = now;

        // 지금 나는 소리 살펴보기
        int active = 0, same = 0, oldestSame = -1, oldestAny = -1, free = -1;
        for (int i = 0; i < voices.Length; i++)
        {
            if (!voices[i].isPlaying) { if (free < 0) free = i; continue; }
            active++;
            if (oldestAny < 0 || voiceStart[i] < voiceStart[oldestAny]) oldestAny = i;
            if (voiceSfx[i] == id)
            {
                same++;
                if (oldestSame < 0 || voiceStart[i] < voiceStart[oldestSame]) oldestSame = i;
            }
        }

        // 같은 소리가 꽉 찼으면 가장 오래된 같은 소리를 대체, 아니면 빈 채널, 그것도 없으면 가장 오래된 소리를 대체
        int v = same >= e.maxVoices ? oldestSame : (free >= 0 ? free : oldestAny);
        AudioSource src = voices[v];
        src.Stop();
        src.clip = clip;
        src.pitch = pitch > 0f ? pitch : 1f + Random.Range(-e.pitchRandom, e.pitchRandom);
        src.volume = Mathf.Clamp01(e.volume * volume * sfxVolume * sfxHeadroom / (1f + crowdPenalty * active));
        src.Play();
        voiceSfx[v] = id;
        voiceStart[v] = now;
    }

    // 여러 개면 무작위 (방금 나온 소리는 제외)
    AudioClip PickClip(SfxLibrary.Entry e, int k)
    {
        int n = e.clips.Length, i;
        if (e.fixedClip >= 0) i = Mathf.Min(e.fixedClip, n - 1);   // 비교용으로 고정
        else if (n == 1) i = 0;
        else
        {
            i = Random.Range(0, n - 1);
            if (lastClip[k] >= 0 && i >= lastClip[k]) i++;
        }
        lastClip[k] = i;
        return e.clips[i];
    }

    // UI 버튼 클릭음: 포인터를 누른 자리의 맨 위 UI가 (활성) 버튼이면 click
    // 새 Input System 방식이라 버튼마다 코드를 붙일 필요가 없다
    void Update()
    {
        if (Pointer.current == null || !Pointer.current.press.wasPressedThisFrame) return;
        EventSystem es = EventSystem.current;
        if (es == null) return;

        var data = new PointerEventData(es) { position = Pointer.current.position.ReadValue() };
        uiHits.Clear();
        es.RaycastAll(data, uiHits);
        if (uiHits.Count == 0) return;

        UnityEngine.UI.Button b = uiHits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>();
        if (b != null && b.IsInteractable())
            Play(buttonSfx.TryGetValue(b, out Sfx custom) ? custom : Sfx.Click);
    }
}
