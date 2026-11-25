using UnityEngine;

public class Card_Player : Card
{
    public override CardType Type => CardType.Player;

    protected override void SetName(string job)
    {
        nameTxt.text = $"{job} ฟ๋ป็";
    }
}

