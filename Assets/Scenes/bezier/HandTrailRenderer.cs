using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.InputSystem; // 使用新的输入系统
using System.Collections.Generic;

public class HandTrailRenderer : MonoBehaviour
{
    public LineRenderer trailLineRenderer; // 手部轨迹的 LineRenderer
    public ActionBasedController actionBasedController; // Action-Based Controller
    public float trailLength = 1f; // 手部轨迹显示的长度（时间/距离）
    private Queue<Vector3> handTrailPoints = new Queue<Vector3>(); // 手部轨迹点队列
    private int maxPoints = 50; // 最大轨迹点数量，用于平滑显示

    void Start()
    {
        if (trailLineRenderer == null)
        {
            Debug.LogError("Trail LineRenderer is not assigned!");
            return;
        }

        if (actionBasedController == null)
        {
            Debug.LogError("ActionBasedController is not assigned!");
            return;
        }

        trailLineRenderer.positionCount = 0; // 初始化 LineRenderer 的点数
    }

    void Update()
    {
        UpdateHandTrail(); // 每帧更新手部轨迹
    }

    void UpdateHandTrail()
    {
        // 从 Action-Based Controller 获取手部位置
        if (actionBasedController.positionAction != null && actionBasedController.positionAction.action != null)
        {
            Vector3 handPosition = actionBasedController.positionAction.action.ReadValue<Vector3>();

            // 将手部位置加入轨迹点队列
            handTrailPoints.Enqueue(handPosition);

            // 如果轨迹点超过指定数量，移除最早的点
            while (handTrailPoints.Count > maxPoints)
            {
                handTrailPoints.Dequeue();
            }

            // 更新 LineRenderer 的点
            trailLineRenderer.positionCount = handTrailPoints.Count;
            trailLineRenderer.SetPositions(handTrailPoints.ToArray());
        }
        else
        {
            Debug.LogError("Position Action is not properly assigned in the Action-Based Controller!");
        }
    }
}
