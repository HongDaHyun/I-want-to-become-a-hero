using UnityEngine;

/// <summary>
/// 씬에 속하는 싱글톤. 씬이 바뀌면 함께 파괴된다. (예: PoolManager, BoardView 매니저)
/// 사용: public class PoolManager : Singleton<PoolManager> { }
/// </summary>
public abstract class Singleton<T> : MonoBehaviour where T : Singleton<T>
{
    static T instance;

    public static T Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<T>();
                if (instance == null)
                    Debug.LogError($"[{typeof(T).Name}] 씬에 존재하지 않습니다.");
            }
            return instance;
        }
    }

    // 존재 여부만 확인하고 싶을 때 (에러 로그 없이, OnDestroy 등에서 안전하게 사용)
    public static bool HasInstance => instance != null;

    // 씬이 바뀌어도 유지할지 여부. PersistentSingleton에서 true로 바뀐다.
    protected virtual bool Persistent => false;

    protected virtual void Awake()
    {
        // 이미 다른 인스턴스가 있으면 이 오브젝트는 중복이므로 제거
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = (T)this;

        if (Persistent)
        {
            // DontDestroyOnLoad는 루트 오브젝트에만 동작한다
            if (transform.parent != null) transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }
    }

    protected virtual void OnDestroy()
    {
        // 파괴되는 것이 현재 Instance일 때만 비운다
        if (instance == this) instance = null;
    }
}

/// <summary>
/// 씬이 바뀌어도 유지되는 싱글톤. (예: 저장 데이터, 오디오, 설정)
/// 사용: public class SaveManager : PersistentSingleton<SaveManager> { }
/// </summary>
public abstract class PersistentSingleton<T> : Singleton<T> where T : PersistentSingleton<T>
{
    protected override bool Persistent => true;
}