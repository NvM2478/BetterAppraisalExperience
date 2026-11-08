using UnityEngine;

namespace BetterAppraisalExperience;

/// <summary>
/// 挂在指南面板上的轻量观察器。
/// 面板被关闭（SetActive(false)/父级禁用/销毁）时 Unity 会调用 OnDisable，
/// 这里转发给 AppraisalGuideBridge 处理"关闭指南 → 关闭鉴定页"。
/// 不包含 Update，不做逐帧轮询。
/// </summary>
internal sealed class GuidePanelWatcher : MonoBehaviour
{
    private void OnDisable()
    {
        AppraisalGuideBridge.OnGuidePanelDeactivated();
    }
}
