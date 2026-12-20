using UnityEngine;
using TMPro;
using System.Collections;

public class TipDisplay : MonoBehaviour
{
    [Tooltip("引用 Canvas 下的 TMP_Text 组件")]
    public TMP_Text messageText;

    [Tooltip("文字显示持续时间（秒）")]
    public float displayDuration = 3f;

    [Tooltip("延迟显示文字的时间（秒）")]
    public float delayBeforeShow = 5f;

    void Start()
    {
        if (messageText != null)
        {
            // 初始隐藏文字
            messageText.gameObject.SetActive(false);
            // 启动协程处理延迟显示和隐藏
            StartCoroutine(ShowAndHideText());
        }
        else
        {
            Debug.LogWarning("未设置 TMP_Text 组件！");
        }
    }

    IEnumerator ShowAndHideText()
    {
        // 等待延迟时间
        yield return new WaitForSeconds(delayBeforeShow);

        // 显示文字
        messageText.gameObject.SetActive(true);

        // 等待显示持续时间
        yield return new WaitForSeconds(displayDuration);

        // 隐藏文字
        messageText.gameObject.SetActive(false);
    }
}
