using UnityEngine;

namespace BetterAppraisalExperience;

/// <summary>
/// 进入鉴定模式是异步的黑屏序列（StoreUIManager.StartBlackscreenSequence）。
/// 本驱动器只等待公开状态 isMagnifyingMode 变为 true，再调用原版 GameItem.Target；
/// 不做任何进入条件判断。
/// </summary>
internal sealed class PendingAppraisalDriver : MonoBehaviour
{
    private const float TimeoutSeconds = 3f;

    private static PendingAppraisalDriver? _instance;

    private GameItem? _magnifier;
    private GameItem? _target;
    private float _deadline;
    private GameObject? _host;

    internal static void EnsureCreated()
    {
        if (_instance != null)
        {
            return;
        }

        var host = new GameObject("BetterAppraisalExperience.Driver");
        UnityEngine.Object.DontDestroyOnLoad(host);
        _instance = host.AddComponent<PendingAppraisalDriver>();
        _instance._host = host;
    }

    internal static void Begin(GameItem magnifier, GameItem target)
    {
        EnsureCreated();
        if (_instance == null)
        {
            return;
        }

        _instance._magnifier = magnifier;
        _instance._target = target;
        _instance._deadline = Time.realtimeSinceStartup + TimeoutSeconds;
        ModLog.Info("已请求进入鉴定模式，等待模式切换后打开鉴定页面");
    }

    internal static void DestroyDriver()
    {
        if (_instance == null)
        {
            return;
        }

        var host = _instance._host != null ? _instance._host : _instance.gameObject;
        _instance._host = null;
        _instance = null;

        if (host != null)
        {
            UnityEngine.Object.Destroy(host);
        }
    }

    private void Update()
    {
        var magnifier = _magnifier;
        var target = _target;
        if (magnifier == null || target == null)
        {
            return;
        }

        var storeUi = StoreUIManager.Instance;
        if (storeUi != null && storeUi.isMagnifyingMode)
        {
            _magnifier = null;
            _target = null;
            AppraisalBridge.ApplyTarget(magnifier, target);
            return;
        }

        if (Time.realtimeSinceStartup <= _deadline)
        {
            return;
        }

        _magnifier = null;
        _target = null;
        ModLog.Warn($"等待进入鉴定模式超时（{TimeoutSeconds:0.#}s），已放弃本次双击");
    }
}
