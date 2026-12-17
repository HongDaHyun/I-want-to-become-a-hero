using System.Collections;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 씬 전환
//   씬 이동: 지금 화면을 사진으로 찍어 덮어 두고 → 그 뒤에서 다음 씬을 불러온 뒤 → 사진이 종이처럼 넘어가며 다음 씬이 드러남
//   게임을 켤 때: 찍을 이전 화면이 없으므로 어두운 덮개로 시작해서 첫 씬이 준비되면 페이드로 걷힘
//                 (인트로를 건너뛰고 바로 InGame으로 가도 인트로가 한 프레임도 보이지 않음)
// 사용: SceneFader.Load("InGame");  (SceneManager.LoadScene 대신)
// 구성: 이 오브젝트 = Canvas(Overlay, Sort Order 높게) + CanvasGroup(터치 막기용)
//       자식 Cover (Image, 어두운 색) / 자식 Page (RawImage, UI_PageCurl 머티리얼)
public class SceneFader : PersistentSingleton<SceneFader>
{
    [Title("연결")]
    [SerializeField, Required] CanvasGroup group;     // 전환 중 화면 터치 막기 (Alpha는 항상 1)
    [SerializeField, Required] Image cover;           // 게임 켤 때 덮개
    [SerializeField, Required] RawImage page;         // 넘어가는 종이 (이전 화면 사진)
    [SerializeField, Required] Material curlMaterial; // UI_PageCurl 셰이더 머티리얼

    [Title("시간")]
    [SerializeField] float startFade = 0.4f;          // 게임 켤 때 덮개가 걷히는 시간
    [SerializeField] float curlTime = 0.7f;           // 종이가 넘어가는 시간

    Material curl;   // 머티리얼 복사본 (에셋 원본 값이 바뀌지 않게)
    bool busy;

    protected override void Awake()
    {
        base.Awake();
        if (Instance != this) return;   // 중복이라 지워지는 중

        curl = new Material(curlMaterial);
        page.material = curl;
        page.gameObject.SetActive(false);

        cover.gameObject.SetActive(true);   // 켤 때는 덮인 채로
        cover.color = new Color(cover.color.r, cover.color.g, cover.color.b, 1f);
        group.blocksRaycasts = true;
    }

    // 첫 씬: 그 씬의 Start들이 먼저 돌고(인트로 건너뛰기 등) 그다음 프레임에 걷어 냄
    IEnumerator Start()
    {
        yield return null;
        if (busy) yield break;   // 바로 다른 씬으로 가는 중이면 그쪽에서 걷음

        yield return cover.DOFade(0f, startFade).SetUpdate(true).WaitForCompletion();
        cover.gameObject.SetActive(false);
        group.blocksRaycasts = false;
    }

    // 씬 이동 (SceneFader가 없으면 그냥 이동)
    public static void Load(string scene)
    {
        if (HasInstance) Instance.StartCoroutine(Instance.LoadRoutine(scene));
        else
        {
            DOTween.KillAll();
            SceneManager.LoadScene(scene);
        }
    }

    IEnumerator LoadRoutine(string scene)
    {
        if (busy) yield break;
        busy = true;
        group.blocksRaycasts = true;

        // 1. 지금 화면을 사진으로 찍어 덮는다 (게임을 켤 때처럼 덮개가 덮여 있으면 그대로 둠)
        bool covered = cover.gameObject.activeSelf;
        Texture2D shot = null;
        if (!covered)
        {
            yield return new WaitForEndOfFrame();
            shot = ScreenCapture.CaptureScreenshotAsTexture();
            page.texture = shot;
            curl.SetFloat("_Progress", 0f);
            curl.SetFloat("_Aspect", (float)Screen.width / Screen.height);
            page.gameObject.SetActive(true);
        }

        // 2. 사진(또는 덮개) 뒤에서 다음 씬을 불러옴
        DOTween.KillAll();   // 이전 씬 연출 정리
        AsyncOperation op = SceneManager.LoadSceneAsync(scene);
        while (!op.isDone) yield return null;
        yield return null;   // 새 씬의 Start(판 배치 등)가 한 번 돈 뒤

        // 3. 걷기: 사진이면 종이 넘김, 덮개면 페이드
        if (covered)
        {
            yield return cover.DOFade(0f, startFade).SetUpdate(true).WaitForCompletion();
            cover.gameObject.SetActive(false);
        }
        else
        {
            AudioManager.Play(Sfx.Paper);
            yield return DOTween.To(() => curl.GetFloat("_Progress"), v => curl.SetFloat("_Progress", v), 1f, curlTime)
                                .SetEase(Ease.InOutSine).SetUpdate(true).WaitForCompletion();
            page.gameObject.SetActive(false);
            page.texture = null;
            Destroy(shot);   // 사진 메모리 정리
        }

        group.blocksRaycasts = false;
        busy = false;
    }
}
