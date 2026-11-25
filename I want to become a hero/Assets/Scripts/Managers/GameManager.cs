using UnityEngine;
using Sirenix.OdinInspector;

public class GameManager : PersistentSingleton<GameManager>
{
    [Title("플레이어 관련 변수")]
    [SerializeField] public int lv = 1;
}
