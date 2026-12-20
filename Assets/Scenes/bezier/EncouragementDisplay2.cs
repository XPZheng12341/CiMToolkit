using UnityEngine;
using TMPro;
using System.Collections;

public class EncouragementDisplay2 : MonoBehaviour
{
    [Tooltip("引用 Canvas 下的 TMP_Text 组件")]
    public TMP_Text messageText;

    [Tooltip("ModeSwitcher 脚本")]
    public ModeSwitcher modeSwitcher;

    [Tooltip("每条文字出现的持续时间（秒）")]
    public float displayDuration = 3f;

    [Tooltip("开局延迟第一次出现的时间（秒）")]
    public float firstDelay = 15f;

    [Tooltip("之后每隔多少秒出现一次（秒）")]
    public float interval = 40f;

    [Tooltip("鼓励文字内容")]
    public string[] messages = new string[]
    {
        "加油！你做得很好！",
        "继续保持！非常棒！",
        "节奏很稳！继续加油！",
        "不错哦！继续保持！"
    };

    void Start()
    {
        if (messageText != null)
        {
            messageText.gameObject.SetActive(false);
            StartCoroutine(DisplayLoop());
        }
        else
        {
            Debug.LogWarning("未设置 TMP_Text 组件！");
        }
    }

    IEnumerator DisplayLoop()
    {
        // 先等待15秒
        yield return new WaitForSeconds(firstDelay);

        // 循环直到 modeSwitcher.mode == 1
        while (true)
        {
            // 一旦 Mode = 1，立刻停止所有提示
            if (modeSwitcher != null && modeSwitcher.mode == 1)
            {
                messageText.gameObject.SetActive(false);
                yield break; // 停止 coroutine
            }

            // 显示鼓励文字
            ShowRandomMessage();

            // 显示 3 秒
            yield return new WaitForSeconds(displayDuration);

            // 隐藏文字
            messageText.gameObject.SetActive(false);

            // 再等 40 秒
            yield return new WaitForSeconds(interval);
        }
    }

    void ShowRandomMessage()
    {
        if (messages.Length == 0 || messageText == null)
            return;

        int index = Random.Range(0, messages.Length);
        messageText.text = messages[index];

        messageText.gameObject.SetActive(true);
    }
}
