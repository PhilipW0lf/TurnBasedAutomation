using UnityEngine;

[ExecuteAlways]
public class SyncSun : MonoBehaviour {
    public Light sunLight;
    public Renderer sunRenderer;

    void Update() {
        if (sunLight == null || sunRenderer == null) return;

        Color baseColor = sunLight.color;
        float h, s, v;
        Color.RGBToHSV(baseColor, out h, out s, out v);

        // Core: Vibrant, but not over-bright
        Color core = Color.HSVToRGB(h, s, 1.0f);
        
        // Glow: Full saturation, high intensity
        // This ensures the glow is DEEP orange/red even if the sun is yellow
        Color glow = Color.HSVToRGB(h, 1.0f, 1.0f);

        sunRenderer.sharedMaterial.SetColor("_SunColor", core);
        sunRenderer.sharedMaterial.SetColor("_GlowColor", glow);
    }
}