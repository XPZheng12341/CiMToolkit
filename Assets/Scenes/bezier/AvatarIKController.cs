using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public class AvatarIKController_WithDebugAndCorrection : MonoBehaviour
{
    [Header("Avatar References")]
    [Tooltip("虚拟人物的 Animator 组件（确保 IK Pass 已启用）")]
    public Animator animator;
    [Tooltip("虚拟人物头部的 Transform，用作映射参考点")]
    public Transform avatarHead;

    [Header("User References")]
    [Tooltip("用户头显（XR 相机）的 Transform")]
    public Transform userHead;
    [Tooltip("右侧控制器对应的 ControllerDrawLine 脚本（挂载在 RightHandDrawer 上）")]
    public ControllerDrawLine rightControllerDrawLineScript;
    [Tooltip("左侧控制器对应的 ControllerDrawLine2 脚本（挂载在 LeftHandDrawer 上）")]
    public ControllerDrawLine2 leftControllerDrawLineScript;

    [Header("Calibration Measurements")]
    [Tooltip("用户在校准姿势时，两手之间的实际距离（单位：米），例如 0.6 米")]
    public float userCalibrationHandDistance = 0.6f;
    [Tooltip("虚拟人物在相同校准姿势下，两手之间的距离（单位：米），例如 0.7 米")]
    public float avatarCalibrationHandDistance = 0.7f;

    // 内部计算的缩放比例
    private float scalingFactor;
    [Tooltip("修正因子，用于调整映射偏移，若目标位置偏大则设置小于1（例如0.5）")]
    public float correctionFactor = 0.5f;

    [Header("Debug Settings")]
    [Tooltip("用于显示右手映射目标位置的小球预制体")]
    public GameObject debugSpherePrefab;
    private GameObject debugRightHandSphere;
    [Tooltip("用于显示左手映射目标位置的小球预制体")]
    public GameObject debugSpherePrefabLeft;
    private GameObject debugLeftHandSphere;

    void Start()
    {
        if (userCalibrationHandDistance > 0)
        {
            scalingFactor = avatarCalibrationHandDistance / userCalibrationHandDistance;
            Debug.Log("计算得到的缩放比例：" + scalingFactor);
        }
        else
        {
            scalingFactor = 1.0f;
            Debug.LogWarning("userCalibrationHandDistance <= 0，请检查校准数据！");
        }
    }

    void OnAnimatorIK(int layerIndex)
    {
        // 检查必要引用
        if (animator == null || userHead == null || avatarHead == null ||
           rightControllerDrawLineScript == null || leftControllerDrawLineScript == null)
        {
            Debug.LogWarning("缺少必要引用，IK 不会执行。");
            return;
        }

        // --- 右手处理 ---
        Vector3 rightLargeCirclePos = rightControllerDrawLineScript.largeCircleInstance.transform.position;
        Vector3 rightDelta = rightLargeCirclePos - userHead.position;
        // 增加 correctionFactor 调整映射偏移
        Vector3 rightMappedDelta = rightDelta * scalingFactor * correctionFactor;
        Vector3 rightTargetPos = avatarHead.position + rightMappedDelta;
        Quaternion rightTargetRot = rightControllerDrawLineScript.largeCircleInstance.transform.rotation;

        // --- 左手处理 ---
        Vector3 leftLargeCirclePos = leftControllerDrawLineScript.largeCircleInstance.transform.position;
        Vector3 leftDelta = leftLargeCirclePos - userHead.position;
        Vector3 leftMappedDelta = leftDelta * scalingFactor * correctionFactor;
        Vector3 leftTargetPos = avatarHead.position + leftMappedDelta;
        Quaternion leftTargetRot = leftControllerDrawLineScript.largeCircleInstance.transform.rotation;

        // --- 应用 IK 目标 ---
        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 1.0f);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 1.0f);
        animator.SetIKPosition(AvatarIKGoal.RightHand, rightTargetPos);
        animator.SetIKRotation(AvatarIKGoal.RightHand, rightTargetRot);

        animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 1.0f);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 1.0f);
        animator.SetIKPosition(AvatarIKGoal.LeftHand, leftTargetPos);
        animator.SetIKRotation(AvatarIKGoal.LeftHand, leftTargetRot);

        // --- 调试用：生成或更新显示映射位置的小球 ---
        // 右手调试球
        if (debugSpherePrefab != null)
        {
            if (debugRightHandSphere == null)
            {
                debugRightHandSphere = Instantiate(debugSpherePrefab, rightTargetPos, Quaternion.identity);
                debugRightHandSphere.name = "DebugRightHandSphere";
            }
            else
            {
                debugRightHandSphere.transform.position = rightTargetPos;
            }
        }
        // 左手调试球
        if (debugSpherePrefabLeft != null)
        {
            if (debugLeftHandSphere == null)
            {
                debugLeftHandSphere = Instantiate(debugSpherePrefabLeft, leftTargetPos, Quaternion.identity);
                debugLeftHandSphere.name = "DebugLeftHandSphere";
            }
            else
            {
                debugLeftHandSphere.transform.position = leftTargetPos;
            }
        }

        Debug.Log("右手目标位置：" + rightTargetPos + " | 左手目标位置：" + leftTargetPos);
    }
}
