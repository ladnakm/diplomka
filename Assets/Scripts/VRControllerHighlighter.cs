using System.Collections.Generic;
using UnityEngine;

public class VRControllerHighlighter : MonoBehaviour
{
    public static VRControllerHighlighter Instance;

    [Header("Right Controller Highlights")]
    public GameObject rightButtonA;
    public GameObject rightButtonB;
    public GameObject rightJoystick;

    [Header("Left Controller Highlights")]
    public GameObject leftButtonX;
    public GameObject leftJoystick;

    [Header("Pulse Animation")]
    public bool pulseEffect = true;
    public float pulseSpeed = 4f;
    public float pulseAmount = 0.15f;

    private readonly Dictionary<GameObject, Vector3> baseScales = new Dictionary<GameObject, Vector3>();
    private GameObject[] allHighlights;

    void Awake()
    {
        Instance = this;
        allHighlights = new[] { rightButtonA, rightButtonB, rightJoystick, leftButtonX, leftJoystick };

        foreach (GameObject obj in allHighlights)
        {
            if (obj != null)
            {
                baseScales[obj] = obj.transform.localScale;
                obj.SetActive(false);
            }
        }
    }

    void Update()
    {
        if (!pulseEffect) return;

        float scaleMult = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;
        foreach (GameObject obj in allHighlights)
        {
            if (obj != null && obj.activeSelf && baseScales.ContainsKey(obj))
            {
                obj.transform.localScale = baseScales[obj] * scaleMult;
            }
        }
    }

    public void HighlightControls(
        bool rightA = false,
        bool rightB = false,
        bool leftX = false,
        bool rightStick = false,
        bool leftStick = false)
    {
        SetHighlight(rightButtonA, rightA);
        SetHighlight(rightButtonB, rightB);
        SetHighlight(leftButtonX, leftX);
        SetHighlight(rightJoystick, rightStick);
        SetHighlight(leftJoystick, leftStick);
    }

    public void ClearAllHighlights()
    {
        HighlightControls();
    }

    private void SetHighlight(GameObject obj, bool active)
    {
        if (obj == null) return;
        obj.SetActive(active);
        if (!active && baseScales.ContainsKey(obj))
        {
            obj.transform.localScale = baseScales[obj];
        }
    }
}