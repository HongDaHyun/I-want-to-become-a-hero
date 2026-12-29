using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 데모 종료 패널: 파쇄기를 쓰러뜨리면 "여기까지가 데모" 안내 + 설문 링크 + 스펙업 하러 가기
// 루트(이 스크립트가 붙은 오브젝트)는 꺼 두면 된다. Play가 켜 준다
public class DemoEndPanel : MonoBehaviour
{
    [SerializeField] CanvasGroup group;      // 패널 전체 (페이드 + 입력 막기)
    [SerializeField] RectTransform panel;    // 가운데 카드 (살짝 커지며 등장)
    [SerializeField] TMP_Text bodyTxt;
    [SerializeField] Button surveyButton;    // 설문 참여하기 → 구글 폼 열기
    [SerializeField] Button specUpButton;    // 스펙업 하러 가기 → 퍽트리 씬
    [SerializeField] float fadeTime = 0.4f;

    [SerializeField] string formUrl = "";                    // 구글 폼 링크 (공유 → 링크 복사)
    [SerializeField] string perkTreeScene = "PerkTree";      // GameOverCutscene과 같은 씬 이름
    [SerializeField, TextArea(4, 10)]
    string body = "파쇄기를 쓰러뜨렸어요!\n데모는 여기까지예요.\n\n플레이해 주셔서 감사합니다.\n<color=blue>1분</color>만 <color=red>의견</color>을 남겨 주시면\n큰 힘이 돼요!";

    bool leaving;

    public IEnumerator Play()
    {
        gameObject.SetActive(true);
        bodyTxt.text = body;

        group.alpha = 0f;
        group.interactable = false;      // 다 나타나기 전에는 누를 수 없음
        group.blocksRaycasts = true;     // 뒤의 카드는 계속 못 누르게
        panel.localScale = Vector3.one * 0.9f;

        surveyButton.onClick.RemoveAllListeners();
        surveyButton.onClick.AddListener(OpenSurvey);
        specUpButton.onClick.RemoveAllListeners();
        specUpButton.onClick.AddListener(GoSpecUp);

        Sequence s = DOTween.Sequence().SetLink(gameObject);
        s.Join(group.DOFade(1f, fadeTime));
        s.Join(panel.DOScale(1f, fadeTime).SetEase(Ease.OutBack));
        yield return s.WaitForCompletion();

        group.interactable = true;
    }

    void OpenSurvey()
    {
        if (string.IsNullOrEmpty(formUrl)) { Debug.LogWarning("[DemoEndPanel] formUrl이 비어 있습니다."); return; }
        Application.OpenURL(formUrl);   // WebGL은 새 탭으로 열림 (버튼 클릭 안에서 불러야 모바일에서 안 막힘)
    }

    void GoSpecUp()
    {
        if (leaving) return;   // 연타 방지
        leaving = true;
        SceneFader.Load(perkTreeScene);
    }
}