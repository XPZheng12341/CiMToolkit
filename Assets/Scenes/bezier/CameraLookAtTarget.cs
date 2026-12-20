using UnityEngine;

public class CameraLookAtTarget : MonoBehaviour
{
    [Header("目标相机状态（世界坐标/角度）")]
    [Tooltip("期望的相机位置（例如：(0,1.6,0) 表示头部位置）")]
    public Vector3 targetPosition = new Vector3(0, 1.6f, 0);

    [Tooltip("期望的相机水平朝向（Y 轴角度，单位：度），例如 0 表示面向世界正前方")]
    public float targetYaw = 0f;

    // 初始时记录的 XR 追踪数据
    private Vector3 initialTrackedPosition;
    private float initialTrackedYaw;

    // 固定偏移（在 Start() 中计算一次）
    private Vector3 offsetPosition;
    private float offsetYaw;

    void Start()
    {
        // 记录初始的 XR 追踪位置和水平角度
        initialTrackedPosition = transform.position;
        initialTrackedYaw = transform.rotation.eulerAngles.y;

        // 计算固定偏移：目标状态与初始追踪状态之间的差值
        offsetPosition = targetPosition - initialTrackedPosition;
        offsetYaw = targetYaw - initialTrackedYaw;

        // 立即调整一次
        ApplyOffset();

        Debug.Log("初始相机位置：" + initialTrackedPosition + "，初始相机 Y 角度：" + initialTrackedYaw);
        Debug.Log("计算得到偏移 position：" + offsetPosition + "，偏移 yaw：" + offsetYaw);
    }

    void Update()
    {
        // 每帧读取当前 XR 追踪数据，并加上固定偏移
        ApplyOffset();
    }

    /// <summary>
    /// 将当前 XR 追踪数据加上固定偏移后设置给相机，从而使得相机最终显示为“当前追踪数据 + 初始偏移”
    /// </summary>
    void ApplyOffset()
    {
        // 当前 XR 追踪得到的位置与水平角度
        Vector3 currentTrackedPos = transform.position;
        float currentTrackedYaw = transform.rotation.eulerAngles.y;

        // 计算最终显示的位置和角度
        Vector3 adjustedPos = currentTrackedPos + offsetPosition;
        float adjustedYaw = currentTrackedYaw + offsetYaw;

        // 更新相机的 transform：这里只调整位置和 Y 轴（水平）旋转，其它轴保持为0
        transform.position = adjustedPos;
        transform.rotation = Quaternion.Euler(0, adjustedYaw, 0);
    }
}
