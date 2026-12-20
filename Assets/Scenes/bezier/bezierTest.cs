using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class bezierTest : MonoBehaviour
{
    public LineRenderer lineRenderer;

    public Transform point1;
    public Transform point2;
    public Transform point3;
    public Transform point4;

    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        lineRenderer.positionCount = 50;
        for (int i = 0; i < 50; i++)
        {
            Vector3 point = bezierui.BezierIntepolate4(point1.position, point2.position, point3.position, point4.position, (i / 50.0f));
            lineRenderer.SetPosition(i, point);
        }
    }
}
