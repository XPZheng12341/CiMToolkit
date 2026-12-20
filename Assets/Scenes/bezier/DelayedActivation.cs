using UnityEngine;
using System.Collections;

public class DelayedActivation : MonoBehaviour
{
    [Tooltip("延迟激活时间（秒）")]
    public float activationDelay = 1.0f;

    // 标记是否已经触发过激活
    private bool hasActivated = false;

    void Start()
    {
        // 开始时将所有子物体设为不激活状态
        foreach (Transform child in transform)
        {
            child.gameObject.SetActive(false);
        }
    }

    void Update()
    {
        // 当按下空格键且还未激活时，启动协程
        if (Input.GetKeyDown(KeyCode.Space) && !hasActivated)
        {
            StartCoroutine(ActivateChildrenAfterDelay(activationDelay));
            hasActivated = true;
        }
    }

    IEnumerator ActivateChildrenAfterDelay(float delay)
    {
        // 延迟等待指定时间
        yield return new WaitForSeconds(delay);
        // 激活所有子物体
        foreach (Transform child in transform)
        {
            child.gameObject.SetActive(true);
        }
    }
}
