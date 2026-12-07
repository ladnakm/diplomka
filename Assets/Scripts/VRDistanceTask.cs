using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using TMPro;
using UnityEngine.UI;

public class VRDistanceTask : MonoBehaviour
{
    public VRBarScaleMode scaleModeScript;
    private float taskStartTime;
    private int activeSection = 1;

    [Header("Right Controller Input")]
    public InputActionReference rightJoystick;      // Vector2 (Thumbstick)
    public InputActionReference rightConfirmButton; // Right Primary (A)

    [Header("Double Confirmation UI")]
    public GameObject confirmPromptUI;              // Panel/Text asking to press A again
    public TextMeshProUGUI confirmPromptText;       // Shows which color is selected

    private string selectedColor = "";
    private bool isWaitingForConfirm = false;
    private bool isTaskActive = false;

    [Header("Selection Highlights")]
    public Outline orangeHighlight;
    public Outline purpleHighlight;

    [Header("UI Text (Slovak)")]
    public string orangeDisplayName = "oran�ov�";
    public string purpleDisplayName = "fialov�";
    public string selectPromptFormat = "Vybran�: {0}\nStla� A pre potvrdenie";
    public string confirmPromptFormat = "Potvrdi�: {0}?\nStla� A znova";

    [Header("Connections")]
    public CSVBarManager manager;
    public GameObject arrowPrefab;
    public GameObject compareTaskUI; 
    public VRStudySectionManager sectionManager;


    [Header("Colors")]
    public string hexColorA = "#f1a340"; 
    public string hexColorB = "#998ec3"; 

    [Header("Task List")]
    public float arrowHeightOffset = 160f;

    [Header("Task Lists Per Section")]
    public List<ResearchTask> tutorialTasks = new List<ResearchTask>();
    public List<ResearchTask> section1Tasks = new List<ResearchTask>();
    public List<ResearchTask> section2Tasks = new List<ResearchTask>();
    public List<ResearchTask> section3Tasks = new List<ResearchTask>();

    private List<ResearchTask> tasks = new List<ResearchTask>();
    
    private int currentTaskIndex = 0;
    private GameObject arrowA;
    private GameObject arrowB;
    private BarData currentBarA;
    private BarData currentBarB;
    private string pendingSelection = "";

    private void UpdateSelectionHighlight(string color)
    {
        if (orangeHighlight != null) orangeHighlight.enabled = (color == "Orange");
        if (purpleHighlight != null) purpleHighlight.enabled = (color == "Purple");
    }

    void OnEnable()
    {
        if (rightJoystick != null && rightJoystick.action != null) rightJoystick.action.Enable();
        if (rightConfirmButton != null && rightConfirmButton.action != null) rightConfirmButton.action.Enable();
    }

    public void StartDistanceTasks(int sectionNumber)
    {
        if (sectionNumber == 0) tasks = tutorialTasks;
        else if (sectionNumber == 1) tasks = section1Tasks;
        else if (sectionNumber == 2) tasks = section2Tasks;
        else tasks = section3Tasks;

        if (arrowA == null)
        {
            arrowA = Instantiate(arrowPrefab);
            if (ColorUtility.TryParseHtmlString(hexColorA, out Color colorA))
                arrowA.GetComponentInChildren<Renderer>().material.color = colorA;
        }
        if (arrowB == null)
        {
            arrowB = Instantiate(arrowPrefab);
            if (ColorUtility.TryParseHtmlString(hexColorB, out Color colorB))
                arrowB.GetComponentInChildren<Renderer>().material.color = colorB;
        }

        arrowA.SetActive(true);
        arrowB.SetActive(true);

        activeSection = sectionNumber;
        isTaskActive = true;
        currentTaskIndex = 0;
        ShowCurrentTask();
        
    }

    public void ShowCurrentTask()
    {
        pendingSelection = "";
        selectedColor = "";
        UpdateSelectionHighlight("");
        isWaitingForConfirm = false;
        if (confirmPromptUI != null) confirmPromptUI.SetActive(false);

        if (currentTaskIndex >= tasks.Count)
        {
            isTaskActive = false;
            if (arrowA != null) arrowA.SetActive(false);
            if (arrowB != null) arrowB.SetActive(false);
            if (compareTaskUI != null) compareTaskUI.SetActive(false);

            if (sectionManager != null) sectionManager.OnSectionComplete();
            return;
        }

        if (compareTaskUI != null) compareTaskUI.SetActive(true);

        ResearchTask currentTask = tasks[currentTaskIndex];
        currentBarA = manager.allBars.Find(b => b.gameObject.name.Equals(currentTask.barNameA, System.StringComparison.OrdinalIgnoreCase));
        currentBarB = manager.allBars.Find(b => b.gameObject.name.Equals(currentTask.barNameB, System.StringComparison.OrdinalIgnoreCase));

        if (currentBarA != null && currentBarB != null)
        {
            UpdateArrowPositions();
        }
        taskStartTime = Time.time;
        VRControllerHighlighter.Instance?.HighlightControls(rightStick: true, rightA: true);
    }

    void Update()
    {
        if (!isTaskActive) return;

        if (VRBarScaleMode.isScalingModeActive)
        {
            UpdateArrowPositions(); // Keeps arrows locked to the top of the bars while scaling
            return;
        }
        if (rightJoystick == null || rightJoystick.action == null || rightConfirmButton == null || rightConfirmButton.action == null) return;

        // 1. Right Joystick Left / Right to pick a color
        float horizontal = rightJoystick.action.ReadValue<Vector2>().x;

        if (horizontal < -0.5f && selectedColor != "Orange")
        {
            selectedColor = "Orange";
            isWaitingForConfirm = false;
            UpdateSelectionHighlight("Orange");
            if (confirmPromptUI != null) confirmPromptUI.SetActive(true);
            if (confirmPromptText != null)
                confirmPromptText.text = string.Format(selectPromptFormat, orangeDisplayName);
        }
        else if (horizontal > 0.5f && selectedColor != "Purple")
        {
            selectedColor = "Purple";
            isWaitingForConfirm = false;
            UpdateSelectionHighlight("Purple");
            if (confirmPromptUI != null) confirmPromptUI.SetActive(true);
            if (confirmPromptText != null)
                confirmPromptText.text = string.Format(selectPromptFormat, purpleDisplayName);
        }

        // 2. Right Primary (A) Double Confirmation (only works after a color is chosen)
        if (!string.IsNullOrEmpty(selectedColor) && rightConfirmButton.action.WasPressedThisFrame())
        {
            if (!isWaitingForConfirm)
            {
                isWaitingForConfirm = true;
                string displayColor = (selectedColor == "Orange") ? orangeDisplayName : purpleDisplayName;
                if (confirmPromptText != null)
                    confirmPromptText.text = string.Format(confirmPromptFormat, displayColor);
            }
            else
            {
                isWaitingForConfirm = false;
                if (confirmPromptUI != null) confirmPromptUI.SetActive(false);
                LogAndNext(selectedColor); // Still logs "Orange" / "Purple" in English
            }
        }
    }

    public void SelectOrange()
    {
        pendingSelection = "Orange";
        VRControllerHighlighter.Instance?.HighlightControls(rightStick: true, rightA: true);
        Debug.Log("[RESEARCH] Orange selected. Press A/X or Enter to confirm.");
    }

    public void SelectPurple()
    {
        pendingSelection = "Purple";
        VRControllerHighlighter.Instance?.HighlightControls(rightStick: true, rightA: true);
        Debug.Log("[RESEARCH] Purple selected. Press A/X or Enter to confirm.");
    }

    private void LogAndNext(string selectedColor)
    {
        if (currentTaskIndex >= tasks.Count) return;

        Vector3 userPos = Camera.main.transform.position;
        Vector3 posA = currentBarA.transform.position;
        Vector3 posB = currentBarB.transform.position;

        userPos.y = 0; posA.y = 0; posB.y = 0;

        float distA = Vector3.Distance(userPos, posA);
        float distB = Vector3.Distance(userPos, posB);

        string closerColor = (distA < distB) ? "Orange" : "Purple";
        bool isCorrect = (selectedColor == closerColor);
        string grade = isCorrect ? "CORRECT" : "INCORRECT";

        Debug.Log($"[RESULT - DISTANCE] Pair: {currentBarA.gameObject.name} vs {currentBarB.gameObject.name} | User chose: {selectedColor} | Grade: {grade} | Actual Distances -> Orange: {distA:F1}m, Purple: {distB:F1}m");

        // Log BEFORE advancing to the next task
        float duration = Time.time - taskStartTime;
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
                "DistanceComparison",
                currentTaskIndex + 1,
                $"{currentBarA.gameObject.name}_vs_{currentBarB.gameObject.name}",
                duration,
                isCorrect ? "True" : "False",
                "N/A",
                "N/A",
                didScale,
                scaleDuration,
                multiplier
            );
        }

        // Now advance to the next task
        currentTaskIndex++;
        ShowCurrentTask();
    }

    private void UpdateArrowPositions()
    {
        float adjustedHeight = arrowHeightOffset * VRBarScaleMode.currentScaleMultiplier;
        if (arrowA != null && currentBarA != null)
            arrowA.transform.position = currentBarA.transform.position + (Vector3.up * adjustedHeight);
        if (arrowB != null && currentBarB != null)
            arrowB.transform.position = currentBarB.transform.position + (Vector3.up * adjustedHeight);
    }
}