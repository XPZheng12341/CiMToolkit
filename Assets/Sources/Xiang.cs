using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Timeline;

public class ScaleFromBottom : MonoBehaviour, IXiang
{
    public GameObject body; // GameObject 变量不需要提前初始化
    public GameObject delta; // 如果是 delta，这里改为正确拼写
    public GameObject[] ash; // ash 数组声明

    float originalHeight;
    float detlaHeight;
    Vector3 bodyScale;
    Vector3 bodyPosition;
    Vector3[] ashPosition;

    void Start()
    {
        originalHeight = body.GetComponent<Renderer>().bounds.size.y;
        detlaHeight = delta.GetComponent<Renderer>().bounds.size.y;
        bodyScale = body.transform.localScale;
        bodyPosition = body.transform.position;
        ashPosition = new Vector3[ash.Length];
        for (int i = 0; i < 3; i++)
        {
            ashPosition[i] = ash[i].transform.position;
        }
    }

    public void SetLength(float rate)
    {
        if (rate < 0) rate = 0;
        if (rate > 100) rate = 100;
        // 计算新的高度，按照rate缩小
        float newHeight = originalHeight * rate / 100f;

        bodyScale.z = rate / 100f;
        body.transform.localScale = bodyScale;

        // 计算body顶部的下降高度（原始高度 - 新高度）
        float heightDifference = originalHeight - newHeight;
        var newBodyPositon = bodyPosition;
        newBodyPositon.y -= heightDifference / 2;
        body.transform.position = newBodyPositon;

        // 移动ash的位置
        for (int i = 0; i < 3; i++)
        {
            GameObject a = ash[i];
            Vector3 newAshPosition = ashPosition[i];
            newAshPosition.y -= detlaHeight * (100 - rate) * 1.2f / 100 + heightDifference;
            a.transform.position = newAshPosition;
        }
    }
}
