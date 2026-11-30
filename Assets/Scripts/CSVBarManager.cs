using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI; 
using TMPro; 

public class CSVBarManager : MonoBehaviour
{
    [Header("CSV Data File")]
    public TextAsset csvFile;

    [Header("Parent Asset")]
    public GameObject grafy;

    [Header("Dataset Rules (Remember: Column 1 is 0)")]
    public int dataset1Column = 9;
    public int dataset2Column = 10;
    public int dataset3Column = 11;
    public bool isDataset1Percentage = false;
    public bool isDataset2Percentage = true;
    public bool isDataset3Percentage = true;

    [Header("UI Legend")]
    public RawImage legendColorBar;
    public TextMeshProUGUI minValueText;
    public TextMeshProUGUI maxValueText;
    public Color minColor = new Color(0.65f, 0.3f, 1.0f); 
    public Color maxColor = new Color(0.0f, 0.0f, 0.45f); 

    [Header("Bar References")]
    public List<BarData> allBars = new List<BarData>();

    void Start()
    {
        if (legendColorBar != null)
        {
            Texture2D gradTex = new Texture2D(1, 2);
            gradTex.wrapMode = TextureWrapMode.Clamp;
            gradTex.SetPixel(0, 0, minColor);
            gradTex.SetPixel(0, 1, maxColor);
            gradTex.Apply();
            legendColorBar.texture = gradTex;
        }

        GameObject liveGrafy = GameObject.Find("grafy");
        GameObject liveBuildings = GameObject.Find("City_Buildings"); 
        
        if (liveGrafy != null)
        {
            foreach (Transform child in liveGrafy.transform)
            {
                BarData bd = child.GetComponent<BarData>();
                if (bd != null)
                {
                    allBars.Add(bd);
                    string searchName = child.name.Trim();
                    if (liveBuildings != null)
                    {
                        foreach (Transform bChild in liveBuildings.transform)
                        {
                            if (bChild.name.Trim().Equals(searchName, StringComparison.OrdinalIgnoreCase))
                            {
                                bd.buildingRenderers = bChild.GetComponentsInChildren<Renderer>();
                                break;
                            }
                        }
                    }
                }
            }
        }
        LoadDataset(1);
    }

    public void LoadDataset(int datasetIndex)
    {
        if (csvFile == null) return;
        string[] lines = csvFile.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

        float minVal = float.MaxValue;
        float maxVal = float.MinValue;

        bool isPercentage = (datasetIndex == 1) ? isDataset1Percentage :
                            (datasetIndex == 2) ? isDataset2Percentage : isDataset3Percentage;

        int highestColumnNeeded = Mathf.Max(dataset1Column, Mathf.Max(dataset2Column, dataset3Column));

        for (int i = 1; i < lines.Length; i++)
        {
            string[] values = lines[i].Split(';');
            if (values.Length <= highestColumnNeeded) continue;

            string searchName = values[0].Trim().Replace("\uFEFF", "");

            if (!float.TryParse(values[dataset1Column].Trim().Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out float val1)) continue;
            if (!float.TryParse(values[dataset2Column].Trim().Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out float val2)) continue;
            if (!float.TryParse(values[dataset3Column].Trim().Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out float val3)) continue;

            BarData bar = allBars.Find(b => b.gameObject.name.Trim().Equals(searchName, StringComparison.OrdinalIgnoreCase));

            if (bar != null)
            {
                bar.dataset1Value = val1;
                bar.dataset2Value = val2;
                bar.dataset3Value = val3;

                float activeVal = (datasetIndex == 1) ? val1 : (datasetIndex == 2) ? val2 : val3;
                if (activeVal < minVal) minVal = activeVal;
                if (activeVal > maxVal) maxVal = activeVal;
            }
        }

        if (isPercentage)
        {
            minVal = 0f;
            maxVal = 100f;
        }

        if (minValueText != null) minValueText.text = isPercentage ? "0 %" : minVal.ToString("N0");
        if (maxValueText != null) maxValueText.text = isPercentage ? "100 %" : maxVal.ToString("N0");

        foreach (BarData bar in allBars)
        {
            float activeVal = (datasetIndex == 1) ? bar.dataset1Value :
                            (datasetIndex == 2) ? bar.dataset2Value : bar.dataset3Value;

            bar.currentValue = isPercentage ? activeVal : Mathf.InverseLerp(minVal, maxVal, activeVal) * 100f;
            bar.SetHeightRelative(datasetIndex, minVal, maxVal, isPercentage);
        }
    }
}