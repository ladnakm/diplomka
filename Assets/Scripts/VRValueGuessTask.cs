using UnityEngine;
using TMPro;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class VRValueGuessTask : MonoBehaviour
{
    private int ignoreInputFrame = -1;
    public VRBarScaleMode scaleModeScript;
    private float taskStartTime;
    public VRStudySectionManager sectionManager;

    [Header("Double Confirmation UI")]
    public GameObject confirmPromptUI;
    public TextMeshProUGUI confirmPromptText;
    public string confirmPromptMessage = "Potvrdi� hodnotu?\nStla� A znova";
    private bool isWaitingForConfirm = false;
    private bool isTaskActive = false;



    [Header("System Connections")]
    public CSVBarManager manager;
    public GameObject arrowPrefab;
    public VRTaskManager comparisonTaskScript;
    
    [Header("UI Elements")]
    public TextMeshProUGUI guessValueText;
    public GameObject guessTaskUI; 

    [Header("VR Input - Movement")]

    public InputActionReference rightJoystickInput; 

    [Header("VR Input - Incremental Guess")]
    public float joystickThreshold = 0.85f;     // Must push joystick almost all the way up/down
    public float stepInterval = 0.25f;          // Seconds between each step while held
    public int smallStepsBeforeBigJump = 5;     // Switch to +5 / -5 after this many steps of 1

    private float nextStepTime = 0f;
    private int consecutiveSteps = 0;
    private int lastInputDirection = 0;         // 1 = Up, -1 = Down, 0 = Neutral

    [Header("VR Input - Confirm (A)")]

    public InputActionReference rightConfirmAction; 

    [Header("Task List")]
    public float arrowHeightOffset = 160f;

    [Header("Task Lists Per Section")]
    public List<string> tutorialDistricts = new List<string>();
    public List<string> section1Districts = new List<string>();
    public List<string> section2Districts = new List<string>();
    public List<string> section3Districts = new List<string>();

    private List<string> districtsToGuess = new List<string>();
    private int activeSection = 1;
    
    private int currentTaskIndex = 0;
    private float currentGuess = 50f; 
    private GameObject activeArrow;
    private BarData currentTargetBar;

    void OnEnable()
    {
        if (rightJoystickInput != null && rightJoystickInput.action != null) rightJoystickInput.action.Enable();
        if (rightConfirmAction != null && rightConfirmAction.action != null) rightConfirmAction.action.Enable();
    }

    void Start()
    {
        activeArrow = Instantiate(arrowPrefab);
        if (ColorUtility.TryParseHtmlString("#e6c229", out Color guessColor))
            activeArrow.GetComponentInChildren<Renderer>().material.color = guessColor;

        activeArrow.SetActive(false);
    }

    void Update()
    {
        if (!isTaskActive) return;
        if (Time.frameCount == ignoreInputFrame) return;

        if (VRBarScaleMode.isScalingModeActive)
        {
            UpdateArrowPosition(); // Keeps arrows locked to the top of the bars while scaling
            return;
        }
        if (rightJoystickInput == null || rightJoystickInput.action == null || rightConfirmAction == null || rightConfirmAction.action == null) return;

        // 1. Right Joystick Full Push Up/Down (Incremental: 1 -> 5)
        float verticalInput = rightJoystickInput.action.ReadValue<Vector2>().y;
        int direction = 0;
        if (verticalInput >= joystickThreshold) direction = 1;
        else if (verticalInput <= -joystickThreshold) direction = -1;

        if (direction != 0)
        {
            // Fresh push or reversed direction: trigger immediately starting at +1/-1
            if (direction != lastInputDirection)
            {
                lastInputDirection = direction;
                consecutiveSteps = 0;
                nextStepTime = Time.time;
            }

            if (Time.time >= nextStepTime)
            {
                if (isWaitingForConfirm)
                {
                    isWaitingForConfirm = false;
                    if (confirmPromptUI != null) confirmPromptUI.SetActive(false);
                }

                int stepAmount = (consecutiveSteps < smallStepsBeforeBigJump) ? 1 : 5;
                currentGuess = Mathf.Clamp(Mathf.Round(currentGuess) + (direction * stepAmount), 0f, 100f);
                UpdateUI();

                consecutiveSteps++;
                nextStepTime = Time.time + stepInterval;
            }
        }
        else
        {
            // Joystick released: reset back to steps of 1
            lastInputDirection = 0;
            consecutiveSteps = 0;
        }

        // 2. Right Primary (A) Double Confirmation
        if (rightConfirmAction.action.WasPressedThisFrame())
        {
            if (!isWaitingForConfirm)
            {
                isWaitingForConfirm = true;
                if (confirmPromptText != null) confirmPromptText.text = confirmPromptMessage;
                if (confirmPromptUI != null) confirmPromptUI.SetActive(true);
            }
            else
            {
                isWaitingForConfirm = false;
                if (confirmPromptUI != null) confirmPromptUI.SetActive(false);
                ConfirmGuess();
            }
        }
    }

    public void ShowCurrentTask()
    {
        isWaitingForConfirm = false;
        ignoreInputFrame = Time.frameCount;
        lastInputDirection = 0;
        consecutiveSteps = 0;
        if (confirmPromptUI != null) confirmPromptUI.SetActive(false);

        if (currentTaskIndex >= districtsToGuess.Count)
        {
            isTaskActive = false;
            if (activeArrow != null) activeArrow.SetActive(false);
            if (guessTaskUI != null) guessTaskUI.SetActive(false);

            if (comparisonTaskScript != null)
            {
                if (sectionManager != null)
                    sectionManager.ShowTutorialTaskIntro(2, () => comparisonTaskScript.StartComparisonTasks(activeSection));
                else
                    comparisonTaskScript.StartComparisonTasks(activeSection);
            }
            return;
        }

        currentGuess = 50f;
        UpdateUI();
        if (guessTaskUI != null) guessTaskUI.SetActive(true);

        string targetName = districtsToGuess[currentTaskIndex];
        currentTargetBar = manager.allBars.Find(b => b.gameObject.name.Equals(targetName, System.StringComparison.OrdinalIgnoreCase));

        if (currentTargetBar != null)
        {
            activeArrow.SetActive(true);
            UpdateArrowPosition();
        }

        taskStartTime = Time.time;
        VRControllerHighlighter.Instance?.HighlightControls(rightStick: true, rightA: true);
    }

    public void ConfirmGuess()
    {
        if (currentTaskIndex >= districtsToGuess.Count || currentTargetBar == null) return;

        Debug.Log($"[RESULT] Bar: {districtsToGuess[currentTaskIndex]} | User Guessed: {Mathf.RoundToInt(currentGuess)} %");

        // Log BEFORE advancing to the next task
        float duration = Time.time - taskStartTime;
        float signedError = currentGuess - currentTargetBar.currentValue;
        float absError = Mathf.Abs(signedError);

        bool didScale = false;
        float scaleDuration = 0f;
        float multiplier = 1f;
        if (scaleModeScript != null)
            scaleModeScript.ConsumeTaskScalingStats(out didScale, out scaleDuration, out multiplier);

        if (VRStudyLogger.Instance != null)
        {
            string secName = (activeSection == 0) ? "Tutorial" : $"Section_{activeSection}";
            VRStudyLogger.Instance.LogTask(
                secName,
                activeSection == 0,
                "ValueGuess",
                currentTaskIndex + 1,
                currentTargetBar.gameObject.name,
                duration,
                "N/A",
                signedError.ToString("F2", System.Globalization.CultureInfo.InvariantCulture),
                absError.ToString("F2", System.Globalization.CultureInfo.InvariantCulture),
                didScale,
                scaleDuration,
                multiplier
            );
        }

        // Now advance to the next task
        currentTaskIndex++;
        ShowCurrentTask();
    }

    public void StartGuessTasks(int sectionNumber)
    {
        activeSection = sectionNumber;
        if (sectionNumber == 0) districtsToGuess = tutorialDistricts;
        else if (sectionNumber == 1) districtsToGuess = section1Districts;
        else if (sectionNumber == 2) districtsToGuess = section2Districts;
        else districtsToGuess = section3Districts;

        if (activeArrow == null)
        {
            activeArrow = Instantiate(arrowPrefab);
            if (ColorUtility.TryParseHtmlString("#e6c229", out Color guessColor))
                activeArrow.GetComponentInChildren<Renderer>().material.color = guessColor;
        }

        isTaskActive = true;
        ignoreInputFrame = Time.frameCount;
        currentTaskIndex = 0;
        ShowCurrentTask();
    }

    private void UpdateUI()
    {
        if (guessValueText != null) guessValueText.text = Mathf.RoundToInt(currentGuess).ToString() + " %";
    }


    private void UpdateArrowPosition()
    {
        if (activeArrow != null && currentTargetBar != null)
        {
            float adjustedHeight = arrowHeightOffset * VRBarScaleMode.currentScaleMultiplier;
            activeArrow.transform.position = currentTargetBar.transform.position + (Vector3.up * adjustedHeight);
        }
    }
}