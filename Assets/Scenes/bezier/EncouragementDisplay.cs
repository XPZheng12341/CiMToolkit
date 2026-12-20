using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using TMPro;

public class EncouragementDisplay : MonoBehaviour
{
    [Header("UI 设置")]
    [Tooltip("引用 Canvas 下的 TMP_Text 组件，用于显示鼓励文字")]
    public TMP_Text messageText;
    [Tooltip("引用 Canvas 的 RectTransform（用于计算随机位置）")]
    public RectTransform canvasRectTransform;

    [Header("显示配置")]
    [Tooltip("鼓励文字显示持续的时间（秒）")]
    public float displayDuration = 3f;
    [Tooltip("定义文本随机出现的区域，单位为像素，相对于 Canvas 中心")]
    public Rect randomArea = new Rect(-150, -50, 300, 100);

    [Header("鼓励文字内容")]
    [Tooltip("预设的鼓励性文字数组")]
    public string[] messages = new string[]
    {
        "Great job! +10",
        "Well done! +10",
        "Awesome! +10",
        "Keep it up! +10"
    };

    // 保存默认颜色
    private Color defaultColor;

    void Start()
    {
        if (messageText != null)
        {
            defaultColor = messageText.color;
            messageText.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// 显示一个随机的鼓励文字，随机出现在 randomArea 区域内，显示 displayDuration 秒后隐藏
    /// </summary>
    public void ShowRandomMessage()
    {
        if (messageText != null && canvasRectTransform != null)
        {
            StopAllCoroutines();

            int index = Random.Range(0, messages.Length);
            // 调用时只传入文字和区域，使用默认字号 18 和默认颜色
            ShowCategorizedMessage(messages[index], randomArea);
        }
    }

    /// <summary>
    /// 显示指定文字，文字随机出现在 customArea 区域内，持续显示 displayDuration 秒后隐藏
    /// 新增可自定义字号和颜色的功能，默认为 18 和默认颜色
    /// </summary>
    public void ShowCategorizedMessage(string customMessage, Rect customArea, float customFontSize = 18, Color? customColor = null)
    {
        if (messageText != null && canvasRectTransform != null)
        {
            StopAllCoroutines();

            messageText.text = customMessage;

            float randomX = Random.Range(customArea.xMin, customArea.xMax);
            float randomY = Random.Range(customArea.yMin, customArea.yMax);
            messageText.rectTransform.anchoredPosition = new Vector2(randomX, randomY);

            messageText.fontSize = customFontSize;
            if (customColor.HasValue)
                messageText.color = customColor.Value;
            else
                messageText.color = defaultColor;

            messageText.gameObject.SetActive(true);

            StartCoroutine(HideAfterDelay(displayDuration));
        }
    }

    /// <summary>
    /// 显示类型A的提示（例如显示“太慢啦，快点哟！”）
    /// </summary>
    public void ShowMessageTypeA()
    {
        Rect areaA = new Rect(-60, -40, 120, 60);
        ShowCategorizedMessage("hurry up！", areaA, 48, Color.yellow);
    }

    /// <summary>
    /// 显示类型B的提示（例如显示“太快啦，慢一点！”）
    /// </summary>
    public void ShowMessageTypeB()
    {
        Rect areaB = new Rect(-60, -40, 120, 60);
        ShowCategorizedMessage("slow down！", areaB, 48, Color.yellow);
    }

    /// <summary>
    /// 新增调用方法：在正中央显示“游戏开始”四个字（红色，48字号）
    /// </summary>
    public void ShowMessageBegin()
    {
        if (messageText != null && canvasRectTransform != null)
        {
            StopAllCoroutines();

            messageText.text = "游戏开始";
            // 将文本位置设置为正中央
            messageText.rectTransform.anchoredPosition = Vector2.zero;
            messageText.fontSize = 48;
            messageText.color = Color.red;
            messageText.gameObject.SetActive(true);

            StartCoroutine(HideAfterDelay(displayDuration));
        }
    }

    IEnumerator HideAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (messageText != null)
        {
            messageText.gameObject.SetActive(false);
        }
    }
}
