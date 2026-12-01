using System.Collections.Generic;
using UnityEngine;

// Live color customization for the Torche Torso (Body Paint, Wheel Rims, Brake Calipers, Underglow).
// Targets the embedded car materials: EXT_Carpaint_Inst, EXT_RIM_*, EXT_CALIPER*.
// Clones materials per car instance so shared assets are never mutated.
public class CarColorCustomizer : MonoBehaviour
{
    public struct Swatch
    {
        public string name;
        public Color color;
        public float metallic;
        public float smoothness;

        public Swatch(string name, Color color, float metallic = 0.25f, float smoothness = 0.88f)
        {
            this.name = name;
            this.color = color;
            this.metallic = metallic;
            this.smoothness = smoothness;
        }
    }

    public static readonly Swatch[] BodySwatches =
    {
        new Swatch("PULSE COBALT",    new Color(0.06f, 0.47f, 0.78f), 0.22f, 0.90f),
        new Swatch("PULSE CRIMSON",   new Color(0.78f, 0.06f, 0.09f), 0.15f, 0.90f),
        new Swatch("SOLAR YELLOW",    new Color(0.95f, 0.76f, 0.10f), 0.15f, 0.90f),
        new Swatch("VIPER EMERALD",   new Color(0.11f, 0.55f, 0.26f), 0.18f, 0.90f),
        new Swatch("LIQUID TITANIUM", new Color(0.75f, 0.78f, 0.82f), 0.65f, 0.92f),
        new Swatch("GLACIER WHITE",   new Color(0.84f, 0.83f, 0.80f), 0.10f, 0.86f),
        new Swatch("OBSIDIAN BLACK",  new Color(0.06f, 0.07f, 0.09f), 0.35f, 0.92f),
        new Swatch("IGNITION ORANGE", new Color(0.92f, 0.30f, 0.08f), 0.16f, 0.90f),
        new Swatch("ELECTRIC VIOLET", new Color(0.36f, 0.15f, 0.55f), 0.30f, 0.90f),
        new Swatch("NEON CYAN",       new Color(0.02f, 0.66f, 0.80f), 0.18f, 0.90f),
    };

    public static readonly Swatch[] RimSwatches =
    {
        new Swatch("CHAMPAGNE BRONZE", new Color(0.76f, 0.64f, 0.40f), 0.72f, 0.68f),
        new Swatch("GUNMETAL GREY",    new Color(0.28f, 0.31f, 0.35f), 0.78f, 0.72f),
        new Swatch("MACHINED SILVER",  new Color(0.84f, 0.86f, 0.90f), 0.85f, 0.88f),
        new Swatch("MATTE OBSIDIAN",   new Color(0.09f, 0.10f, 0.12f), 0.45f, 0.60f),
        new Swatch("TRACK WHITE",      new Color(0.93f, 0.94f, 0.96f), 0.15f, 0.82f),
        new Swatch("PULSE CRIMSON",    new Color(0.74f, 0.08f, 0.10f), 0.35f, 0.84f),
    };

    public static readonly Swatch[] CaliperSwatches =
    {
        new Swatch("CARBON GOLD",    new Color(0.95f, 0.75f, 0.08f), 0.20f, 0.85f),
        new Swatch("PULSE CRIMSON",  new Color(0.82f, 0.08f, 0.10f), 0.20f, 0.85f),
        new Swatch("VOLT LIME",      new Color(0.46f, 0.84f, 0.14f), 0.20f, 0.85f),
        new Swatch("GLOSS OBSIDIAN", new Color(0.08f, 0.09f, 0.11f), 0.30f, 0.85f),
        new Swatch("PULSE COBALT",   new Color(0.08f, 0.48f, 0.82f), 0.20f, 0.85f),
    };

    public static readonly Swatch[] UnderglowSwatches =
    {
        new Swatch("ELECTRIC CYAN", new Color(0.04f, 0.90f, 1.00f), 0f, 1f),
        new Swatch("HOT MAGENTA",   new Color(1.00f, 0.12f, 0.56f), 0f, 1f),
        new Swatch("TOXIC GREEN",   new Color(0.14f, 1.00f, 0.30f), 0f, 1f),
        new Swatch("PULSE CRIMSON", new Color(1.00f, 0.12f, 0.12f), 0f, 1f),
        new Swatch("SOLAR GOLD",    new Color(1.00f, 0.76f, 0.08f), 0f, 1f),
        new Swatch("ULTRAVIOLET",   new Color(0.58f, 0.18f, 1.00f), 0f, 1f),
        new Swatch("ICE WHITE",     new Color(0.88f, 0.96f, 1.00f), 0f, 1f),
        new Swatch("OFF",           new Color(0.14f, 0.16f, 0.20f), 0f, 0f),
    };

    const string PrefPaint = "Pulse_TorcheTorso_PaintIdx";
    const string PrefRim = "Pulse_TorcheTorso_RimIdx";
    const string PrefCaliper = "Pulse_TorcheTorso_CaliperIdx";
    const string PrefUnderglow = "Pulse_TorcheTorso_UnderglowIdx";

    public int PaintIndex { get; private set; } = 0;
    public int RimIndex { get; private set; } = 0;
    public int CaliperIndex { get; private set; } = 0;
    public int UnderglowIndex { get; private set; } = 0;

    private readonly List<Material> bodyMats = new List<Material>();
    private readonly List<Material> rimMats = new List<Material>();
    private readonly List<Material> caliperMats = new List<Material>();
    private CarUnderglow underglow;
    private bool initialized = false;

    public void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        var cloneMap = new Dictionary<Material, Material>();
        foreach (var mr in GetComponentsInChildren<MeshRenderer>(true))
        {
            var mats = mr.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                if (src == null) continue;
                string n = src.name.ToLowerInvariant();

                bool isBody = n.Contains("carpaint") || n.Contains("bodypaint");
                bool isRim = n.Contains("ext_rim") || n.Contains("_rim");
                bool isCaliper = n.Contains("caliper");

                if (!isBody && !isRim && !isCaliper) continue;

                if (!cloneMap.TryGetValue(src, out var inst))
                {
                    inst = new Material(src) { name = src.name + "_Custom" };
                    cloneMap[src] = inst;
                    if (isBody) bodyMats.Add(inst);
                    else if (isRim) rimMats.Add(inst);
                    else if (isCaliper) caliperMats.Add(inst);
                }
                mats[i] = inst;
                changed = true;
            }
            if (changed) mr.sharedMaterials = mats;
        }

        underglow = GetComponent<CarUnderglow>();
        if (underglow == null) underglow = gameObject.AddComponent<CarUnderglow>();
    }

    public void LoadSavedAndApply()
    {
        EnsureInitialized();
        PaintIndex = Mathf.Clamp(PlayerPrefs.GetInt(PrefPaint, 0), 0, BodySwatches.Length - 1);
        RimIndex = Mathf.Clamp(PlayerPrefs.GetInt(PrefRim, 0), 0, RimSwatches.Length - 1);
        CaliperIndex = Mathf.Clamp(PlayerPrefs.GetInt(PrefCaliper, 0), 0, CaliperSwatches.Length - 1);
        UnderglowIndex = Mathf.Clamp(PlayerPrefs.GetInt(PrefUnderglow, 0), 0, UnderglowSwatches.Length - 1);
        ApplyAll();
    }

    public void SetBodyColor(int index, bool save = true)
    {
        EnsureInitialized();
        PaintIndex = Mathf.Clamp(index, 0, BodySwatches.Length - 1);
        ApplySwatch(bodyMats, BodySwatches[PaintIndex], clearBaseMap: true);
        if (save) { PlayerPrefs.SetInt(PrefPaint, PaintIndex); PlayerPrefs.Save(); }
    }

    public void SetRimColor(int index, bool save = true)
    {
        EnsureInitialized();
        RimIndex = Mathf.Clamp(index, 0, RimSwatches.Length - 1);
        ApplySwatch(rimMats, RimSwatches[RimIndex], clearBaseMap: true);
        if (save) { PlayerPrefs.SetInt(PrefRim, RimIndex); PlayerPrefs.Save(); }
    }

    public void SetCaliperColor(int index, bool save = true)
    {
        EnsureInitialized();
        CaliperIndex = Mathf.Clamp(index, 0, CaliperSwatches.Length - 1);
        ApplySwatch(caliperMats, CaliperSwatches[CaliperIndex], clearBaseMap: true);
        if (save) { PlayerPrefs.SetInt(PrefCaliper, CaliperIndex); PlayerPrefs.Save(); }
    }

    public void SetUnderglowColor(int index, bool save = true)
    {
        EnsureInitialized();
        UnderglowIndex = Mathf.Clamp(index, 0, UnderglowSwatches.Length - 1);
        ApplyUnderglow();
        if (save) { PlayerPrefs.SetInt(PrefUnderglow, UnderglowIndex); PlayerPrefs.Save(); }
    }

    public void ApplyCustomTeamColor(Color bodyColor, Color rimColor, Color caliperColor)
    {
        EnsureInitialized();
        ApplySwatch(bodyMats, new Swatch("AI", bodyColor, 0.25f, 0.90f), clearBaseMap: true);
        ApplySwatch(rimMats, new Swatch("AI_Rim", rimColor, 0.72f, 0.70f), clearBaseMap: true);
        ApplySwatch(caliperMats, new Swatch("AI_Cal", caliperColor, 0.20f, 0.85f), clearBaseMap: true);
        if (underglow != null)
        {
            underglow.isAiCar = true;
            // Brighten team hue slightly so rival underglow pops cleanly on wet asphalt
            Color neon = Color.Lerp(bodyColor, Color.white, 0.22f);
            underglow.SetUnderglow(neon, true);
        }
    }

    public Color CurrentBodyColor => BodySwatches[Mathf.Clamp(PaintIndex, 0, BodySwatches.Length - 1)].color;

    void ApplyAll()
    {
        ApplySwatch(bodyMats, BodySwatches[PaintIndex], clearBaseMap: true);
        ApplySwatch(rimMats, RimSwatches[RimIndex], clearBaseMap: true);
        ApplySwatch(caliperMats, CaliperSwatches[CaliperIndex], clearBaseMap: true);
        ApplyUnderglow();
    }

    void ApplyUnderglow()
    {
        if (underglow == null) return;
        var sw = UnderglowSwatches[UnderglowIndex];
        bool isOn = sw.name != "OFF";
        underglow.SetUnderglow(sw.color, isOn);
    }

    static void ApplySwatch(List<Material> mats, Swatch s, bool clearBaseMap)
    {
        for (int i = 0; i < mats.Count; i++)
        {
            var m = mats[i];
            if (m == null) continue;
            if (clearBaseMap)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
                m.mainTexture = null;
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", s.color);
            m.color = s.color;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", s.metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", s.smoothness);
        }
    }
}
