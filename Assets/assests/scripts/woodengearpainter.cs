using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class WoodenGearPainter : MonoBehaviour
{
    public enum GearType { Gilli, Danda }

    [Header("Style Preset")]
    public GearType gearType = GearType.Gilli;

    [Header("Colors")]
    public Color woodBaseColor = new Color(0.82f, 0.62f, 0.36f);
    public Color primaryBandColor = new Color(0.88f, 0.18f, 0.15f);   // Bright Red
    public Color secondaryBandColor = new Color(0.98f, 0.78f, 0.12f); // Marigold Yellow
    public Color darkTrimColor = new Color(0.16f, 0.12f, 0.10f);      // Dark Grip / Trim

    [Header("Surface Finish")]
    [Range(0f, 1f)] public float smoothness = 0.45f;

    void Start()
    {
        ApplyPaintedPattern();
    }

    [ContextMenu("Apply Painted Pattern")]
    public void ApplyPaintedPattern()
    {
        Renderer rend = GetComponent<Renderer>();
        if (rend == null) return;

        Texture2D tex = (gearType == GearType.Gilli)
            ? BuildGilliTexture(256, 64)
            : BuildDandaTexture(256, 64);

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        Material mat = new Material(urpLit != null ? urpLit : Shader.Find("Standard"));

        mat.mainTexture = tex;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        rend.material = mat;
    }

    private Texture2D BuildGilliTexture(int width, int height)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < height; y++)
        {
            float v = (float)y / height; // Along the length of a standard Unity Cylinder/Capsule
            Color col = woodBaseColor;

            // Painted tips (both tapered ends)
            if (v < 0.14f || v > 0.86f)
            {
                col = primaryBandColor;
            }
            // Thin dark trim lines framing the tips
            else if ((v >= 0.14f && v < 0.17f) || (v > 0.83f && v <= 0.86f))
            {
                col = darkTrimColor;
            }
            // Center target stripes (yellow band with red center line)
            else if (v >= 0.42f && v <= 0.58f)
            {
                col = (v >= 0.48f && v <= 0.52f) ? primaryBandColor : secondaryBandColor;
            }

            for (int x = 0; x < width; x++)
            {
                tex.SetPixel(x, y, col);
            }
        }

        tex.Apply();
        return tex;
    }

    private Texture2D BuildDandaTexture(int width, int height)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < height; y++)
        {
            float v = (float)y / height;
            Color col = woodBaseColor;

            // Handle grip section at the bottom end with ribbed dark/yellow bands
            if (v < 0.28f)
            {
                int rib = Mathf.FloorToInt(v * 36f);
                col = (rib % 2 == 0) ? darkTrimColor : secondaryBandColor;
            }
            // Decorative mid-shaft stripes
            else if ((v >= 0.32f && v <= 0.35f) || (v >= 0.78f && v <= 0.81f))
            {
                col = primaryBandColor;
            }
            // Painted striking tip
            else if (v > 0.90f)
            {
                col = secondaryBandColor;
            }

            for (int x = 0; x < width; x++)
            {
                tex.SetPixel(x, y, col);
            }
        }

        tex.Apply();
        return tex;
    }
}
