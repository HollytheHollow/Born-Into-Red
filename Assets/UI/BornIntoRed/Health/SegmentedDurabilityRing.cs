using UnityEngine;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class SegmentedDurabilityRing : UnityEngine.UI.MaskableGraphic
{
    [Header("Ring Shape")]
    [SerializeField, Range(0.05f, 0.95f)] private float radiusRatio = 0.8541667f;
    [SerializeField, Range(0.01f, 0.9f)] private float thicknessRatio = 0.0833333f;
    [SerializeField, Range(0f, 0.8f)] private float gapRatio = 0.15f;
    [Header("Durability Colors")]
    [SerializeField] private Color remainingColor = new Color(0.84f, 0.07f, 0.12f, 1f);
    [SerializeField] private Color depletedColor = new Color(0.22f, 0.025f, 0.04f, 1f);

    private int current;
    private int maximum;
    private bool unlimited = true;
    public int RemainingSegments => current;
    public int SegmentCount => maximum;

    public void SetDurability(int remaining, int capacity, bool isUnlimited)
    {
        int validMaximum = Mathf.Max(0, capacity);
        int validCurrent = Mathf.Clamp(remaining, 0, validMaximum);
        if (current == validCurrent && maximum == validMaximum && unlimited == isUnlimited) return;
        current = validCurrent;
        maximum = validMaximum;
        unlimited = isUnlimited;
        SetVerticesDirty();
    }

    protected override void OnEnable()
    {
        raycastTarget = false;
        base.OnEnable();
    }

    protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper vertices)
    {
        vertices.Clear();
        if (unlimited || maximum <= 0) return;
        Rect rect = rectTransform.rect;
        float halfSize = Mathf.Min(rect.width, rect.height) * 0.5f;
        if (float.IsNaN(halfSize) || float.IsInfinity(halfSize) || halfSize <= 0f) return;
        float outer = halfSize * Mathf.Clamp(radiusRatio, 0.05f, 0.95f);
        float inner = Mathf.Max(0.01f, outer - halfSize * Mathf.Clamp(thicknessRatio, 0.01f, 0.9f));
        if (inner >= outer) return;
        float anglePerSegment = 360f / maximum;
        float gap = anglePerSegment * Mathf.Clamp(gapRatio, 0f, 0.8f);
        int slices = Mathf.Clamp(Mathf.CeilToInt((anglePerSegment - gap) / 3f), 1, 120);
        // Respect uGUI's 16-bit vertex budget for unusually large authoring values.
        if ((long)maximum * slices * 4 > 65000) return;
        Vector2 center = rect.center;
        for (int segment = 0; segment < maximum; segment++)
        {
            Color tint = (segment < current ? remainingColor : depletedColor) * color;
            float start = 90f - segment * anglePerSegment - gap * 0.5f;
            float span = anglePerSegment - gap;
            for (int slice = 0; slice < slices; slice++)
            {
                float a = (start - span * slice / slices) * Mathf.Deg2Rad;
                float b = (start - span * (slice + 1) / slices) * Mathf.Deg2Rad;
                Vector2 directionA = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 directionB = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                int index = vertices.currentVertCount;
                vertices.AddVert(center + directionA * inner, tint, Vector2.zero);
                vertices.AddVert(center + directionA * outer, tint, Vector2.zero);
                vertices.AddVert(center + directionB * outer, tint, Vector2.zero);
                vertices.AddVert(center + directionB * inner, tint, Vector2.zero);
                vertices.AddTriangle(index, index + 1, index + 2);
                vertices.AddTriangle(index + 2, index + 3, index);
            }
        }
    }
}
