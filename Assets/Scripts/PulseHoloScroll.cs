using UnityEngine;

// Animates translucent holographic directional arrow walls in Pulse City
// by smoothly scrolling UV offsets forward along the street direction.
public class PulseHoloScroll : MonoBehaviour
{
    public float scrollSpeed = -1.1f;
    public float pulseSpeed = 2.4f;
    public float pulseDepth = 0.14f;

    private Material matInstance;
    private Vector2 uvOffset;
    private Color baseEmission;
    private bool hasBaseMap;
    private bool hasEmissionMap;
    private bool hasEmissionColor;

    void Start()
    {
        var mr = GetComponent<MeshRenderer>();
        if (mr == null) return;
        matInstance = mr.material; // per-object instance so shared asset isn't mutated
        if (matInstance == null) return;

        hasBaseMap = matInstance.HasProperty("_BaseMap");
        hasEmissionMap = matInstance.HasProperty("_EmissionMap");
        hasEmissionColor = matInstance.HasProperty("_EmissionColor");
        if (hasEmissionColor) baseEmission = matInstance.GetColor("_EmissionColor");
    }

    void Update()
    {
        if (matInstance == null) return;
        uvOffset.x = Mathf.Repeat(uvOffset.x + scrollSpeed * Time.deltaTime, 1f);
        if (hasBaseMap) matInstance.SetTextureOffset("_BaseMap", uvOffset);
        if (hasEmissionMap) matInstance.SetTextureOffset("_EmissionMap", uvOffset);

        if (hasEmissionColor && pulseDepth > 0f)
        {
            float pulse = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseDepth;
            matInstance.SetColor("_EmissionColor", baseEmission * pulse);
        }
    }
}
