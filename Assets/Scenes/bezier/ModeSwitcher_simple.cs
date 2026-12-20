using UnityEngine;
using System.Collections;

public class ModeSwitcher_simple : MonoBehaviour
{
    [Header("模式切换设置")]
    [Tooltip("经过多少秒后切换模式（单位：秒）")]
    public float switchDelay = 30f;

    [Tooltip("模式变量（例如，0 表示初始模式，1 表示切换后的模式）")]
    public int mode = 0;

    private bool timerStarted = false;

    void Update()
    {
        timerStarted = true;
        StartCoroutine(SwitchModeAfterDelay());

    }

    private IEnumerator SwitchModeAfterDelay()
    {
        // 等待指定的秒数后再切换模式
        yield return new WaitForSeconds(switchDelay);
        mode = 1;
        Debug.Log("模式已切换为 " + mode + "，经过 " + switchDelay + " 秒。");
    }
}
