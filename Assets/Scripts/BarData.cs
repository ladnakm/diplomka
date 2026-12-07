using UnityEngine;

public class BarData : MonoBehaviour
{
    private Color lastDataColor;

    private float baseRemainingHeight = 0f;

    [Header("Current Bar Value")]
    public float currentValue; // Stores the currently active percentage (0-100)

    [Header("Bar Attributes")]
    public string categoryName;
    
    [Header("Raw Data")]
    public float dataset1Value;
    public float dataset2Value;
    public float dataset3Value;

    [Header("Visual Settings")]
    public float minVisualHeight = 20f; 
    public float maxVisualHeight = 150f;

    [Header("Color Scale")]
    public Color minColor = new Color(0.65f, 0.83f, 1.0f);
    public Color maxColor = new Color(0.0f, 0.0f, 0.45f);

    [Header("Connected Buildings")]
    public Renderer[] buildingRenderers;

    [Header("Semi-Transparent Cap")]
    public Transform transparentBar; // Must be a sibling (NOT a child of this solid bar)

    public void SetHeightRelative(int datasetIndex, float currentDataMin, float currentDataMax, bool isPercentage)
    {
        float rawValue = 0f;
        

        if (datasetIndex == 1) rawValue = dataset1Value;
        else if (datasetIndex == 2) rawValue = dataset2Value;
        else if (datasetIndex == 3) rawValue = dataset3Value;

        float normalizedValue = 0f;
        float finalHeight = 0f;

        if (isPercentage)
        {
            // ABSOLUTE PROPORTIONAL SCALING (Perfect for guessing)
            // Assumes CSV values are written from 0 to 100 (e.g. 45.5 for 45.5%)
            normalizedValue = rawValue / 100f; 
            finalHeight = normalizedValue * maxVisualHeight; // 0% literally equals 0 height
        }
        else
        {
            // RELATIVE SCALING (Standard for population/density)
            float range = currentDataMax - currentDataMin;
            normalizedValue = (range == 0) ? 0 : (rawValue - currentDataMin) / range;
            finalHeight = minVisualHeight + (normalizedValue * (maxVisualHeight - minVisualHeight));
        }

        currentValue = normalizedValue * 100f;

        // Apply height
        transform.localScale = new Vector3(transform.localScale.x, transform.localScale.y, finalHeight);

        // Stack semi-transparent bar directly on top of the solid bar
        if (transparentBar != null)
        {
            float remainingHeight = Mathf.Max(0f, maxVisualHeight - finalHeight);
            transparentBar.gameObject.SetActive(remainingHeight > 0.01f);

            // Scale the transparent bar along the same local Z axis
            Vector3 tScale = transparentBar.localScale;
            transparentBar.localScale = new Vector3(tScale.x, tScale.y, remainingHeight);

            // Place its bottom flush with the exact top of the solid bar
            Bounds solidBounds = GetComponent<MeshRenderer>().bounds;
            transparentBar.position = new Vector3(
                transform.position.x,
                solidBounds.max.y,
                transform.position.z
            );
        }

        // Apply color
        Color finalColor = Color.Lerp(minColor, maxColor, normalizedValue);
        lastDataColor = finalColor;
        GetComponent<MeshRenderer>().material.color = finalColor;

        // Paint buildings
        if (buildingRenderers != null)
        {
            foreach (Renderer bldg in buildingRenderers)
            {
                if (bldg != null)
                {
                    foreach (Material mat in bldg.materials) mat.color = finalColor;
                }
            }
        }

        baseRemainingHeight = Mathf.Max(0f, maxVisualHeight - finalHeight);
        SyncTransparentBar(VRBarScaleMode.currentScaleMultiplier);
    }

    public void SetBuildingColorMode(bool useDataColor, Color neutralGrey)
    {
        Color targetColor = useDataColor ? lastDataColor : neutralGrey;
        if (buildingRenderers != null)
        {
            foreach (Renderer bldg in buildingRenderers)
            {
                if (bldg != null)
                {
                    foreach (Material mat in bldg.materials) mat.color = targetColor;
                }
            }
        }
    }

    public void SyncTransparentBar(float scaleMultiplier)
    {
        if (transparentBar == null) return;

        float scaledRemaining = baseRemainingHeight * scaleMultiplier;
        transparentBar.gameObject.SetActive(scaledRemaining > 0.01f);

        Vector3 tScale = transparentBar.localScale;
        transparentBar.localScale = new Vector3(tScale.x, tScale.y, scaledRemaining);

        // Snap bottom of transparent bar to the exact current top of the colored bar
        Bounds solidBounds = GetComponent<MeshRenderer>().bounds;
        transparentBar.position = new Vector3(
            transform.position.x,
            solidBounds.max.y,
            transform.position.z
        );
    }
}