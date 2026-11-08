using System.Collections.Generic;
using UnityEngine;

public enum GeneratorVisualState { Apagado, Operativo, Destruido }

// Estados visuales del generador de AfterLight.
// El sistema de juego solo necesita llamar a SetState, SetProgress y SetUnderAttack.
//   Averiado / en reparación -> Apagado + SetProgress(avance de reparación)
//   Operativo                -> Operativo + SetProgress(integridad)
//   Bajo ataque              -> SetUnderAttack(true)
//   Destruido                -> Destruido
// Operativo, su luz alumbra 9 m (GDD: Entornos > Iluminación). Con la integridad baja la luz parpadea, para que el daño
// se lea también sin el color de la barra (GDD: Dirección de Arte, regla 8).
public class GeneratorVisuals : MonoBehaviour
{
    [Header("Piezas por estado (se asignan solas a partir de los nombres del FBX)")]
    [SerializeField] List<GameObject> intact = new List<GameObject>();
    [SerializeField] List<GameObject> destroyed = new List<GameObject>();
    [SerializeField] GameObject lightsOff;
    [SerializeField] GameObject lightsOn;
    [SerializeField] GameObject lightsDestroyed;

    [Header("Indicadores")]
    [SerializeField] Renderer[] energyBar = new Renderer[0];
    [SerializeField] GameObject beacon;
    [SerializeField] Transform fan;
    [SerializeField] Light mainLight;
    [SerializeField] ParticleSystem[] damageEffects = new ParticleSystem[0];

    [Header("Ajustes")]
    [SerializeField] GeneratorVisualState initialState = GeneratorVisualState.Apagado;
    [SerializeField] float fanSpeed = 540f;
    [SerializeField] float beaconBlinkRate = 3f;
    [SerializeField, Range(0f, 1f)] float damageThreshold = 0.4f;
    [SerializeField] float emissionIntensity = 2f;
    [SerializeField] Color repairColor = new Color32(0xF2, 0xB8, 0x5B, 0xFF);
    [SerializeField] Color energyColor = new Color32(0x8C, 0xCB, 0x9B, 0xFF);
    [SerializeField] Color dangerColor = new Color32(0xFF, 0x59, 0x64, 0xFF);
    [Tooltip("Parpadeos por segundo de la luz con la integridad baja")]
    [SerializeField] float damagedFlickerRate = 7f;
    [Tooltip("Intensidad mínima de la luz al parpadear, como fracción de la normal")]
    [SerializeField, Range(0f, 1f)] float damagedFlickerMin = 0.25f;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    public GeneratorVisualState State { get; private set; }
    public float Progress { get; private set; }
    public bool UnderAttack { get; private set; }

    MaterialPropertyBlock block;
    Vector3 fanAxis = Vector3.up;
    float mainLightIntensity = -1f;

    void Reset() => AutoAssign();

    void Awake()
    {
        if (lightsOn == null) AutoAssign();
        block = new MaterialPropertyBlock();
        if (fan != null) fanAxis = fan.InverseTransformDirection(transform.up);
        if (mainLight != null) mainLightIntensity = mainLight.intensity;
        SetState(initialState);
    }

    public void SetState(GeneratorVisualState state)
    {
        State = state;
        if (state == GeneratorVisualState.Destruido) UnderAttack = false;
        Refresh();
    }

    // Avance de reparación mientras está apagado, o integridad mientras está operativo (0 a 1).
    public void SetProgress(float value)
    {
        Progress = Mathf.Clamp01(value);
        Refresh();
    }

    public void SetUnderAttack(bool value)
    {
        UnderAttack = value && State != GeneratorVisualState.Destruido;
        Refresh();
    }

    void Update()
    {
        if (State == GeneratorVisualState.Operativo && fan != null)
            fan.Rotate(fanAxis, fanSpeed * Time.deltaTime, Space.Self);

        if (beacon != null && UnderAttack)
            beacon.SetActive(Mathf.Repeat(Time.time * beaconBlinkRate, 1f) < 0.5f);

        if (mainLight != null && mainLightIntensity > 0f)
        {
            float f = 1f;
            if (State == GeneratorVisualState.Operativo && Progress <= damageThreshold)
            {
                // Parpadeo irregular de un equipo que falla: ruido rápido con caídas breves.
                float n = Mathf.PerlinNoise(Time.time * damagedFlickerRate, 0.37f);
                f = n < 0.35f ? damagedFlickerMin : Mathf.Lerp(0.7f, 1f, n);
            }
            mainLight.intensity = mainLightIntensity * f;
        }
    }

    void Refresh()
    {
        var isDestroyed = State == GeneratorVisualState.Destruido;
        foreach (var go in intact) if (go != null) go.SetActive(!isDestroyed);
        foreach (var go in destroyed) if (go != null) go.SetActive(isDestroyed);
        if (lightsOff != null) lightsOff.SetActive(State == GeneratorVisualState.Apagado);
        if (lightsOn != null) lightsOn.SetActive(State == GeneratorVisualState.Operativo);
        if (lightsDestroyed != null) lightsDestroyed.SetActive(isDestroyed);
        if (mainLight != null) mainLight.enabled = State == GeneratorVisualState.Operativo;
        if (beacon != null && !UnderAttack) beacon.SetActive(false);

        var damaged = State == GeneratorVisualState.Operativo && Progress <= damageThreshold;
        var color = State == GeneratorVisualState.Operativo ? (damaged ? dangerColor : energyColor) : repairColor;
        var lit = isDestroyed ? 0 : Mathf.CeilToInt(Progress * energyBar.Length - 0.001f);
        if (block == null) block = new MaterialPropertyBlock();
        for (var i = 0; i < energyBar.Length; i++)
        {
            if (energyBar[i] == null) continue;
            energyBar[i].gameObject.SetActive(i < lit);
            energyBar[i].GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            block.SetColor(ColorId, color);
            block.SetColor(EmissionId, color * emissionIntensity);
            energyBar[i].SetPropertyBlock(block);
        }

        foreach (var fx in damageEffects)
        {
            if (fx == null) continue;
            if (damaged && !fx.isPlaying) fx.Play();
            else if (!damaged && fx.isPlaying) fx.Stop();
        }
    }

    [ContextMenu("Autoasignar desde la jerarquía")]
    public void AutoAssign()
    {
        intact.Clear();
        destroyed.Clear();
        var bars = new List<Renderer>();
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            switch (t.name)
            {
                case "GEN_Housing":
                case "GEN_Mast":
                    intact.Add(t.gameObject);
                    break;
                case "GEN_Fan":
                    intact.Add(t.gameObject);
                    fan = t;
                    break;
                case "GEN_Housing_Destroyed":
                case "GEN_Fan_Broken":
                case "GEN_Mast_Destroyed":
                case "GEN_Debris":
                    destroyed.Add(t.gameObject);
                    break;
                case "GEN_Lights_Off": lightsOff = t.gameObject; break;
                case "GEN_Lights_On": lightsOn = t.gameObject; break;
                case "GEN_Lights_Destroyed": lightsDestroyed = t.gameObject; break;
                case "GEN_Beacon": beacon = t.gameObject; break;
                case "FX_Light_Main":
                    mainLight = t.GetComponent<Light>();
                    if (mainLight == null)
                    {
                        mainLight = t.gameObject.AddComponent<Light>();
                        mainLight.type = LightType.Point;
                        mainLight.range = 9f;   // alcance del GDD; el kit está a escala humana (1 unidad = 1 m)
                        mainLight.color = new Color32(0xEC, 0xEA, 0xE4, 0xFF);
                    }
                    break;
            }
            if (t.name.StartsWith("GEN_EnergyBar_"))
            {
                var r = t.GetComponent<Renderer>();
                if (r != null) bars.Add(r);
            }
        }
        bars.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        energyBar = bars.ToArray();
    }
}
