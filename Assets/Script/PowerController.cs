using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Owns the power wheel state machine: arming a power, drawing the ground
/// targeting marker under the crosshair, turning the Interact button into
/// STRIKE, firing the selected power and running its cooldown.
/// </summary>
[DefaultExecutionOrder(100)]
public class PowerController : MonoBehaviour
{
    public static PowerController instance;

    private const int PowerTypeCount = 6;
    private const float PowerAimAssistAngle = 10f;
    // Extra horizontal reach for the lock-on beyond the normal cast range.
    private const float PowerAimAssistRangeBonus = 10f;
    // Generous 3D search radius so altitude does not hide ground enemies
    // from an airborne player (grapple, jumps, falls).
    private const float PowerAimAssistMaxDistance = 65f;

    private PowerType armedPower = PowerType.None;
    private readonly float[] cooldownEnds = new float[PowerTypeCount];

    private PowerWheelUI wheelUI;
    private PhoneUIManager phoneUI;
    private MobileInputManager inputManager;
    private MobilePlayerController playerController;
    private PlayerVitals playerVitals;
    private Camera cachedCamera;

    // STRIKE button (the HUD Interact button while a power is armed).
    private Button strikeButton;
    private Image strikeImage;
    private TMP_Text strikeLabel;
    private Image strikeRing;
    private Image strikeCooldownFill;
    private string originalLabelText = "Interact";
    private Color originalButtonColor = Color.white;
    private Color originalLabelColor = new Color(0.196f, 0.196f, 0.196f, 1f);
    private FontStyles originalLabelStyle = FontStyles.Normal;

    // Targeting.
    private PowerIndicator indicator;
    private PowerType indicatorPower = PowerType.None;
    private Vector3 targetPoint;
    private Vector3 targetNormal = Vector3.up;
    private bool targetInRange = true;
    private bool hasTarget;

    private static readonly RaycastHit[] SnapHits = new RaycastHit[32];
    private static readonly Collider[] OverlapHits = new Collider[96];
    private static readonly List<EnemyAI> HitEnemies = new List<EnemyAI>(16);
    private static readonly List<FlyingEnemy> HitFlyers = new List<FlyingEnemy>(16);

    public PowerType ArmedPower { get { return armedPower; } }
    public bool IsArmed { get { return armedPower != PowerType.None; } }

    public PowerDefinition ArmedDefinition
    {
        get { return IsArmed ? PowerCatalog.Get(armedPower) : null; }
    }

    public Color AccentColor
    {
        get
        {
            PowerDefinition def = ArmedDefinition;
            return def != null ? def.accent : Color.white;
        }
    }

    void Awake()
    {
        instance = this;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        DestroyIndicator();
    }

    public void Initialize(PowerWheelUI wheel)
    {
        wheelUI = wheel;
        ResolveReferences();
    }

    /// <summary>Called when the scene is being swapped out for a reload.</summary>
    public void Shutdown()
    {
        if (IsArmed)
        {
            armedPower = PowerType.None;
            RestoreStrikeButton();
        }
        DestroyIndicator();
        indicatorPower = PowerType.None;
        if (instance == this) instance = null;
    }

    public float GetCooldownRemaining(PowerType type)
    {
        int index = (int)type;
        if (index <= 0 || index >= PowerTypeCount) return 0f;
        return Mathf.Max(0f, cooldownEnds[index] - Time.time);
    }

    // ------------------------------------------------------------------
    // UPDATE
    // ------------------------------------------------------------------

    void Update()
    {
        ResolveReferences();

        if (playerVitals == null) playerVitals = PlayerVitals.instance;
        if (playerVitals != null && playerVitals.isDead)
        {
            if (IsArmed) Disarm(false);
            if (wheelUI != null && wheelUI.IsOpen) wheelUI.CloseWheel();
            return;
        }

        if (IsArmed)
        {
            UpdateStrikeVisuals();
            UpdateTargeting();
        }
        else if (indicator != null)
        {
            DestroyIndicator();
            indicatorPower = PowerType.None;
        }
    }

    private void ResolveReferences()
    {
        if (phoneUI == null) phoneUI = PhoneUIManager.instance;
        if (phoneUI == null) phoneUI = Object.FindFirstObjectByType<PhoneUIManager>();
        if (inputManager == null) inputManager = Object.FindFirstObjectByType<MobileInputManager>();
        if (playerController == null) playerController = MobilePlayerController.instance;
        if (playerController == null) playerController = Object.FindFirstObjectByType<MobilePlayerController>();
        if (playerVitals == null) playerVitals = PlayerVitals.instance;
        if (strikeButton == null) SetupStrikeButton();
    }

    private void SetupStrikeButton()
    {
        Button button = inputManager != null ? inputManager.interactButton : null;
        if (button == null && phoneUI != null && phoneUI.interactButton != null)
            button = phoneUI.interactButton.GetComponent<Button>();
        if (button == null) return;

        Transform buttonTransform = button.transform;
        if (buttonTransform.Find("PowerAccentRing") != null)
        {
            strikeButton = button;
            return;
        }

        strikeButton = button;
        strikeImage = button.GetComponent<Image>();
        strikeLabel = button.GetComponentInChildren<TMP_Text>(true);
        if (strikeImage != null) originalButtonColor = strikeImage.color;
        if (strikeLabel != null)
        {
            originalLabelText = strikeLabel.text;
            originalLabelColor = strikeLabel.color;
            originalLabelStyle = strikeLabel.fontStyle;
        }

        // Accent ring drawn around the Round button while a power is armed.
        Image ring = RuntimeUI.CreateImage(buttonTransform, "PowerAccentRing", new Color(1f, 1f, 1f, 0f));
        RuntimeUI.ApplyRawSprite(ring, PowerSprites.Ring);
        ring.raycastTarget = false;
        RectTransform ringRect = ring.rectTransform;
        ringRect.anchorMin = Vector2.zero;
        ringRect.anchorMax = Vector2.one;
        ringRect.offsetMin = new Vector2(-14f, -14f);
        ringRect.offsetMax = new Vector2(14f, 14f);
        ring.gameObject.SetActive(false);
        strikeRing = ring;

        // Thin cooldown bar along the bottom of the button.
        Image fill = RuntimeUI.CreateImage(buttonTransform, "PowerCooldownFill", Color.white, RawUiLibrary.Pill);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 0f;
        fill.raycastTarget = false;
        RectTransform fillRect = fill.rectTransform;
        fillRect.anchorMin = new Vector2(0f, 0f);
        fillRect.anchorMax = new Vector2(1f, 0f);
        fillRect.pivot = new Vector2(0.5f, 0f);
        fillRect.sizeDelta = new Vector2(-34f, 10f);
        fillRect.anchoredPosition = new Vector2(0f, 10f);
        fill.gameObject.SetActive(false);
        strikeCooldownFill = fill;

        if (IsArmed) ApplyStrikeLabel();
    }

    // ------------------------------------------------------------------
    // ARM / DISARM
    // ------------------------------------------------------------------

    public void TogglePower(PowerType type)
    {
        if (type == PowerType.None) return;
        if (armedPower == type) Disarm(true);
        else ArmPower(type);
    }

    public void ArmPower(PowerType type)
    {
        PowerDefinition def = PowerCatalog.Get(type);
        if (def == null) return;

        ResolveReferences();
        if (playerVitals == null) playerVitals = PlayerVitals.instance;
        if (playerVitals != null && playerVitals.isDead) return;

        armedPower = type;
        DestroyIndicator();
        indicatorPower = PowerType.None;

        if (strikeButton != null)
        {
            ApplyStrikeLabel();
            if (!strikeButton.gameObject.activeSelf) strikeButton.gameObject.SetActive(true);
            UpdateStrikeVisuals();
        }

        if (wheelUI != null) wheelUI.OnArmedChanged();
        ToastUI.Show(def.displayName + " ready - aim and tap STRIKE", 1.6f);
    }

    public void Disarm(bool notify)
    {
        if (!IsArmed) return;

        PowerType previous = armedPower;
        armedPower = PowerType.None;
        DestroyIndicator();
        indicatorPower = PowerType.None;
        RestoreStrikeButton();
        if (wheelUI != null) wheelUI.OnArmedChanged();

        if (notify)
        {
            PowerDefinition def = PowerCatalog.Get(previous);
            if (def != null) ToastUI.Show(def.displayName + " dismissed", 1.1f);
        }
    }

    private void ApplyStrikeLabel()
    {
        if (strikeLabel == null) return;
        strikeLabel.text = "STRIKE";
        strikeLabel.fontStyle = FontStyles.Bold;
    }

    private void RestoreStrikeButton()
    {
        if (strikeButton == null) return;

        if (strikeLabel != null)
        {
            strikeLabel.text = originalLabelText;
            strikeLabel.color = originalLabelColor;
            strikeLabel.fontStyle = originalLabelStyle;
        }
        if (strikeImage != null) strikeImage.color = originalButtonColor;
        if (strikeRing != null) strikeRing.gameObject.SetActive(false);
        if (strikeCooldownFill != null) strikeCooldownFill.gameObject.SetActive(false);
        if (strikeButton.gameObject != null && strikeButton.gameObject.activeSelf)
            strikeButton.gameObject.SetActive(false);
    }

    private void UpdateStrikeVisuals()
    {
        if (strikeButton == null || strikeImage == null) return;

        if (!strikeButton.gameObject.activeSelf)
            strikeButton.gameObject.SetActive(true);

        PowerDefinition def = PowerCatalog.Get(armedPower);
        if (def == null) return;

        float remaining = GetCooldownRemaining(armedPower);
        bool cooling = remaining > 0.001f;

        if (strikeLabel != null)
        {
            if (strikeLabel.text != "STRIKE") strikeLabel.text = "STRIKE";
            if (strikeLabel.fontStyle != FontStyles.Bold) strikeLabel.fontStyle = FontStyles.Bold;
            strikeLabel.color = cooling
                ? new Color(0.22f, 0.22f, 0.24f, 0.92f)
                : originalLabelColor;
        }

        if (cooling)
        {
            Color cool = new Color(0.38f, 0.39f, 0.43f, 0.96f);
            strikeImage.color = Color.Lerp(cool, Color.Lerp(Color.white, def.accent, 0.45f), 0.2f);
        }
        else
        {
            Color bright = Color.Lerp(Color.white, def.accent, 0.55f);
            strikeImage.color = Color.Lerp(Color.white, bright, 0.55f);
        }

        float pulse = 0.76f + 0.24f * Mathf.Sin(Time.unscaledTime * 5f);
        if (strikeRing != null)
        {
            if (!strikeRing.gameObject.activeSelf) strikeRing.gameObject.SetActive(true);
            Color rc = def.accent;
            rc.a = cooling ? 0.35f : Mathf.Lerp(0.6f, 1f, pulse);
            strikeRing.color = rc;
            float s = cooling ? 1f : Mathf.Lerp(0.98f, 1.04f, pulse);
            strikeRing.rectTransform.localScale = new Vector3(s, s, 1f);
        }

        if (strikeCooldownFill != null)
        {
            bool show = cooling;
            if (strikeCooldownFill.gameObject.activeSelf != show)
                strikeCooldownFill.gameObject.SetActive(show);
            if (show)
            {
                strikeCooldownFill.fillAmount = 1f - Mathf.Clamp01(remaining / Mathf.Max(0.01f, def.cooldown));
                Color fc = def.accent;
                fc.a = 0.95f;
                strikeCooldownFill.color = fc;
            }
        }
    }

    // ------------------------------------------------------------------
    // STRIKE ENTRY POINT
    // ------------------------------------------------------------------

    /// <summary>
    /// Called by MobilePlayerController.Interact(). Returns true while a
    /// power is armed so normal world interaction does not also run.
    /// </summary>
    public bool HandleInteractButton()
    {
        if (!IsArmed) return false;
        TryStrike();
        return true;
    }

    public bool TryStrike()
    {
        if (!IsArmed) return false;

        ResolveReferences();
        if (playerVitals == null) playerVitals = PlayerVitals.instance;
        if (playerVitals != null && playerVitals.isDead) return true;

        PowerDefinition def = PowerCatalog.Get(armedPower);
        if (def == null) return true;

        float remaining = GetCooldownRemaining(armedPower);
        if (remaining > 0f)
        {
            ToastUI.Show(def.displayName + " recharging - " + remaining.ToString("0.0") + "s", 1.1f);
            return true;
        }

        if (!hasTarget || indicatorPower != armedPower) UpdateTargeting();
        if (!hasTarget)
        {
            ToastUI.Show("No target in sight", 1.1f);
            return true;
        }

        Vector3 strikePoint = targetPoint;
        Vector3 strikeNormal = targetNormal;

        cooldownEnds[(int)armedPower] = Time.time + def.cooldown;
        ExecuteStrike(armedPower, def, strikePoint, strikeNormal);
        return true;
    }

    private void ExecuteStrike(PowerType type, PowerDefinition def, Vector3 point, Vector3 normal)
    {
        if (playerController != null) playerController.PlayPowerSound(type);

        switch (type)
        {
            case PowerType.ThunderLightning:
                ExecuteThunder(def, point, normal);
                break;
            case PowerType.FireBlast:
                ExecuteFire(def, point, normal);
                break;
            case PowerType.SwordRain:
                ExecuteSwordRain(def, point, normal);
                break;
            case PowerType.SmokeDrain:
                ExecuteSmokeDrain(def, point, normal);
                break;
            case PowerType.ArrowSpikes:
                ExecuteArrowSpikes(def, point, normal);
                break;
        }
    }

    // ------------------------------------------------------------------
    // THUNDER LIGHTNING
    // ------------------------------------------------------------------

    private void ExecuteThunder(PowerDefinition def, Vector3 point, Vector3 normal)
    {
        float yaw = Random.Range(0f, 360f);
        Quaternion flatRot = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, yaw, 0f);

        // Layered opening blast: oversized ground cracks, impact flash and a
        // dense spark burst to sell the initial strike.
        PowerVfx.Spawn("PW_PlexusAoE", point + Vector3.up * 0.05f, flatRot, 1.4f, 3.6f, 0.75f);
        PowerVfx.Spawn("PW_ElectroHit", point + Vector3.up * 0.2f, Quaternion.Euler(0f, yaw, 0f), 1.85f, 2.8f, 0.1f);
        PowerVfx.Spawn("PW_SparksExplodePink", point + Vector3.up * 0.35f, Quaternion.Euler(0f, yaw + 70f, 0f), 1.7f, 2.0f, 0.1f);

        // Staggered follow-up strikes and shock rings scattered across the
        // marked radius so the whole area feels caught in a violent barrage.
        float baseAngle = yaw * Mathf.Deg2Rad;
        const int followUps = 5;
        for (int i = 0; i < followUps; i++)
        {
            float angle = baseAngle + i * 2.39996f + Random.Range(-0.22f, 0.22f);
            float dist = Mathf.Lerp(def.radius * 0.28f, def.radius * 0.82f, (i + 0.5f) / followUps);
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * dist;
            float delay = 0.04f + i * 0.08f + Random.Range(0f, 0.04f);
            float strikeYaw = Random.Range(0f, 360f);

            StartCoroutine(DelayedSpawn(delay, "PW_ElectroHit",
                point + offset + Vector3.up * 0.22f, Quaternion.Euler(0f, strikeYaw, 0f),
                Random.Range(1.2f, 1.55f), 2.4f, 0.1f));

            StartCoroutine(DelayedSpawn(delay + 0.03f, "PW_SparksExplodePink",
                point + offset + Vector3.up * 0.35f, Quaternion.Euler(0f, strikeYaw + 55f, 0f),
                Random.Range(1.2f, 1.6f), 1.8f, 0.1f));

            if (i == 0 || i == 3)
            {
                Quaternion ringRot = Quaternion.FromToRotation(Vector3.up, normal) *
                                     Quaternion.Euler(0f, strikeYaw, 0f);
                StartCoroutine(DelayedSpawn(delay + 0.02f, "PW_PlexusAoE",
                    point + offset * 0.45f + Vector3.up * 0.05f, ringRot,
                    Random.Range(1.15f, 1.35f), 2.9f, 0.6f));
            }
        }

        SpawnLightningAura();
        DamageEnemiesInSphere(point + Vector3.up * 0.5f, def.radius, 90, 3.6f);
        Recoil(2.6f, 1.15f);
    }

    private void SpawnLightningAura()
    {
        Transform holder = GetPlayerTransform();
        if (holder == null) return;

        GameObject aura = PowerVfx.Spawn("PW_LightningAura", holder.position, Quaternion.identity,
            1.4f, 2.8f, 0.25f, true, holder);
        if (aura == null) return;

        aura.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        aura.transform.localRotation = Quaternion.identity;
    }

    private IEnumerator DelayedSpawn(float delay, string prefab, Vector3 position, Quaternion rotation,
        float scale, float lifetime, float lightFade)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        PowerVfx.Spawn(prefab, position, rotation, scale, lifetime, lightFade);
    }

    // ------------------------------------------------------------------
    // FIRE BLAST
    // ------------------------------------------------------------------

    private const float FireFallDuration = 0.6f;
    private const float FireFallHeight = 7.5f;
    private const float FireFallForward = 4f;
    private const float FireColumnScale = 1.5f;
    private const float FireBurnDuration = 1.5f;

    private void ExecuteFire(PowerDefinition def, Vector3 point, Vector3 normal)
    {
        Vector3 feet;
        Vector3 flatDir;
        if (GetPlayerFeet(out feet))
        {
            Vector3 flat = point - feet;
            flat.y = 0f;
            flatDir = flat.sqrMagnitude > 0.0001f ? flat / flat.magnitude : GetPlayerFlatForward();
        }
        else
        {
            flatDir = GetPlayerFlatForward();
        }

        StartCoroutine(FireBlastRoutine(def, point, normal, flatDir));
    }

    private IEnumerator FireBlastRoutine(PowerDefinition def, Vector3 point, Vector3 normal, Vector3 flatDir)
    {
        Vector3 impactBase = point + Vector3.up * 0.06f;
        Vector3 skyStart = point + Vector3.up * FireFallHeight + flatDir * FireFallForward;
        Vector3 fallVelocity = (impactBase - skyStart).normalized;
        float yaw = Random.Range(0f, 360f);

        // CFXR Fire streaks down from the sky like a meteor column: the fire
        // body leans along its trajectory with the flames trailing behind it.
        Quaternion fallRot = Quaternion.FromToRotation(Vector3.up, -fallVelocity) *
                             Quaternion.Euler(0f, yaw, 0f);
        GameObject falling = PowerVfx.Spawn("PW_FireBlast", skyStart, fallRot,
            FireColumnScale, FireFallDuration + 0.4f, 0.3f, true);

        // Additive streak behind the descending fire so the sky-fall reads
        // clearly from the third-person camera.
        GameObject trailGo = new GameObject("PowerFireFallTrail");
        trailGo.transform.position = skyStart;
        TrailRenderer streak = trailGo.AddComponent<TrailRenderer>();
        streak.time = 0.3f;
        streak.startWidth = 1.25f;
        streak.endWidth = 0.06f;
        streak.minVertexDistance = 0.2f;
        streak.alignment = LineAlignment.View;
        streak.textureMode = LineTextureMode.Stretch;
        streak.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        streak.receiveShadows = false;
        streak.sharedMaterial = CombatVfx.TrailMaterial;
        streak.startColor = new Color(1f, 0.74f, 0.32f, 0.92f);
        streak.endColor = new Color(1f, 0.26f, 0.05f, 0f);
        streak.numCapVertices = 2;

        float elapsed = 0f;
        while (elapsed < FireFallDuration)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / FireFallDuration);
            float eased = p * p * (1.55f - 0.55f * p);
            Vector3 pos = Vector3.Lerp(skyStart, impactBase, eased);
            if (falling != null) falling.transform.position = pos;
            trailGo.transform.position = pos;
            yield return null;
        }

        streak.emitting = false;
        Destroy(trailGo, 0.45f);
        if (falling != null)
        {
            falling.transform.position = impactBase;
            Destroy(falling);
        }

        // Fresh upright fire column keeps burning on the impact point.
        PowerVfx.Spawn("PW_FireBlast", impactBase, Quaternion.Euler(0f, yaw, 0f),
            FireColumnScale * 0.95f, FireBurnDuration, 0.45f, true);

        // Main eruption right where the fire column lands.
        Quaternion flatRot = Quaternion.FromToRotation(Vector3.up, normal);
        PowerVfx.Spawn("PW_FireImpact", impactBase + normal * 0.3f,
            flatRot * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f),
            2.35f, 2.4f, 0.25f, true);

        // Staggered outer bursts fill the marked radius so the whole blast
        // reads as one big explosion instead of a single puff.
        const int secondaryCount = 5;
        float baseAngle = Random.Range(0f, Mathf.PI * 2f);
        for (int i = 0; i < secondaryCount; i++)
        {
            float angle = baseAngle + i * (Mathf.PI * 2f / secondaryCount) + Random.Range(-0.22f, 0.22f);
            float dist = def.radius * Random.Range(0.55f, 0.92f);
            Vector3 sample = new Vector3(
                point.x + Mathf.Cos(angle) * dist,
                point.y,
                point.z + Mathf.Sin(angle) * dist);

            Vector3 burstPos;
            Vector3 burstNormal;
            if (TryGroundSnap(sample, point.y, out burstPos, out burstNormal))
                burstPos += burstNormal * 0.28f;
            else
            {
                burstPos = sample + Vector3.up * 0.32f;
                burstNormal = normal;
            }

            float delay = 0.035f + i * 0.038f + Random.Range(0f, 0.03f);
            float scale = Random.Range(1.3f, 1.65f);
            bool lightOn = (i % 2) == 0;
            StartCoroutine(DelayedFireImpact(delay, burstPos, burstNormal, scale, lightOn));
        }

        DamageEnemiesInSphere(point + Vector3.up * 0.5f, def.radius, 70, 3.0f);
        Recoil(2.2f, 0.85f);
    }

    private IEnumerator DelayedFireImpact(float delay, Vector3 position, Vector3 normal, float scale, bool lightOn)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        Quaternion rot = Quaternion.FromToRotation(Vector3.up, normal) *
                         Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        PowerVfx.Spawn("PW_FireImpact", position, rot, scale, 2.3f, 0.25f, lightOn);
    }

    // ------------------------------------------------------------------
    // SWORD RAIN
    // ------------------------------------------------------------------

    private void ExecuteSwordRain(PowerDefinition def, Vector3 point, Vector3 normal)
    {
        DamageEnemiesInSphere(point + Vector3.up * 0.5f, def.radius, 80, 3.6f);
        StartCoroutine(SwordRainRoutine(point, normal));
        Recoil(1.2f, 0.45f);
    }

    private IEnumerator SwordRainRoutine(Vector3 center, Vector3 normal)
    {
        const int count = 8;
        const float swordScale = 2.4f;
        const float tipLocal = 1.05f * swordScale;
        const float embed = 0.28f;

        Vector3[] lands = new Vector3[count];
        Vector3[] norms = new Vector3[count];
        Transform[] swords = new Transform[count];
        Vector3[] startPos = new Vector3[count];
        Vector3[] endPos = new Vector3[count];
        Quaternion[] startRot = new Quaternion[count];
        Quaternion[] endRot = new Quaternion[count];
        float[] delays = new float[count];
        float[] durations = new float[count];
        bool[] landed = new bool[count];
        float[] landTimes = new float[count];

        GameObject prefab = PowerVfx.GetPrefab("PW_Sword");
        float baseAngle = Random.Range(0f, Mathf.PI * 2f);
        float spread = Mathf.Max(1f, 2.75f);

        for (int i = 0; i < count; i++)
        {
            float r = spread * Mathf.Sqrt((i + 0.35f) / count);
            float a = baseAngle + i * 2.39996f + Random.Range(-0.16f, 0.16f);
            Vector3 flat = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Mathf.Min(r, 2.8f);

            Vector3 lp;
            Vector3 ln;
            if (!TryGroundSnap(flat, center.y, out lp, out ln))
            {
                lp = new Vector3(flat.x, center.y, flat.z);
                ln = normal;
            }
            lands[i] = lp + Vector3.up * 0.01f;
            norms[i] = ln;

            float yaw = Random.Range(0f, 360f);
            float tilt = Random.Range(6f, 15f);
            endRot[i] = Quaternion.Euler(180f + tilt, yaw, 0f);
            endPos[i] = lands[i] - (endRot[i] * Vector3.up) * (tipLocal - embed);

            Vector3 perp = new Vector3(Mathf.Cos(a + Mathf.PI * 0.5f), 0f, Mathf.Sin(a + Mathf.PI * 0.5f));
            startPos[i] = endPos[i] + Vector3.up * Random.Range(8.5f, 10.5f) + perp * Random.Range(-0.7f, 0.7f);
            startRot[i] = Quaternion.Euler(180f + Random.Range(-45f, 45f), yaw + Random.Range(-80f, 80f), Random.Range(-40f, 40f));
            delays[i] = i * 0.035f + Random.Range(0f, 0.05f);
            durations[i] = Random.Range(0.46f, 0.59f);

            if (prefab == null) continue;

            GameObject go = Instantiate(prefab, startPos[i], startRot[i]);
            go.name = "PowerSwordFall";
            go.transform.localScale = Vector3.one * swordScale;
            swords[i] = go.transform;
        }

        float elapsed = 0f;
        while (true)
        {
            elapsed += Time.deltaTime;
            bool active = false;

            for (int i = 0; i < count; i++)
            {
                Transform t = swords[i];
                if (t == null) continue;

                if (!landed[i])
                {
                    active = true;
                    float local = elapsed - delays[i];
                    if (local < 0f) continue;

                    float p = Mathf.Clamp01(local / durations[i]);
                    float eased = p * p * (1.45f - 0.45f * p);
                    t.position = Vector3.Lerp(startPos[i], endPos[i], eased);
                    t.rotation = Quaternion.Slerp(startRot[i], endRot[i], p);

                    if (p >= 0.999f)
                    {
                        t.position = endPos[i];
                        t.rotation = endRot[i];
                        landed[i] = true;
                        landTimes[i] = elapsed;

                        Quaternion hitRot = Quaternion.FromToRotation(Vector3.up, norms[i]) *
                                            Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                        PowerVfx.Spawn("PW_SwordHit", lands[i] + norms[i] * 0.04f, hitRot,
                            1.15f, 2.4f, 0.15f);
                        DamageEnemiesInSphere(lands[i] + Vector3.up * 0.5f, 1.6f, 30, 3f);
                    }
                }
                else
                {
                    float since = elapsed - landTimes[i];
                    if (since > 1.35f)
                    {
                        float shrink = Mathf.Clamp01((since - 1.35f) / 0.22f);
                        t.localScale = Vector3.one * swordScale * (1f - shrink);
                        if (shrink >= 1f)
                        {
                            Destroy(t.gameObject);
                            swords[i] = null;
                            continue;
                        }
                    }
                    active = true;
                }
            }

            if (!active) break;
            yield return null;
        }
    }

    // ------------------------------------------------------------------
    // SMOKE DRAIN
    // ------------------------------------------------------------------

    private void ExecuteSmokeDrain(PowerDefinition def, Vector3 point, Vector3 normal)
    {
        const float duration = 2.8f;

        PowerVfx.Spawn("PW_SmokeVortex", point + Vector3.up * 0.05f,
            Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), 0.9f, duration + 0.25f, 0.2f, true);

        GameObject hazardGo = new GameObject("PowerSmokeDrainHazard");
        hazardGo.transform.position = point;
        PowerAreaHazard hazard = hazardGo.AddComponent<PowerAreaHazard>();
        hazard.center = point;
        hazard.radius = def.radius;
        hazard.duration = duration;
        hazard.firstTickDelay = 0.25f;
        hazard.tickInterval = 0.5f;
        hazard.damagePerTick = 22;
        hazard.healFraction = 0.35f;
        hazard.verticalTolerance = 3.2f;
        // The looping vortex covers the whole hazard duration on its own, so
        // no extra pulse copies are spawned (keeps mobile overdraw low).
        hazard.pulseVfx = null;
        hazard.Begin();

        Recoil(0.4f, 0.15f);
    }

    // ------------------------------------------------------------------
    // ARROW SPIKES
    // ------------------------------------------------------------------

    private void ExecuteArrowSpikes(PowerDefinition def, Vector3 point, Vector3 normal)
    {
        DamageEnemiesInSphere(point + Vector3.up * 0.5f, def.radius, 55, 3.6f);
        StartCoroutine(ArrowSpikesRoutine(point, normal));
        Recoil(1.0f, 0.35f);
    }

    private IEnumerator ArrowSpikesRoutine(Vector3 center, Vector3 normal)
    {
        const int count = 7;
        const float arrowScale = 2.05f;
        const float tipLocal = 0.60f * arrowScale;

        Vector3[] lands = new Vector3[count];
        Vector3[] norms = new Vector3[count];
        Transform[] arrows = new Transform[count];
        TrailRenderer[] trails = new TrailRenderer[count];
        Vector3[] startPos = new Vector3[count];
        Vector3[] endPos = new Vector3[count];
        Quaternion[] startRot = new Quaternion[count];
        Quaternion[] endRot = new Quaternion[count];
        float[] delays = new float[count];
        float[] durations = new float[count];
        bool[] landed = new bool[count];
        float[] landTimes = new float[count];

        List<Transform> traps = new List<Transform>(count);
        List<float> trapBorn = new List<float>(count);
        List<Vector3> trapScales = new List<Vector3>(count);

        GameObject arrowPrefab = PowerVfx.GetPrefab("PW_Arrow");
        GameObject trapPrefab = PowerVfx.GetPrefab("PW_ArrowSpikeTrap");
        float baseAngle = Random.Range(0f, Mathf.PI * 2f);

        for (int i = 0; i < count; i++)
        {
            float r = 2.65f * Mathf.Sqrt((i + 0.3f) / count);
            float a = baseAngle + i * 2.39996f + Random.Range(-0.2f, 0.2f);
            Vector3 flat = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Mathf.Min(r, 2.75f);

            Vector3 lp;
            Vector3 ln;
            if (!TryGroundSnap(flat, center.y, out lp, out ln))
            {
                lp = new Vector3(flat.x, center.y, flat.z);
                ln = normal;
            }
            lands[i] = lp + Vector3.up * 0.01f;
            norms[i] = ln;

            float yaw = Random.Range(0f, 360f);
            float tilt = Random.Range(5f, 14f);
            endRot[i] = Quaternion.Euler(180f + tilt, yaw, 0f);
            endPos[i] = lands[i] - (endRot[i] * Vector3.up) * (tipLocal - 0.14f);

            Vector3 perp = new Vector3(Mathf.Cos(a + Mathf.PI * 0.5f), 0f, Mathf.Sin(a + Mathf.PI * 0.5f));
            startPos[i] = endPos[i] + Vector3.up * Random.Range(7.5f, 9f) + perp * Random.Range(-0.5f, 0.5f);
            startRot[i] = Quaternion.Euler(180f + Random.Range(-30f, 30f), yaw + Random.Range(-60f, 60f), Random.Range(-25f, 25f));
            delays[i] = i * 0.03f + Random.Range(0f, 0.05f);
            durations[i] = Random.Range(0.36f, 0.46f);

            if (arrowPrefab == null) continue;

            GameObject go = Instantiate(arrowPrefab, startPos[i], startRot[i]);
            go.name = "PowerArrowFall";
            go.transform.localScale = Vector3.one * arrowScale;

            TrailRenderer tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.16f;
            tr.startWidth = 0.22f;
            tr.endWidth = 0.03f;
            tr.minVertexDistance = 0.08f;
            tr.alignment = LineAlignment.View;
            tr.textureMode = LineTextureMode.Stretch;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.sharedMaterial = CombatVfx.TrailMaterial;
            tr.startColor = new Color(0.96f, 1f, 0.82f, 0.85f);
            tr.endColor = new Color(0.62f, 0.9f, 0.46f, 0f);
            tr.numCapVertices = 2;

            arrows[i] = go.transform;
            trails[i] = tr;
        }

        float elapsed = 0f;
        while (true)
        {
            elapsed += Time.deltaTime;
            bool active = false;

            for (int i = 0; i < count; i++)
            {
                Transform t = arrows[i];
                if (t == null) continue;

                if (!landed[i])
                {
                    active = true;
                    float local = elapsed - delays[i];
                    if (local < 0f) continue;

                    float p = Mathf.Clamp01(local / durations[i]);
                    float eased = p * p * (1.45f - 0.45f * p);
                    t.position = Vector3.Lerp(startPos[i], endPos[i], eased);
                    t.rotation = Quaternion.Slerp(startRot[i], endRot[i], p);

                    if (p >= 0.999f)
                    {
                        t.position = endPos[i];
                        t.rotation = endRot[i];
                        landed[i] = true;
                        landTimes[i] = elapsed;

                        if (trails[i] != null)
                        {
                            trails[i].emitting = false;
                            trails[i].time = 0.1f;
                        }

                        if (trapPrefab != null)
                        {
                            Quaternion trapRot = Quaternion.FromToRotation(Vector3.up, norms[i]) *
                                                 Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                            GameObject trap = Instantiate(trapPrefab, lands[i] + norms[i] * 0.02f, trapRot);
                            trap.name = "PowerArrowSpike";
                            float sc = 1.0f * Random.Range(0.92f, 1.08f);
                            Vector3 target = new Vector3(sc, sc, sc);
                            trap.transform.localScale = target * 0.15f;
                            traps.Add(trap.transform);
                            trapBorn.Add(elapsed);
                            trapScales.Add(target);
                        }

                        CombatVfx.SpawnBulletImpact(lands[i] + norms[i] * 0.06f, norms[i], 0.85f);
                        DamageEnemiesInSphere(lands[i] + Vector3.up * 0.5f, 1.6f, 25, 3f);
                    }
                }
                else
                {
                    float since = elapsed - landTimes[i];
                    if (since > 1.25f)
                    {
                        float shrink = Mathf.Clamp01((since - 1.25f) / 0.2f);
                        t.localScale = Vector3.one * arrowScale * (1f - shrink);
                        if (shrink >= 1f)
                        {
                            Destroy(t.gameObject);
                            arrows[i] = null;
                            continue;
                        }
                    }
                    active = true;
                }
            }

            for (int j = traps.Count - 1; j >= 0; j--)
            {
                Transform trap = traps[j];
                if (trap == null)
                {
                    traps.RemoveAt(j);
                    trapBorn.RemoveAt(j);
                    trapScales.RemoveAt(j);
                    continue;
                }

                active = true;
                float age = elapsed - trapBorn[j];
                Vector3 target = trapScales[j];

                if (age < 0.09f)
                    trap.localScale = target * Mathf.Lerp(0.15f, 1.14f, age / 0.09f);
                else if (age < 0.22f)
                    trap.localScale = target * Mathf.Lerp(1.14f, 1f, (age - 0.09f) / 0.13f);
                else if (age < 1.55f)
                    trap.localScale = target;
                else
                {
                    float shrink = Mathf.Clamp01((age - 1.55f) / 0.2f);
                    trap.localScale = target * (1f - shrink);
                    if (shrink >= 1f)
                    {
                        Destroy(trap.gameObject);
                        traps.RemoveAt(j);
                        trapBorn.RemoveAt(j);
                        trapScales.RemoveAt(j);
                    }
                }
            }

            if (!active) break;
            yield return null;
        }
    }

    // ------------------------------------------------------------------
    // TARGETING
    // ------------------------------------------------------------------

    private Transform GetPlayerTransform()
    {
        if (playerController != null) return playerController.transform;
        if (playerVitals != null) return playerVitals.transform;
        return null;
    }

    private Camera GetCamera()
    {
        if (cachedCamera != null) return cachedCamera;

        if (playerController == null) playerController = MobilePlayerController.instance;
        if (playerController == null) playerController = Object.FindFirstObjectByType<MobilePlayerController>();

        if (playerController != null)
        {
            if (playerController.cameraHolder != null)
                cachedCamera = playerController.cameraHolder.GetComponent<Camera>();
            if (cachedCamera == null)
                cachedCamera = playerController.GetComponentInChildren<Camera>(true);
        }
        if (cachedCamera == null) cachedCamera = Camera.main;
        return cachedCamera;
    }

    private bool GetPlayerFeet(out Vector3 feet)
    {
        Transform t = GetPlayerTransform();
        if (t == null)
        {
            feet = Vector3.zero;
            return false;
        }

        CharacterController cc = t.GetComponent<CharacterController>();
        Vector3 p = t.position;
        p.y = cc != null ? cc.bounds.min.y : p.y;
        feet = p;
        return true;
    }

    private Vector3 GetPlayerFlatForward()
    {
        Transform t = GetPlayerTransform();
        if (t == null) return Vector3.forward;
        Vector3 f = t.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.0001f) return Vector3.forward;
        return f.normalized;
    }

    private void UpdateTargeting()
    {
        PowerDefinition def = PowerCatalog.Get(armedPower);
        if (def == null) return;

        if (indicator == null || indicatorPower != armedPower)
        {
            DestroyIndicator();
            indicator = PowerVfx.CreateIndicator(def);
            indicatorPower = armedPower;
        }

        Camera cam = GetCamera();
        Vector3 feet;
        if (!GetPlayerFeet(out feet) || cam == null)
        {
            hasTarget = false;
            return;
        }

        Vector3 point;
        Vector3 normal;
        bool inRange;
        ComputeTarget(cam, feet, def, out point, out normal, out inRange);

        targetPoint = point;
        targetNormal = normal;
        targetInRange = inRange;
        hasTarget = true;

        Quaternion rot = Quaternion.FromToRotation(Vector3.up, normal);
        indicator.root.transform.SetPositionAndRotation(point + normal * 0.03f, rot);
        indicator.Configure(def.accent, def.radius, def.previewScale);
        indicator.Pulse(Time.unscaledTime, inRange);
    }

    private void ComputeTarget(Camera cam, Vector3 feet, PowerDefinition def,
        out Vector3 point, out Vector3 normal, out bool inRange)
    {
        Vector3 camPos = cam.transform.position;
        Vector3 dir = cam.transform.forward;

        // Intersect the crosshair ray with the horizontal plane under the
        // player's feet, then clamp to the power's cast range.
        Vector3 flatAim;
        if (dir.y < -0.015f)
        {
            float t = (feet.y - camPos.y) / dir.y;
            if (t < 0f) t = 0f;
            flatAim = camPos + dir * t;
        }
        else
        {
            Vector3 flatDirFallback = dir;
            flatDirFallback.y = 0f;
            if (flatDirFallback.sqrMagnitude < 0.0001f) flatDirFallback = GetPlayerFlatForward();
            flatDirFallback.Normalize();
            flatAim = feet + flatDirFallback * 4f;
        }

        Vector3 delta = flatAim - feet;
        delta.y = 0f;
        float dist = delta.magnitude;
        inRange = dist <= def.range + 0.001f;

        // Aim assist: when the crosshair is close to a ground enemy inside the
        // lock-on range, place the ground marker under that enemy so mobile
        // players do not have to fight the stick for pixel-perfect placement.
        // The lock check ignores player altitude and the marker snaps around
        // the enemy itself, so ground enemies stay lockable from the air.
        AimAssist.AssistTarget assist;
        if (AimAssist.TryFindTarget(cam, PowerAimAssistAngle, PowerAimAssistMaxDistance, out assist))
        {
            Vector3 enemyPosition = assist.root != null ? assist.root.position : assist.aimPoint;
            Vector3 toEnemy = enemyPosition - feet;
            toEnemy.y = 0f;
            float enemyDistance = toEnemy.magnitude;

            if (enemyDistance <= def.range + PowerAimAssistRangeBonus)
            {
                Vector3 enemySnapped;
                Vector3 enemySnappedNormal;
                if (TryGroundSnap(enemyPosition, enemyPosition.y, out enemySnapped, out enemySnappedNormal))
                {
                    point = enemySnapped;
                    normal = enemySnappedNormal;
                }
                else
                {
                    point = enemyPosition;
                    normal = Vector3.up;
                }

                inRange = true;
                return;
            }
        }

        Vector3 flatDir = dist > 0.001f ? delta / dist : GetPlayerFlatForward();
        float clampedDist = Mathf.Clamp(dist, 1.2f, def.range);
        Vector3 candidate = feet + flatDir * clampedDist;

        Vector3 snapped;
        Vector3 snappedNormal;
        if (TryGroundSnap(candidate, feet.y, out snapped, out snappedNormal))
        {
            point = snapped;
            normal = snappedNormal;
        }
        else
        {
            point = candidate;
            normal = Vector3.up;
        }
    }

    public static bool TryGroundSnap(Vector3 around, float fallbackY, out Vector3 point, out Vector3 normal)
    {
        float originY = Mathf.Max(fallbackY, around.y) + 5f;
        Vector3 origin = new Vector3(around.x, originY, around.z);

        int count = Physics.RaycastNonAlloc(origin, Vector3.down, SnapHits, 80f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        point = new Vector3(around.x, fallbackY, around.z);
        normal = Vector3.up;

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = SnapHits[i];
            if (hit.collider == null || !IsWorldCollider(hit.collider)) continue;
            if (hit.distance < best)
            {
                best = hit.distance;
                point = hit.point;
                normal = hit.normal.sqrMagnitude > 0.01f ? hit.normal.normalized : Vector3.up;
                found = true;
            }
        }

        return found;
    }

    private static bool IsWorldCollider(Collider c)
    {
        if (c == null || c.isTrigger) return false;
        if (PlayerVitals.instance != null && c.transform.IsChildOf(PlayerVitals.instance.transform)) return false;
        if (c.GetComponentInParent<PlayerVitals>() != null) return false;
        if (c.GetComponentInParent<EnemyAI>() != null) return false;
        if (c.GetComponentInParent<FlyingEnemy>() != null) return false;
        return true;
    }

    private void DestroyIndicator()
    {
        if (indicator != null)
        {
            indicator.Destroy();
            indicator = null;
        }
    }

    private void Recoil(float pitch, float yawAmount)
    {
        if (playerController == null) playerController = MobilePlayerController.instance;
        if (playerController == null) return;
        playerController.AddRecoil(pitch, Random.Range(-yawAmount, yawAmount));
    }

    // ------------------------------------------------------------------
    // DAMAGE HELPERS
    // ------------------------------------------------------------------

    /// <summary>
    /// Damages every active EnemyAI / FlyingEnemy collider inside the sphere
    /// once and returns the total damage applied.
    /// </summary>
    public static int DamageEnemiesInSphere(Vector3 center, float radius, int damage, float verticalTolerance = 3f)
    {
        if (damage <= 0 || radius <= 0f) return 0;

        HitEnemies.Clear();
        HitFlyers.Clear();

        int mask = ~0;
        int count = Physics.OverlapSphereNonAlloc(center, radius, OverlapHits, mask, QueryTriggerInteraction.Collide);
        int total = 0;

        for (int i = 0; i < count; i++)
        {
            Collider col = OverlapHits[i];
            if (col == null) continue;

            EnemyAI enemy = col.GetComponentInParent<EnemyAI>();
            if (enemy != null)
            {
                if (HitEnemies.Contains(enemy)) continue;
                if (Mathf.Abs(enemy.transform.position.y - center.y) > verticalTolerance + 1.5f) continue;
                HitEnemies.Add(enemy);
                enemy.TakeDamage(damage);
                total += damage;
                continue;
            }

            FlyingEnemy flyer = col.GetComponentInParent<FlyingEnemy>();
            if (flyer != null)
            {
                if (HitFlyers.Contains(flyer)) continue;
                HitFlyers.Add(flyer);
                flyer.TakeDamage(damage);
                total += damage;
            }
        }

        return total;
    }

    /// <summary>
    /// Damages every enemy within radius of the ground line from start to
    /// end once. Used by the burning trail left by Fire Blast.
    /// </summary>
    public static int DamageEnemiesAlongSegment(Vector3 start, Vector3 end, float radius, int damage, float verticalTolerance = 2.6f)
    {
        if (damage <= 0 || radius <= 0f) return 0;

        HitEnemies.Clear();
        HitFlyers.Clear();

        Vector3 flat = end - start;
        flat.y = 0f;
        float length = flat.magnitude;
        Vector3 dir = length > 0.001f ? flat / length : Vector3.forward;
        int steps = Mathf.Max(1, Mathf.CeilToInt(length / Mathf.Max(0.5f, radius * 0.75f)));
        int total = 0;

        for (int s = 0; s <= steps; s++)
        {
            float t = s / (float)steps;
            Vector3 sample = Vector3.Lerp(start, end, t);
            sample.y += 0.5f;

            int count = Physics.OverlapSphereNonAlloc(sample, radius, OverlapHits, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                Collider col = OverlapHits[i];
                if (col == null) continue;

                EnemyAI enemy = col.GetComponentInParent<EnemyAI>();
                if (enemy != null)
                {
                    if (HitEnemies.Contains(enemy)) continue;
                    Vector3 pos = enemy.transform.position;
                    float along = length > 0.001f
                        ? Mathf.Clamp01(((pos.x - start.x) * flat.x + (pos.z - start.z) * flat.z) / (length * length))
                        : 0f;
                    float trailY = Mathf.Lerp(start.y, end.y, along);
                    if (Mathf.Abs(pos.y - trailY) > verticalTolerance + 1.5f) continue;
                    Vector3 onLine = new Vector3(start.x, 0f, start.z) + dir * (along * length);
                    Vector2 diff = new Vector2(pos.x - onLine.x, pos.z - onLine.z);
                    if (diff.sqrMagnitude > radius * radius) continue;
                    HitEnemies.Add(enemy);
                    enemy.TakeDamage(damage);
                    total += damage;
                    continue;
                }

                FlyingEnemy flyer = col.GetComponentInParent<FlyingEnemy>();
                if (flyer != null)
                {
                    if (HitFlyers.Contains(flyer)) continue;
                    Vector3 pos = flyer.transform.position;
                    float along = length > 0.001f
                        ? Mathf.Clamp01(((pos.x - start.x) * flat.x + (pos.z - start.z) * flat.z) / (length * length))
                        : 0f;
                    float trailY = Mathf.Lerp(start.y, end.y, along);
                    if (Mathf.Abs(pos.y - trailY) > verticalTolerance + 1.5f) continue;
                    Vector3 onLine = new Vector3(start.x, 0f, start.z) + dir * (along * length);
                    Vector2 diff = new Vector2(pos.x - onLine.x, pos.z - onLine.z);
                    if (diff.sqrMagnitude > radius * radius) continue;
                    HitFlyers.Add(flyer);
                    flyer.TakeDamage(damage);
                    total += damage;
                }
            }
        }

        return total;
    }
}
