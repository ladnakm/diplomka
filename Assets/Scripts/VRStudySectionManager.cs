using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using System.Collections.Generic;

public class VRStudySectionManager : MonoBehaviour
{
    [Header("Scale Mini-Tutorial UI")]
    public GameObject scaleTutorialCanvas;
    public GameObject proceedToSection3Prompt; // New text/panel asking user to confirm & proceed
    private float miniTutorialStartTime;

    [Header("Section Intro UI")]
    public GameObject sectionIntroCanvas;
    public TextMeshProUGUI sectionIntroText;
    private int ignoreInputFrame = -1;

    [TextArea(3, 6)]
    public string tutorialIntroText = "Welcome to the Tutorial.\nYou will practice all three tasks.\n\nPress A / X to begin.";
    [TextArea(3, 6)]
    public string section1IntroText = "Section 1\nBuildings are neutral grey.\n\nPress A / X to begin.";
    [TextArea(3, 6)]
    public string section2IntroText = "Section 2\nBuildings now match the bar colors.\n\nPress A / X to begin.";
    [TextArea(3, 6)]
    public string section3IntroText = "Section 3\nYou can now press B / Y anytime to scale bar heights.\n\nPress A / X to begin.";
    [TextArea(3, 6)]
    public string studyFinishedText = "Testovanie je ukonËenÈ.\nœakujeme za vaöu ˙Ëasù!\n\nMÙûete si zloûiù VR okuliare.";

    [Header("Tutorial Per-Task Explanations")]
    [TextArea(3, 6)]
    public string tutorialTask1Text = "Task 1: Value Guessing\nUse the joystick to estimate the percentage of the yellow-highlighted bar.\n\nPress A / X to start.";
    [TextArea(3, 6)]
    public string tutorialTask2Text = "Task 2: Bar Comparison\nChoose which of the two highlighted bars is taller.\n\nPress A / X to start.";
    [TextArea(3, 6)]
    public string tutorialTask3Text = "Task 3: Distance Comparison\nChoose which highlighted bar is closer to you.\n\nPress A / X to start.";

    private bool waitingForTaskIntroConfirm = false;
    private System.Action pendingTaskStartCallback;
    private int ignoreConfirmFrame = -1; 
    private bool section1Completed = false;

    private bool waitingForSectionIntroConfirm = false;

    [Header("VR Input - Confirm Proceed (A / X)")]
    public InputActionReference leftConfirmButton;  // X button
    public InputActionReference rightConfirmButton; // A button

    private bool waitingForSection3Confirm = false;

    [Header("System Connections")]
    public CSVBarManager barManager;
    public VRBarScaleMode scaleModeScript;
    public VRValueGuessTask guessTaskScript;

    [Header("Section 1 Building Color")]
    public Color neutralGreyColor = new Color(0.6f, 0.6f, 0.6f, 1f);

    [Header("Section 1 Qualitative Area Colors")]
    public Color[] qualitativeAreaColors = new Color[]
    {
        new Color(0.40f, 0.76f, 0.65f, 1f), // Teal
        new Color(0.99f, 0.55f, 0.38f, 1f), // Coral
        new Color(0.55f, 0.63f, 0.80f, 1f), // Periwinkle
        new Color(0.91f, 0.54f, 0.76f, 1f), // Pink
        new Color(0.65f, 0.85f, 0.33f, 1f), // Lime
        new Color(1.00f, 0.85f, 0.18f, 1f), // Yellow
        new Color(0.90f, 0.77f, 0.58f, 1f), // Sand
        new Color(0.70f, 0.70f, 0.70f, 1f)  // Light Grey
    };

    [Header("Status (Read-Only)")]
    public int currentSection = 0; // 0 = Tutorial, 1, 2, 3

    void OnEnable()
    {
        if (leftConfirmButton != null && leftConfirmButton.action != null) leftConfirmButton.action.Enable();
        if (rightConfirmButton != null && rightConfirmButton.action != null) rightConfirmButton.action.Enable();
    }

    void Start()
    {
        if (scaleTutorialCanvas != null) scaleTutorialCanvas.SetActive(false);
        if (proceedToSection3Prompt != null) proceedToSection3Prompt.SetActive(false);
        if (sectionIntroCanvas != null) sectionIntroCanvas.SetActive(false);
        Invoke(nameof(StartFirstSection), 2.0f);
    }

    void Update()
    {
        if (Time.frameCount == ignoreInputFrame) return;
        if (VRBarScaleMode.isScalingModeActive) return;
        if (Time.frameCount == ignoreConfirmFrame) return; // <-- Prevents accidental double-confirm

        bool confirmPressed = false;
        if (leftConfirmButton != null && leftConfirmButton.action != null && leftConfirmButton.action.WasPressedThisFrame())
            confirmPressed = true;
        if (rightConfirmButton != null && rightConfirmButton.action != null && rightConfirmButton.action.WasPressedThisFrame())
            confirmPressed = true;
        if (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame)
            confirmPressed = true;

        if (!confirmPressed) return;

        if (waitingForSection3Confirm)
        {
            ProceedToSection3();
            return;
        }

        if (waitingForSectionIntroConfirm)
        {
            BeginCurrentSectionTasks();
            return;
        }

        if (waitingForTaskIntroConfirm)
        {
            waitingForTaskIntroConfirm = false;
            if (sectionIntroCanvas != null) sectionIntroCanvas.SetActive(false);

            System.Action callback = pendingTaskStartCallback;
            pendingTaskStartCallback = null;
            callback?.Invoke();
            return;
        }
    }

    private void StartFirstSection()
    {
        StartSection(0); // Start with Tutorial
    }

    public void StartSection(int sectionNumber)
    {
        currentSection = sectionNumber;
        int datasetToLoad = (currentSection == 0) ? 2 : currentSection;

        string label = (currentSection == 0) ? "TUTORIAL (Section 0)" : $"SECTION {currentSection}";
        Debug.Log($"========== STARTING {label} (Dataset {datasetToLoad}) ==========");

        // 1. Load dataset (Tutorial uses Dataset 2; Sections 1-3 use Datasets 1-3)
        if (barManager != null)
        {
            barManager.LoadDataset(datasetToLoad);
        }

        // 2. Building Colors (Neighbor-aware qualitative in Section 1; Data-colored in Sections 2 & 3)
        bool useDataColors = (currentSection >= 2);
        if (barManager != null && barManager.allBars != null)
        {
            if (currentSection == 1 && qualitativeAreaColors != null && qualitativeAreaColors.Length > 0)
            {
                AssignNeighborAwareColors(barManager.allBars);
            }
            else
            {
                foreach (BarData bar in barManager.allBars)
                {
                    if (bar != null)
                        bar.SetBuildingColorMode(useDataColors, neutralGreyColor);
                }
            }
        }

        // 3. Keep scaling locked while reading the intro screen
        if (scaleModeScript != null)
        {
            scaleModeScript.allowScaling = false;
        }

        // 4. Show the intro text and wait for A / X confirmation
        ShowSectionIntro(currentSection);
    }

    private void ShowSectionIntro(int sectionNumber)
    {
        ignoreInputFrame = Time.frameCount;

        if (sectionIntroText != null)
        {
            if (sectionNumber == 0) sectionIntroText.text = tutorialIntroText;
            else if (sectionNumber == 1) sectionIntroText.text = section1IntroText;
            else if (sectionNumber == 2) sectionIntroText.text = section2IntroText;
            else sectionIntroText.text = section3IntroText;
        }

        if (sectionIntroCanvas != null)
            sectionIntroCanvas.SetActive(true);

        waitingForSectionIntroConfirm = true;
        VRControllerHighlighter.Instance?.HighlightControls(rightA: true);
    }

    private void BeginCurrentSectionTasks()
    {
        waitingForSectionIntroConfirm = false;
        VRControllerHighlighter.Instance?.SetPersistentLeftX(currentSection == 3);

        if (sectionIntroCanvas != null)
            sectionIntroCanvas.SetActive(false);

        if (scaleModeScript != null)
            scaleModeScript.allowScaling = (currentSection == 3);

        if (guessTaskScript != null)
        {
            ShowTutorialTaskIntro(1, () => guessTaskScript.StartGuessTasks(currentSection));
        }
    }

    public void ShowTutorialTaskIntro(int taskNumber, System.Action onConfirm)
    {
        // Only show per-task explanations during the Tutorial (Section 0)
        if (currentSection != 0)
        {
            onConfirm?.Invoke();
            return;
        }

        if (sectionIntroText != null)
        {
            if (taskNumber == 1) sectionIntroText.text = tutorialTask1Text;
            else if (taskNumber == 2) sectionIntroText.text = tutorialTask2Text;
            else sectionIntroText.text = tutorialTask3Text;
        }

        if (sectionIntroCanvas != null)
            sectionIntroCanvas.SetActive(true);

        pendingTaskStartCallback = onConfirm;
        waitingForTaskIntroConfirm = true;
        ignoreConfirmFrame = Time.frameCount;
        VRControllerHighlighter.Instance?.HighlightControls(rightA: true);
    }


    public void OnSectionComplete()
    {
        Debug.Log($"========== COMPLETED SECTION {currentSection} ==========");

        if (currentSection >= 1)
        {
            section1Completed = true;
            if (VRStudyLogger.Instance != null) VRStudyLogger.Instance.ExportCSV();
        }

        if (currentSection == 2)
        {
            StartScaleMiniTutorial();
        }
        else if (currentSection < 3)
        {
            StartSection(currentSection + 1);
        }
        else
        {
            Debug.Log("========== ALL SECTIONS COMPLETE! STUDY FINISHED ==========");
            if (scaleModeScript != null) scaleModeScript.allowScaling = false;
            VRControllerHighlighter.Instance?.ClearAllHighlights();

            if (sectionIntroText != null)
                sectionIntroText.text = studyFinishedText;
            if (sectionIntroCanvas != null)
                sectionIntroCanvas.SetActive(true);
        }
    }

    void OnApplicationQuit()
    {
        if (section1Completed && VRStudyLogger.Instance != null)
        {
            VRStudyLogger.Instance.ExportCSV();
        }
    }

    private void StartScaleMiniTutorial()
    {
        Debug.Log("========== STARTING SCALE MINI-TUTORIAL ==========");
        waitingForSection3Confirm = false;

        if (scaleTutorialCanvas != null)
            scaleTutorialCanvas.SetActive(true);
        if (proceedToSection3Prompt != null)
            proceedToSection3Prompt.SetActive(false); // Hidden until scaling is completed

        if (scaleModeScript != null)
            scaleModeScript.StartMiniTutorial(OnScaleMiniTutorialComplete);

        VRControllerHighlighter.Instance?.HighlightControls(leftX: true, leftStick: true);

        miniTutorialStartTime = Time.time;
    }

    private void OnScaleMiniTutorialComplete()
    {
        Debug.Log("========== SCALE MINI-TUTORIAL DONE - WAITING FOR CONFIRMATION ==========");

        // Stay on Dataset 2 and show the prompt asking to proceed to Section 3
        if (proceedToSection3Prompt != null)
            proceedToSection3Prompt.SetActive(true);

        waitingForSection3Confirm = true;
        VRControllerHighlighter.Instance?.HighlightControls(rightA: true);

        float miniTutDuration = Time.time - miniTutorialStartTime;
        bool didScale = false;
        float scaleDuration = 0f;
        float multiplier = 1f;
        if (scaleModeScript != null)
            scaleModeScript.ConsumeTaskScalingStats(out didScale, out scaleDuration, out multiplier);

        if (VRStudyLogger.Instance != null)
        {
            VRStudyLogger.Instance.LogTask(
                "MiniTutorial",
                true, // Marked as tutorial so it's excluded from TotalTimeWithoutTutorials
                "ScaleMiniTutorial",
                1,
                "AllBars",
                miniTutDuration,
                "True",
                "N/A",
                "N/A",
                didScale,
                scaleDuration,
                multiplier
            );
        }
    }

    private void ProceedToSection3()
    {
        waitingForSection3Confirm = false;

        if (proceedToSection3Prompt != null)
            proceedToSection3Prompt.SetActive(false);
        if (scaleTutorialCanvas != null)
            scaleTutorialCanvas.SetActive(false);

        // Reset bars and indicators back to default 1.0x before loading Dataset 3
        if (scaleModeScript != null)
            scaleModeScript.ResetScaleToDefault();

        StartSection(3);
    }

    private void AssignNeighborAwareColors(List<BarData> bars)
    {
        int count = bars.Count;
        int paletteSize = qualitativeAreaColors.Length;
        int[] assignedColorIndex = new int[count];
        for (int i = 0; i < count; i++) assignedColorIndex[i] = -1;

        // Check up to 6 nearest neighbors (keep this smaller than your palette size)
        int neighborsToCheck = Mathf.Min(6, paletteSize - 1);

        for (int i = 0; i < count; i++)
        {
            if (bars[i] == null) continue;

            // Find all already-colored bars and sort them by XZ distance to bar i
            List<int> coloredOthers = new List<int>();
            for (int j = 0; j < i; j++)
            {
                if (bars[j] != null) coloredOthers.Add(j);
            }

            Vector3 posI = bars[i].transform.position;
            coloredOthers.Sort((a, b) =>
            {
                float distA = Vector2.SqrMagnitude(new Vector2(bars[a].transform.position.x - posI.x, bars[a].transform.position.z - posI.z));
                float distB = Vector2.SqrMagnitude(new Vector2(bars[b].transform.position.x - posI.x, bars[b].transform.position.z - posI.z));
                return distA.CompareTo(distB);
            });

            // Mark colors used by the closest neighbors as forbidden
            HashSet<int> usedByNeighbors = new HashSet<int>();
            int limit = Mathf.Min(neighborsToCheck, coloredOthers.Count);
            for (int n = 0; n < limit; n++)
            {
                usedByNeighbors.Add(assignedColorIndex[coloredOthers[n]]);
            }

            // Pick the first color in the palette not used by any close neighbor
            int chosenColor = 0;
            for (int c = 0; c < paletteSize; c++)
            {
                if (!usedByNeighbors.Contains(c))
                {
                    chosenColor = c;
                    break;
                }
            }

            assignedColorIndex[i] = chosenColor;
            bars[i].SetBuildingColorMode(false, qualitativeAreaColors[chosenColor]);
        }
    }

}