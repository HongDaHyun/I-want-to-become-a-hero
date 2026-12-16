using System.Collections;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;

// 말풍선이 대사를 진행하는 동안 알려 주는 신호 (TensionAudio가 받는다)
public interface ISayEvents
{
    void OnSayStart(int total);                  // 첫 대사가 나오기 직전
    void OnAdvance(int number, int total);       // 탭해서 다음 대사가 나온 순간 (number: 지금 대사 번호, 1부터)
    IEnumerator OnSayEnd();                      // 마지막 대사를 탭한 뒤, 말풍선을 닫기 전에
}

// 인사담당 시험 결과 대화의 긴장감 소리
//   시작: 드론 루프를 작은 볼륨으로
//   대사를 넘길 때마다: 박동 한 번 (1, 2 번갈아) + 드론 볼륨 한 단계 업 (DOFade)
//   마지막 탭: rise 재생 → 끝나면 드론 끄고 → 결과 연출
public class TensionAudio : MonoBehaviour, ISayEvents
{
    [Title("소리 파일")]
    [SerializeField, Required] AudioClip droneLoop;
    [SerializeField, Required] AudioClip[] heartbeatLoops;   // 박동 루프, 느린 것부터 (58 → 72 → 86 → 100 → 114 → 128bpm). 드론 볼륨 단계와 같은 순서
    [SerializeField, Required] AudioClip rise;

    [Title("드론 볼륨 단계")]
    [SerializeField] float[] levels = { 0.18f, 0.28f, 0.4f, 0.52f, 0.66f, 0.8f };
    [SerializeField, Min(0.01f)] float fadeTime = 0.3f;

    [Title("그 밖의 볼륨")]
    [SerializeField, Range(0f, 1f)] float heartbeatVolume = 0.8f;
    [SerializeField, Range(0f, 1f)] float riseVolume = 0.9f;

    AudioSource drone, heart, riser;   // 박동은 AudioSource 하나로 돌려쓴다 (빨리 넘겨도 겹쳐 쌓이지 않음)
    int heartLevel = -1;               // 지금 돌고 있는 박동 루프 번호
    int level;                         // 지금 드론 단계

    void Awake()
    {
        drone = Make(true);
        drone.clip = droneLoop;
        heart = Make(true);   // 박동도 루프
        riser = Make(false);
        riser.clip = rise;
    }

    AudioSource Make(bool loop)
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.spatialBlend = 0f;   // 2D 소리
        return s;
    }

    // 박동 루프 바꾸기 (같은 AudioSource 하나를 돌려쓴다)
    void PlayHeart(int lv)
    {
        if (heartbeatLoops == null || heartbeatLoops.Length == 0) return;

        int i = Mathf.Min(lv, heartbeatLoops.Length - 1);
        if (i == heartLevel && heart.isPlaying) return;   // 같은 속도면 끊지 않고 이어서

        heartLevel = i;
        heart.Stop();
        heart.clip = heartbeatLoops[i];
        heart.volume = heartbeatVolume;
        heart.Play();   // 새 루프는 첫 박동부터 → 클릭하는 순간 쿵 하고 속도가 바뀜
    }

    public void OnSayStart(int total)
    {
        AudioManager.Ensure().StopBgm();   // 긴장감이 시작되면 BGM은 서서히 꺼짐
        level = 0;
        heartLevel = -1;
        drone.DOKill();
        drone.volume = 0f;
        drone.Play();
        drone.DOFade(levels[0], fadeTime).SetLink(gameObject);
        PlayHeart(0);   // 가장 느린 박동부터
    }

    public void OnAdvance(int number, int total)
    {
        // 드론 볼륨 단계: ceil(번호 / 전체 × 단계 수) - 1  (정수 계산)
        int lv = (number * levels.Length + total - 1) / total - 1;
        level = Mathf.Max(level, Mathf.Clamp(lv, 0, levels.Length - 1));   // 내려가지는 않음

        drone.DOKill();
        drone.DOFade(levels[level], fadeTime).SetLink(gameObject);
        PlayHeart(level);   // 드론과 같은 단계의 박동 루프로
    }

    public IEnumerator OnSayEnd()
    {
        if (rise != null)
        {
            riser.volume = riseVolume;
            riser.Play();
            yield return new WaitForSeconds(rise.length);   // 2.5초 (그동안 박동은 가장 빠른 채로 이어짐)
        }
        drone.DOKill();
        drone.Stop();
        heart.Stop();
    }
}