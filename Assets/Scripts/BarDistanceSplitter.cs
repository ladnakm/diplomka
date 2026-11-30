using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

public class BarDistanceSplitter : MonoBehaviour
{
    [Header("References")]
    public Transform userStartReference; // Drag XR Origin or Main Camera
    public Transform grafyParent;        // Drag the 'grafy' GameObject containing all bars

    [Header("Options")]
    public bool ignoreHeightY = true;    // Measures flat horizontal (map) distance
    public bool exportToCSV = true;

    [ContextMenu("Calculate Near and Far Halves")]
    public void CalculateHalves()
    {
        if (userStartReference == null || grafyParent == null)
        {
            Debug.LogError("[SPLITTER] Assign both User Start Reference and Grafy Parent first.");
            return;
        }

        List<(string name, float distance)> barDistances = new List<(string, float)>();
        Vector3 startPos = userStartReference.position;

        foreach (Transform child in grafyParent)
        {
            if (child.GetComponent<BarData>() == null) continue;

            Vector3 barPos = child.position;
            if (ignoreHeightY)
            {
                barPos.y = startPos.y;
            }

            float dist = Vector3.Distance(startPos, barPos);
            barDistances.Add((child.name.Trim(), dist));
        }

        // Sort from closest to furthest
        barDistances.Sort((a, b) => a.distance.CompareTo(b.distance));

        int halfCount = barDistances.Count / 2;
        StringBuilder consoleLog = new StringBuilder();
        StringBuilder csv = new StringBuilder();

        csv.AppendLine("BarName;DistanceMeters;Half");
        consoleLog.AppendLine($"=== TOTAL BARS: {barDistances.Count} (Split at index {halfCount}) ===\n");

        consoleLog.AppendLine("--- NEAR HALF (Closer to User) ---");
        for (int i = 0; i < halfCount; i++)
        {
            var item = barDistances[i];
            consoleLog.AppendLine($"{i + 1}. {item.name} ({item.distance:F2} m)");
            csv.AppendLine($"{item.name};{item.distance:F2};Near");
        }

        consoleLog.AppendLine("\n--- FAR HALF (Further from User) ---");
        for (int i = halfCount; i < barDistances.Count; i++)
        {
            var item = barDistances[i];
            consoleLog.AppendLine($"{i + 1}. {item.name} ({item.distance:F2} m)");
            csv.AppendLine($"{item.name};{item.distance:F2};Far");
        }

        Debug.Log(consoleLog.ToString());

        if (exportToCSV)
        {
            string filePath = Path.Combine(Application.dataPath, "..", "Bar_Distance_Halves.csv");
            File.WriteAllText(filePath, csv.ToString(), Encoding.UTF8);
            Debug.Log($"[SPLITTER] Saved CSV to: {Path.GetFullPath(filePath)}");
        }
    }
}