using UnityEngine;
using Sirenix.OdinInspector;
using Redcode.Pools;

public class BoardView : MonoBehaviour
{
    [Title("레이아웃")]
    int width = 3;
    int height = 3;
    float cardAspect = 200f / 280f; // 카드 가로,세로 비율
    Vector2 cardSize;
    Vector2 space = new Vector2(20f, 20f);

    Vector2[] slotPos;
    Card[] cards;

    private void Start()
    {
        BuildBoard();
    }

    void BuildBoard()
    {
        PoolManager poolM = PoolManager.Instance;

        int count = width * height;
        slotPos = new Vector2[count];
        cards = new Card[count];

        float totalW = width * cardSize.x + (width - 1) * space.x;
        float totalH = height * cardSize.y + (height - 1) * space.y;

        for (int i = 0; i < count; i++)
        {
            Card card = poolM.GetFromPool<Card>("카드");

            RectTransform rt = (RectTransform)card.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);

            card.Setup(i, i.ToString());
            cards[i] = card;
        }

        Layout();
    }

    void Layout()
    {
        RectTransform boardArea = (RectTransform)this.transform;
        Rect area = boardArea.rect;

        if (area.width <= 0f || area.height <= 0f) return;

        // 영역 안에 들어갈 수 있는 카드의 최대 크기 (가로 기준, 세로 기준)
        float maxW = (area.width - space.x * (width - 1)) / width;
        float maxH = (area.height - space.y * (height - 1)) / height;

        // 카드 비율을 유지하면서 더 빠듯한 쪽에 맞춘다
        float cardW = Mathf.Min(maxW, maxH * cardAspect);
        float cardH = cardW / cardAspect;
        cardSize = new Vector2(cardW, cardH);

        float totalW = width * cardW + (width - 1) * space.x;
        float totalH = height * cardH + (height - 1) * space.y;

        for (int i = 0; i < cards.Length; i++)
        {
            int x = i % width;
            int y = i / width;   // 0이 맨 윗줄

            float px = -totalW / 2f + cardW / 2f + x * (cardW + space.x);
            float py = totalH / 2f - cardH / 2f - y * (cardH + space.y);
            slotPos[i] = new Vector2(px, py);

            RectTransform rt = (RectTransform)cards[i].transform;
            rt.sizeDelta = cardSize;
            rt.anchoredPosition = slotPos[i];   // 카드 이동 구현 후에는 카드가 있는 칸 기준으로 바꿀 것
        }
    }
}
