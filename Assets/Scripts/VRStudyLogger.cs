using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

public class VRStudyLogger : MonoBehaviour
{
    public static VRStudyLogger Instance { get; private set; }

    [Header("Export Settings")]
    public string assetsSubfolder = "StudyResults"; // Saves to Assets/StudyResults/

    [Header("Session Info (Read-Only)")]
    public string participantID;

    private float totalTimeWithTutorials = 0f;
    private float totalTimeWithoutTutorials = 0f;
    private List<string> csvRows = new List<string>();


    void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }

        // Generates a unique ID on start (e.g., P_20261129_165210_A3F1)
        string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string shortGuid = Guid.NewGuid().ToString("N").Substring(0, 4).ToUpper();
        participantID = $"P_{timestamp}_{shortGuid}";

        // CSV Header
        csvRows.Add("ParticipantID;Section;TaskType;TaskNumber;TargetInfo;DurationSec;IsCorrect;ValueError;AbsValueError;DidScale;ScaleDurationSec;FinalScaleMultiplier");

        Debug.Log($"[LOGGER] Session started. Participant ID: {participantID}");
    }

    public void LogTask(
        string sectionName,
        bool isTutorial,
        string taskType,
        int taskNumber,
        string targetInfo,
        float durationSec,
        string isCorrect,       // "True", "False", or "N/A"
        string valueError,      // Signed error (Guessed - Real) or "N/A"
        string absValueError,   // Absolute error |Guessed - Real| or "N/A"
        bool didScale,
        float scaleDurationSec,
        float finalScaleMultiplier)
    {
        totalTimeWithTutorials += durationSec;
        if (!isTutorial)
        {
            totalTimeWithoutTutorials += durationSec;
        }

        string row = string.Join(";",
            participantID,
            sectionName,
            taskType,
            taskNumber.ToString(),
            targetInfo,
            durationSec.ToString("F2", CultureInfo.InvariantCulture),
            isCorrect,
            valueError,
            absValueError,
            didScale ? "True" : "False",
            scaleDurationSec.ToString("F2", CultureInfo.InvariantCulture),
            finalScaleMultiplier.ToString("F2", CultureInfo.InvariantCulture)
        );

        csvRows.Add(row);
        Debug.Log($"[LOGGER] Logged: {sectionName} | {taskType} #{taskNumber} | {durationSec:F2}s");
    }

    public void ExportCSV()
    {
        StringBuilder sb = new StringBuilder();
        foreach (string row in csvRows)
        {
            sb.AppendLine(row);
        }

        // Conclusion / Summary block at the bottom of the CSV
        float tutorialOnlyTime = totalTimeWithTutorials - totalTimeWithoutTutorials;
        sb.AppendLine("");
        sb.AppendLine("SUMMARY;Value (Seconds)");
        sb.AppendLine($"TotalTimeWithTutorials;{totalTimeWithTutorials.ToString("F2", CultureInfo.InvariantCulture)}");
        sb.AppendLine($"TotalTimeWithoutTutorials;{totalTimeWithoutTutorials.ToString("F2", CultureInfo.InvariantCulture)}");
        sb.AppendLine($"TutorialAndMiniTutorialTime;{tutorialOnlyTime.ToString("F2", CultureInfo.InvariantCulture)}");

        // Save to Assets/<assetsSubfolder> in Editor (falls back to persistentDataPath on Quest APK builds)
        string folderPath;
        #if UNITY_EDITOR
                folderPath = Path.Combine(Application.dataPath, assetsSubfolder);
        #else
                folderPath = Path.Combine(Application.persistentDataPath, assetsSubfolder);
        #endif

                if (!Directory.Exists(folderPath))
                {
                    Directory.CreateDirectory(folderPath);
                }

                string filePath = Path.Combine(folderPath, $"{participantID}.csv");
                File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);

                Debug.Log($"[LOGGER] Saved study results to: {filePath}");

        #if UNITY_EDITOR
                UnityEditor.AssetDatabase.Refresh(); // Immediately shows the new CSV inside Unity's Project window
        #endif
    }
}