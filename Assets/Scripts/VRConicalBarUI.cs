using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;

public class VRConicalBarUI : MonoBehaviour
{
    [Header("Connections")]
    public CSVBarManager barManager;
    public Transform userStartReference;      // Optional: drag XR Origin or leave empty for Camera.main
    public RectTransform worldSpaceCanvas;    // World Space Canvas (Scale: 0.001, 0.001, 0.001)
    public RectTransform barUIPrefab;         // Simple UI Image prefab (Center anchor preset)

    [Header("Cone Shape Around User (Meters & Degrees)")]
    public float bottomRadius = 1.2f;
    public float heightOffset = -0.45f;
    public float coneSlopeLength = 0.45f;
    [Range(0f, 80f)]
    public float coneTiltAngle = 40f;

    [Header("2D Bar Appearance (Meters & Scale)")]
    public float barWidthMeters = 0.03f;
    public float maxBarHeightMeters = 0.35f;  // Height of a 100% bar
    public float maxPercentage = 100f;        // Set to 100 if CSV uses 0-100, or 1 if CSV uses 0.0-1.0
    public Color defaultBarColor = new Color(0.2f, 0.7f, 1f, 0.9f);

    [Header("Optional Conical Backdrop")]
    public bool generateConeBackdrop = true;
    public Material backdropMaterial;

    [Header("Percentage Reference Rings")]
    public bool showPercentageLines = true;
    public float[] percentageLevels = { 25f, 50f, 75f, 100f };
    public Material percentageLineMaterial;          // Assign a URP Unlit (Transparent) material
    public Color percentageLineColor = new Color(1f, 1f, 1f, 0.6f);
    public float percentageLineWidth = 0.0025f;      // Thickness in meters (2.5 mm)

    public bool showMinorRings = true;
    public float minorRingStep = 5f;                 // Draws a ring every 5%
    public float minorLineWidth = 0.001f;            // Thinner than major lines (1 mm vs 2.5 mm)
    public Color minorLineColor = new Color(1f, 1f, 1f, 0.25f);

    public float ringInwardOffset = 0.002f;          // Keeps rings slightly in front of the backdrop



    public bool showPercentageLabels = true;
    public int labelRepeatCount = 4;            // 4 = every 90 degrees around the cone
    public float labelFontSize = 18f;           // In Canvas units (at 0.001 scale, ~1.8 cm tall)
    public Color labelColor = Color.white;
    public TMP_FontAsset labelFont;             // Optional: leave empty for default TMP font

    [Header("Connector Lines to 3D Bars")]
    public bool showConnectorLines = true;
    public Material lineMaterial;                 // Assign a URP Unlit (Transparent) material
    public Color lineColor = new Color(1f, 1f, 1f, 0.35f);
    public float lineStartWidth = 0.002f;         // Thickness at the UI bar (2 mm)
    public float farWidthPerMeter = 0.0015f;      // Scales end thickness by distance so distant lines stay visible
    public bool connectToTopOf3DBar = true;
    public Color lineHighlightColor = Color.yellow;
    public float lineHighlightWidthMultiplier = 2.5f;
    public float valueDepthOffsetMeters = 0.005f; // Pushes shorter bars up to 5 mm closer to the user

    private Vector3 coneCenter;
    private void OnBarHoverEnter(ConicalBarEntry entry) => SetLineHighlight(entry, true);
    private void OnBarHoverExit(ConicalBarEntry entry) => SetLineHighlight(entry, false);

    private class ConicalBarEntry
    {
        public BarData bar;
        public RectTransform rect;
        public Image image;
        public LineRenderer line;
        public Vector3 azimuthDir;
        public float lastValue = -1f;
        public bool isHovered = false;
    }

    private readonly List<ConicalBarEntry> barEntries = new List<ConicalBarEntry>();
    private readonly Dictionary<string, Image> uiBarsByName = new Dictionary<string, Image>();
    private float canvasScale = 0.001f;

    void Start()
    {
        Invoke(nameof(BuildConicalUI), 1.5f);
    }

    public void BuildConicalUI()
    {
        if (barManager == null || barManager.allBars == null || barManager.allBars.Count == 0)
        {
            Debug.LogWarning("[CONICAL UI] No bars found in CSVBarManager yet. Retrying...");
            Invoke(nameof(BuildConicalUI), 1.0f);
            return;
        }

        Transform originRef = userStartReference != null ? userStartReference : Camera.main.transform;
        coneCenter = new Vector3(
            originRef.position.x,
            originRef.position.y + heightOffset,
            originRef.position.z
        );

        if (generateConeBackdrop)
        {
            CreateConeBackdropMesh(coneCenter);
        }

        if (showPercentageLines)
        {
            CreatePercentageRings(coneCenter);
        }

        canvasScale = worldSpaceCanvas.lossyScale.x;
        if (canvasScale <= 0f) canvasScale = 0.001f;

        foreach (BarData bar in barManager.allBars)
        {
            if (bar == null) continue;

            Vector3 toBar = bar.transform.position - coneCenter;
            toBar.y = 0f;
            if (toBar.sqrMagnitude < 0.0001f) continue;

            Vector3 azimuthDir = toBar.normalized;

            RectTransform barRect = Instantiate(barUIPrefab, worldSpaceCanvas);
            barRect.gameObject.name = "UI_Bar_" + bar.gameObject.name;
            barRect.pivot = new Vector2(0.5f, 0f);
            barRect.position = coneCenter + azimuthDir * (bottomRadius + 0.001f);

            Quaternion faceInward = Quaternion.LookRotation(azimuthDir, Vector3.up);
            barRect.rotation = faceInward * Quaternion.Euler(coneTiltAngle, 0f, 0f);

            Image img = barRect.GetComponent<Image>();
            if (img != null)
            {
                img.color = defaultBarColor;
                img.raycastTarget = true;
                uiBarsByName[bar.gameObject.name.ToLower()] = img;
            }

            ConicalBarEntry entry = new ConicalBarEntry
            {
                bar = bar,
                rect = barRect,
                image = img,
                azimuthDir = azimuthDir
            };

            barEntries.Add(entry);
            ApplyBarHeight(entry, GetBarPercentage(bar));

            if (showConnectorLines)
            {
                entry.line = CreateConnectorLine(bar.gameObject.name);
                UpdateConnectorLine(entry);
            }


            ConicalBarHover hover = barRect.gameObject.AddComponent<ConicalBarHover>();
            hover.Init(this, entry);
            ApplyBarHeight(entry, GetBarPercentage(bar));

            
        }

        SortBarsByValue();
    }

    void Update()
    {
        bool anyChanged = false;
        for (int i = 0; i < barEntries.Count; i++)
        {
            ConicalBarEntry entry = barEntries[i];
            if (entry.bar == null || entry.rect == null) continue;

            float currentVal = GetBarPercentage(entry.bar);
            if (!Mathf.Approximately(currentVal, entry.lastValue))
            {
                ApplyBarHeight(entry, currentVal);
                anyChanged = true;
            }
        }

        if (anyChanged) SortBarsByValue();
    }

    private float GetBarPercentage(BarData bar)
    {
        // REPLACE 'currentValue' with the exact float variable name in your BarData.cs
        return bar.currentValue;
    }

    private void ApplyBarHeight(ConicalBarEntry entry, float rawValue)
    {
        entry.lastValue = rawValue;
        float normalizedHeight = Mathf.Clamp01(rawValue / maxPercentage);
        float heightMeters = normalizedHeight * maxBarHeightMeters;

        entry.rect.sizeDelta = new Vector2(barWidthMeters / canvasScale, heightMeters / canvasScale);

        if (entry.line != null) UpdateConnectorLine(entry);
    }

    public void HighlightBar(string barName, Color highlightColor)
    {
        if (string.IsNullOrEmpty(barName)) return;
        if (uiBarsByName.TryGetValue(barName.ToLower(), out Image img))
        {
            img.color = highlightColor;
        }
    }

    public void ResetAllBarColors()
    {
        foreach (var img in uiBarsByName.Values)
        {
            if (img != null) img.color = defaultBarColor;
        }
    }

    private void CreateConeBackdropMesh(Vector3 center)
    {
        GameObject coneObj = new GameObject("Conical_UI_Backdrop");
        coneObj.transform.position = center;

        MeshFilter mf = coneObj.AddComponent<MeshFilter>();
        MeshRenderer mr = coneObj.AddComponent<MeshRenderer>();
        if (backdropMaterial != null) mr.material = backdropMaterial;

        int segments = 72;
        float tiltRad = coneTiltAngle * Mathf.Deg2Rad;
        float topRadius = bottomRadius + Mathf.Sin(tiltRad) * coneSlopeLength;
        float topY = Mathf.Cos(tiltRad) * coneSlopeLength;

        Vector3[] vertices = new Vector3[(segments + 1) * 2];
        int[] triangles = new int[segments * 6];

        for (int i = 0; i <= segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            float sin = Mathf.Sin(angle);
            float cos = Mathf.Cos(angle);

            vertices[i * 2] = new Vector3(sin * bottomRadius, 0f, cos * bottomRadius);
            vertices[i * 2 + 1] = new Vector3(sin * topRadius, topY, cos * topRadius);

            if (i < segments)
            {
                int v = i * 2;
                int t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 3;

                triangles[t + 3] = v;
                triangles[t + 4] = v + 3;
                triangles[t + 5] = v + 2;
            }
        }

        Mesh mesh = new Mesh();
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mf.mesh = mesh;
    }

    private LineRenderer CreateConnectorLine(string barName)
    {
        GameObject lineObj = new GameObject("ConnectorLine_" + barName);
        lineObj.transform.SetParent(transform, false);

        LineRenderer lr = lineObj.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.useWorldSpace = true;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;

        if (lineMaterial != null)
            lr.material = lineMaterial;
        else
            lr.material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));

        lr.startColor = lineColor;
        lr.endColor = lineColor;
        return lr;
    }

    private void UpdateConnectorLine(ConicalBarEntry entry)
    {
        // Start at the top-center of the 2D UI bar
        Vector3 startPos = entry.rect.TransformPoint(new Vector3(0f, entry.rect.sizeDelta.y, 0f));

        // End at the top (or base) of the 3D bar
        Vector3 endPos = entry.bar.transform.position;
        if (connectToTopOf3DBar)
        {
            Renderer r = entry.bar.GetComponent<Renderer>();
            if (r != null) endPos = new Vector3(r.bounds.center.x, r.bounds.max.y, r.bounds.center.z);
        }

        float distance = Vector3.Distance(startPos, endPos);
        entry.line.startWidth = lineStartWidth;
        entry.line.endWidth = Mathf.Max(lineStartWidth, distance * farWidthPerMeter);

        entry.line.SetPosition(0, startPos);
        entry.line.SetPosition(1, endPos);

        float widthMult = entry.isHovered ? lineHighlightWidthMultiplier : 1f;
        entry.line.startWidth = lineStartWidth * widthMult;
        entry.line.endWidth = Mathf.Max(lineStartWidth, distance * farWidthPerMeter) * widthMult;
    }

    private void CreatePercentageRings(Vector3 center)
    {
        GameObject ringsParent = new GameObject("Conical_UI_PercentageRings");
        ringsParent.transform.SetParent(transform, false);

        int segments = 72;
        float tiltRad = coneTiltAngle * Mathf.Deg2Rad;

        // 1. Draw major rings (25%, 50%, 75%, 100%) with labels
        foreach (float pct in percentageLevels)
        {
            DrawRing(ringsParent.transform, center, segments, tiltRad, pct, percentageLineWidth, percentageLineColor, showPercentageLabels);
        }

        // 2. Draw thinner minor rings every 5%, skipping any that overlap a major ring
        if (showMinorRings && minorRingStep > 0f)
        {
            for (float pct = minorRingStep; pct <= maxPercentage + 0.001f; pct += minorRingStep)
            {
                bool isMajor = false;
                foreach (float majorPct in percentageLevels)
                {
                    if (Mathf.Approximately(pct, majorPct))
                    {
                        isMajor = true;
                        break;
                    }
                }

                if (!isMajor)
                {
                    DrawRing(ringsParent.transform, center, segments, tiltRad, pct, minorLineWidth, minorLineColor, false);
                }
            }
        }
    }

    private void DrawRing(Transform parent, Vector3 center, int segments, float tiltRad, float pct, float width, Color color, bool addLabels)
    {
        float normalized = Mathf.Clamp01(pct / maxPercentage);
        float slopeDist = maxBarHeightMeters * normalized;

        float ringRadius = (bottomRadius - ringInwardOffset) + Mathf.Sin(tiltRad) * slopeDist;
        float ringY = center.y + Mathf.Cos(tiltRad) * slopeDist;

        GameObject ringObj = new GameObject($"Ring_{pct}pct");
        ringObj.transform.SetParent(parent, false);

        LineRenderer lr = ringObj.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = true;
        lr.positionCount = segments;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;

        lr.material = percentageLineMaterial != null
            ? percentageLineMaterial
            : new Material(Shader.Find("Universal Render Pipeline/Unlit"));

        lr.startColor = color;
        lr.endColor = color;

        for (int i = 0; i < segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            Vector3 pos = new Vector3(
                center.x + Mathf.Sin(angle) * ringRadius,
                ringY,
                center.z + Mathf.Cos(angle) * ringRadius
            );
            lr.SetPosition(i, pos);
        }

        if (addLabels && worldSpaceCanvas != null && labelRepeatCount > 0)
        {
            CreateRingLabels(center, ringRadius, ringY, pct);
        }
    }

    private void CreateRingLabels(Vector3 center, float ringRadius, float ringY, float pct)
    {
        float labelRadius = ringRadius - 0.003f; // Slightly in front of the ring to prevent z-fighting

        for (int j = 0; j < labelRepeatCount; j++)
        {
            float angle = (j / (float)labelRepeatCount) * Mathf.PI * 2f;
            Vector3 azimuthDir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));

            GameObject labelObj = new GameObject($"Label_{pct}pct_{j}");
            RectTransform rt = labelObj.AddComponent<RectTransform>();
            rt.SetParent(worldSpaceCanvas, false);

            rt.sizeDelta = new Vector2(80f, 30f);
            rt.position = new Vector3(
                center.x + azimuthDir.x * labelRadius,
                ringY,
                center.z + azimuthDir.z * labelRadius
            );
            rt.rotation = Quaternion.LookRotation(azimuthDir, Vector3.up) * Quaternion.Euler(coneTiltAngle, 0f, 0f);

            TextMeshProUGUI tmp = labelObj.AddComponent<TextMeshProUGUI>();
            tmp.text = $"{Mathf.RoundToInt(pct)} %";
            tmp.fontSize = labelFontSize;
            tmp.color = labelColor;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            if (labelFont != null) tmp.font = labelFont;
        }
    }

    private void SortBarsByValue()
    {
        // Sort descending: highest value first (drawn behind), lowest value last (drawn in front)
        barEntries.Sort((a, b) => b.lastValue.CompareTo(a.lastValue));

        for (int i = 0; i < barEntries.Count; i++)
        {
            ConicalBarEntry entry = barEntries[i];
            if (entry.rect == null) continue;

            // 1. UI draw order
            entry.rect.SetSiblingIndex(i);

            // 2. Tiny 3D radial offset so shorter bars sit slightly closer to the user
            float normalized = Mathf.Clamp01(entry.lastValue / maxPercentage);
            float closerOffset = (1f - normalized) * valueDepthOffsetMeters;

            if (entry.line != null) UpdateConnectorLine(entry);
        }
    }

    private void SetLineHighlight(ConicalBarEntry entry, bool highlighted)
    {
        if (entry == null || entry.line == null) return;
        entry.isHovered = highlighted;

        Color targetColor = highlighted ? lineHighlightColor : lineColor;
        entry.line.startColor = targetColor;
        entry.line.endColor = targetColor;

        UpdateConnectorLine(entry);
    }

    
}

public class ConicalBarHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private VRConicalBarUI uiManager;
    private object barEntry; // Uses VRConicalBarUI's internal entry

    public void Init(VRConicalBarUI manager, object entry)
    {
        uiManager = manager;
        barEntry = entry;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        uiManager?.SendMessage("OnBarHoverEnter", barEntry, SendMessageOptions.DontRequireReceiver);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        uiManager?.SendMessage("OnBarHoverExit", barEntry, SendMessageOptions.DontRequireReceiver);
    }
}