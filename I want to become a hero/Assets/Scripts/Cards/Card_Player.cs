using UnityEngine;

public class Card_Player : Card
{
    public override CardType Type => CardType.Player;

    // TODO: 무기 카드(Equipment)를 만들면 장착/해제에서 바꿔주기
    public bool HasWeapon { get; private set; }

    protected override void OnReset() => HasWeapon = false;

    protected override void SetName(string job)
    {
        nameTxt.text = $"{job} 용사";
    }
}

