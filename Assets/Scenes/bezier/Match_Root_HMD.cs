using UnityEngine;

public class Match_Root_HMD : MonoBehaviour
{
    [Header("References")]
    public Transform rootJoint; // 根关节
    public Transform[] footTransforms; // 脚部关节

    [Header("Offsets")]
    public Vector3 positionOffset; // 位置偏移量

    [Header("Foot Settings")]
    public float footGroundOffset = 0.05f;  // 脚部与地面的偏移量

    private float groundHeight = 0f; // 地面高度
    private float initialRootY; // 初始根关节Y位置
    private float initialLowestFootOffset; // 初始状态下根关节到最低脚部的距离

    void Start()
    {
        if (rootJoint != null && footTransforms != null && footTransforms.Length > 0)
        {
            // 记录初始根关节Y位置
            initialRootY = rootJoint.position.y;
            
            // 设置地面高度（最低脚部的初始世界Y坐标）
            SetInitialGroundHeight();
            
            // 计算初始状态下根关节到最低脚部的距离
            CalculateInitialFootOffset();
        }
    }

    void Update()
    {
        if (rootJoint == null || footTransforms == null || footTransforms.Length == 0)
            return;

        // 获取当前最低脚部的世界Y坐标
        float currentLowestFootY = GetLowestFootWorldY();
        
        // 计算当前最低脚部与地面的差值
        float footToGroundDiff = currentLowestFootY - (groundHeight + footGroundOffset);
        
        // 如果脚部高于地面，需要将根关节下移相应的距离
        // 如果脚部低于地面（穿模），需要将根关节上移
        float rootAdjustment = -footToGroundDiff;
        
        // 计算新的根关节Y位置
        float targetRootY = rootJoint.position.y + rootAdjustment;

        // 更新根关节位置
        Vector3 newRootPosition = new Vector3(
            rootJoint.position.x + positionOffset.x,
            targetRootY + positionOffset.y,
            rootJoint.position.z + positionOffset.z
        );

        // 直接更新根关节位置
        rootJoint.position = newRootPosition;

        // 调试输出
        if (Time.frameCount % 30 == 0)
        {
            Debug.Log($"Root Y: {rootJoint.position.y:F3}, " +
                     $"Lowest Foot Y: {currentLowestFootY:F3}, " +
                     $"Ground Height: {groundHeight:F3}, " +
                     $"Adjustment: {rootAdjustment:F3}");
        }
    }

    private void SetInitialGroundHeight()
    {
        if (footTransforms.Length == 0)
            return;

        // 获取初始最低脚部的世界Y坐标作为地面高度
        groundHeight = GetLowestFootWorldY();
        Debug.Log($"Ground Height Set: {groundHeight}");
    }

    private void CalculateInitialFootOffset()
    {
        // 计算初始状态下根关节到最低脚部的Y轴距离
        float lowestFootY = GetLowestFootWorldY();
        initialLowestFootOffset = initialRootY - lowestFootY;
        Debug.Log($"Initial Root to Foot Offset: {initialLowestFootOffset}");
    }

    private float GetLowestFootWorldY()
    {
        if (footTransforms.Length == 0)
            return 0f;

        float lowestY = footTransforms[0].position.y;
        for (int i = 1; i < footTransforms.Length; i++)
        {
            if (footTransforms[i].position.y < lowestY)
            {
                lowestY = footTransforms[i].position.y;
            }
        }
        return lowestY;
    }

    // 设置地面高度的公共方法
    public void SetGroundHeight(float height)
    {
        groundHeight = height;
    }
    
    // 重置到初始位置（可选）
    public void ResetToInitialPosition()
    {
        if (rootJoint != null)
        {
            rootJoint.position = new Vector3(
                rootJoint.position.x,
                initialRootY,
                rootJoint.position.z
            );
        }
    }
}