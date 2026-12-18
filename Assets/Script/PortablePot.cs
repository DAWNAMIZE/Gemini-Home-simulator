using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class PortablePot : MonoBehaviour, IInteractable 
{
    [Header("Data")]
    public Recipe currentDish;
    public CookingState state = CookingState.Empty;

    [Header("Visuals")]
    public MeshRenderer foodMesh;       // The generic liquid inside the pot
    public GameObject steamParticles;

    [Header("Smoke")]
    [Tooltip("Optional local offset for the smoke emitter. Leave at zero to " +
             "place it automatically above the pot.")]
    public Vector3 smokeLocalOffset = Vector3.zero;

    [Tooltip("Smoke puffs per second while the pot is cooking.")]
    public float smokeEmissionRate = 14f;

    [Tooltip("Scales the size of each smoke puff.")]
    public float smokePuffScale = 1f;

    [Tooltip("Authored smoke prefab (Smoke ground). Falls back to a runtime " +
             "puff when empty.")]
    public GameObject smokePrefab;

    [Tooltip("Base scale applied to the authored smoke prefab.")]
    public float smokePrefabScale = 0.075f;

    [Header("Audio (Optional)")]
    [Tooltip("Played when the pot is placed on the stove.")]
    public AudioClip placedSound;

    [Tooltip("Looped while the pot is cooking. A generated simmer is used " +
             "when this is empty.")]
    public AudioClip cookingLoopSound;

    [Tooltip("Played when the food finishes cooking. A generated chime is " +
             "used when this is empty.")]
    public AudioClip foodReadySound;

    [Range(0f, 1f)] public float audioVolume = 1f;

    [Tooltip("Optional AudioSource. One is added automatically when left empty.")]
    public AudioSource audioSource;

    [Header("Loading Bar UI")]
    public GameObject potUICanvas;      // The canvas above the pot
    public Slider cookingProgressBar;   // Drag your UI Slider here

    [Header("Spawning")]
    [Tooltip("Drag the empty GameObject where the plate should appear")]
    public Transform finishedDishSpawnPoint; // THE FIX: This variable is now correctly declared!

    [Header("Held Pose")]
    [Tooltip("Where the pot sits relative to the player's HoldPosition.")]
    public Vector3 heldLocalPosition = new Vector3(0f, 0.06f, 0.2f);
    public Vector3 heldLocalEuler = new Vector3(0f, 180f, 0f);
    [Tooltip("Largest pot dimension while held, in metres.")]
    public float heldMaxSize = 0.45f;

    private Vector3 originalLocalScale;
    private bool heldScaleCaptured;

    private bool pickupMetricsCaptured;
    private Vector3 pickupLocalCenter;
    private float pickupLargestWorldSize;

    private MeshRenderer dynamicRenderer;
    private Mesh dynamicMesh;
    private AudioClip activeCookingClip;

    public enum CookingState { Empty, Cooking, Cooked }

    void Start()
    {
        ResolveVisuals();

        // BuildDynamicVisual is deferred until pickup: static batching has not
        // finished combining meshes yet during Start, and the combined mesh is
        // not readable. CapturePickupMetrics calls it once the scene is live.

        if (potUICanvas != null) potUICanvas.SetActive(false);
        SetSmokeActive(false);
        if (foodMesh != null) foodMesh.enabled = false;
    }

    /// <summary>
    /// The pot model is part of a static batch, so its renderer stays at the
    /// position where the scene was batched and cannot follow the hand. Pull
    /// the pot's submesh out of the combined mesh into a normal renderer that
    /// can move, then hide the static one.
    /// </summary>
    private void BuildDynamicVisual()
    {
        if (dynamicRenderer != null) return;

        MeshRenderer source = FindPotSource(out MeshFilter sourceFilter);
        if (source == null || sourceFilter == null) return;

        // If static batching has not run yet, the pot still owns a normal,
        // readable mesh. Copy it immediately and hide the original so a late
        // static batch can never leave a pot behind on the table.
        if (!source.isPartOfStaticBatch)
        {
            BuildCopyVisual(source, sourceFilter);
            return;
        }

        Mesh combined = sourceFilter.sharedMesh;
        int submesh = source.subMeshStartIndex;
        if (submesh < 0 || submesh >= combined.subMeshCount) return;

        try
        {
            int[] indices = combined.GetIndices(submesh);
            if (indices == null || indices.Length == 0) return;

            Vector3[] vertices = combined.vertices;
            Vector3[] normals = combined.normals;
            Vector2[] uvs = combined.uv;

            Matrix4x4 worldToLocal = transform.worldToLocalMatrix;
            Matrix4x4 normalMatrix = worldToLocal.inverse.transpose;

            Dictionary<int, int> remap = new Dictionary<int, int>(indices.Length);
            List<Vector3> newVertices = new List<Vector3>(indices.Length);
            List<Vector3> newNormals = new List<Vector3>(indices.Length);
            List<Vector2> newUVs = new List<Vector2>(indices.Length);
            List<int> newIndices = new List<int>(indices.Length);

            for (int i = 0; i < indices.Length; i++)
            {
                int vertexIndex = indices[i];
                int mapped;

                if (!remap.TryGetValue(vertexIndex, out mapped))
                {
                    mapped = newVertices.Count;
                    remap[vertexIndex] = mapped;

                    newVertices.Add(worldToLocal.MultiplyPoint3x4(vertices[vertexIndex]));

                    if (normals != null && normals.Length == vertices.Length)
                    {
                        newNormals.Add(normalMatrix.MultiplyVector(normals[vertexIndex]).normalized);
                    }

                    if (uvs != null && uvs.Length == vertices.Length)
                        newUVs.Add(uvs[vertexIndex]);
                }

                newIndices.Add(mapped);
            }

            dynamicMesh = new Mesh();
            dynamicMesh.name = "PotDynamic";
            dynamicMesh.SetVertices(newVertices);

            if (newNormals.Count == newVertices.Count)
                dynamicMesh.SetNormals(newNormals);

            if (newUVs.Count == newVertices.Count)
                dynamicMesh.SetUVs(0, newUVs);

            dynamicMesh.SetTriangles(newIndices, 0);
            dynamicMesh.RecalculateBounds();

            if (newNormals.Count != newVertices.Count)
                dynamicMesh.RecalculateNormals();

            GameObject visual = new GameObject("DynamicPotVisual");
            visual.transform.SetParent(transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;

            MeshFilter filter = visual.AddComponent<MeshFilter>();
            filter.sharedMesh = dynamicMesh;

            dynamicRenderer = visual.AddComponent<MeshRenderer>();
            CopyRendererSettings(source, dynamicRenderer);

            source.enabled = false;
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning("PortablePot: could not build a movable pot visual: " +
                             exception.Message);
        }
    }

    /// <summary>
    /// Prefers the renderer that already belongs to the scene's static batch.
    /// If batching has not happened yet, falls back to the largest enabled pot
    /// mesh so a small decoration can never be mistaken for the pot body.
    /// </summary>
    private MeshRenderer FindPotSource(out MeshFilter sourceFilter)
    {
        MeshRenderer fallback = null;
        MeshFilter fallbackFilter = null;
        float fallbackVolume = -1f;

        MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);
        foreach (MeshRenderer renderer in renderers)
        {
            if (renderer == null || !renderer.enabled) continue;
            if (foodMesh != null && renderer == foodMesh) continue;

            string n = renderer.gameObject.name.ToLowerInvariant();
            if (n.Contains("liquid") || n.Contains("food") || n.Contains("soup"))
                continue;

            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;

            if (renderer.isPartOfStaticBatch)
            {
                sourceFilter = filter;
                return renderer;
            }

            Bounds meshBounds = filter.sharedMesh.bounds;
            float volume = meshBounds.size.x * meshBounds.size.y * meshBounds.size.z;
            if (volume > fallbackVolume)
            {
                fallbackVolume = volume;
                fallback = renderer;
                fallbackFilter = filter;
            }
        }

        sourceFilter = fallbackFilter;
        return fallback;
    }

    /// <summary>
    /// Duplicates an ordinary (not yet batched) pot renderer. The copy keeps
    /// the source's local transform and material so it can follow the hand
    /// while the original renderer is switched off.
    /// </summary>
    private void BuildCopyVisual(MeshRenderer source, MeshFilter sourceFilter)
    {
        GameObject visual = new GameObject("DynamicPotVisual");

        if (source.transform == transform)
        {
            visual.transform.SetParent(transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
        }
        else
        {
            visual.transform.SetParent(source.transform.parent, false);
            visual.transform.localPosition = source.transform.localPosition;
            visual.transform.localRotation = source.transform.localRotation;
            visual.transform.localScale = source.transform.localScale;
        }

        MeshFilter filter = visual.AddComponent<MeshFilter>();
        filter.sharedMesh = sourceFilter.sharedMesh;

        dynamicRenderer = visual.AddComponent<MeshRenderer>();
        CopyRendererSettings(source, dynamicRenderer);
        source.enabled = false;
    }

    private static void CopyRendererSettings(MeshRenderer source, MeshRenderer target)
    {
        target.sharedMaterials = source.sharedMaterials;
        target.shadowCastingMode = source.shadowCastingMode;
        target.receiveShadows = source.receiveShadows;
        target.lightProbeUsage = source.lightProbeUsage;
        target.reflectionProbeUsage = source.reflectionProbeUsage;
    }

    /// <summary>
    /// Finds the smoke effect and food renderer even when the inspector
    /// references were never wired. Prefers a child called CookingSmoke.
    /// </summary>
    private void ResolveVisuals()
    {
        if (steamParticles == null)
        {
            Transform smoke = FindDeepChild(transform, "CookingSmoke");
            if (smoke == null) smoke = FindDeepChild(transform, "VFX_Smoke");

            if (smoke == null)
            {
                ParticleSystem[] systems = GetComponentsInChildren<ParticleSystem>(true);
                foreach (ParticleSystem system in systems)
                {
                    if (system == null) continue;
                    if (system.gameObject.name.IndexOf("fire", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    smoke = system.transform;
                    break;
                }
            }

            if (smoke != null) steamParticles = smoke.gameObject;
        }

        if (foodMesh == null)
        {
            MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);
            foreach (MeshRenderer renderer in renderers)
            {
                if (renderer == null) continue;

                string n = renderer.gameObject.name.ToLowerInvariant();
                if (n.Contains("liquid") || n.Contains("food") || n.Contains("soup"))
                {
                    foodMesh = renderer;
                    break;
                }
            }
        }
    }

    private static Transform FindDeepChild(Transform parent, string name)
    {
        if (parent == null) return null;
        if (parent.name == name) return parent;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindDeepChild(parent.GetChild(i), name);
            if (found != null) return found;
        }

        return null;
    }

    // ------------------------------------------------------------------
    // HELD POSE
    // ------------------------------------------------------------------

    /// <summary>
    /// The stove can live on a different object than the pot's snap point, so
    /// searching parents is not enough. Clear any stove that still believes
    /// this pot is sitting on it.
    /// </summary>
    private void ClearStoveReference()
    {
        StoveSnapPoint[] stoves = Object.FindObjectsByType<StoveSnapPoint>(
            FindObjectsInactive.Include);

        foreach (StoveSnapPoint stove in stoves)
        {
            if (stove != null && stove.currentPotOnStove == gameObject)
                stove.currentPotOnStove = null;
        }
    }

    /// <summary>
    /// Captures the pot's size and visual centre while it is still standing in
    /// the world. Renderer bounds are reliable at this point; reading them
    /// after reparenting can return a stale frame and throw the pot away from
    /// the camera.
    /// </summary>
    public void CapturePickupMetrics()
    {
        CaptureHeldScale();
        BuildDynamicVisual();
        ClearStoveReference();

        pickupMetricsCaptured = false;

        if (!TryGetWorldRendererBounds(out Bounds worldBounds)) return;

        float largest = Mathf.Max(worldBounds.size.x,
            Mathf.Max(worldBounds.size.y, worldBounds.size.z));
        if (largest <= 0.0001f) return;

        pickupLargestWorldSize = largest;
        pickupLocalCenter = transform.InverseTransformPoint(worldBounds.center);
        pickupMetricsCaptured = true;
    }

    /// <summary>
    /// Parents the pot into the player's hand at a readable size and keeps its
    /// visual centre in front of the camera. The original scale is restored
    /// before the pot is placed back on the stove or dropped.
    /// </summary>
    public void ApplyHeldPose()
    {
        CaptureHeldScale();

        Quaternion rotation = Quaternion.Euler(heldLocalEuler);
        transform.localPosition = Vector3.zero;
        transform.localRotation = rotation;
        transform.localScale = originalLocalScale;

        if (!pickupMetricsCaptured)
        {
            transform.localPosition = heldLocalPosition;
            return;
        }

        if (heldMaxSize > 0.01f && pickupLargestWorldSize > 0.0001f)
        {
            float factor = Mathf.Clamp(
                heldMaxSize / pickupLargestWorldSize, 0.0001f, 20f);
            transform.localScale = originalLocalScale * factor;
        }

        Vector3 scaledCenter = Vector3.Scale(pickupLocalCenter, transform.localScale);
        transform.localPosition = heldLocalPosition - rotation * scaledCenter;
    }

    public void RestoreHeldPose()
    {
        if (heldScaleCaptured) transform.localScale = originalLocalScale;
    }

    private void CaptureHeldScale()
    {
        if (heldScaleCaptured) return;
        originalLocalScale = transform.localScale;
        heldScaleCaptured = true;
    }

    private bool TryGetWorldRendererBounds(out Bounds bounds)
    {
        if (dynamicMesh != null)
        {
            Bounds local = dynamicMesh.bounds;
            Matrix4x4 matrix = transform.localToWorldMatrix;
            Vector3 center = matrix.MultiplyPoint3x4(local.center);
            Vector3 extents = local.extents;
            Vector3 axisX = matrix.MultiplyVector(new Vector3(extents.x, 0f, 0f));
            Vector3 axisY = matrix.MultiplyVector(new Vector3(0f, extents.y, 0f));
            Vector3 axisZ = matrix.MultiplyVector(new Vector3(0f, 0f, extents.z));

            bounds = new Bounds(center, Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = center
                    + ((i & 1) == 0 ? axisX : -axisX)
                    + ((i & 2) == 0 ? axisY : -axisY)
                    + ((i & 4) == 0 ? axisZ : -axisZ);
                bounds.Encapsulate(corner);
            }

            return true;
        }

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        bounds = new Bounds(transform.position, Vector3.zero);
        bool found = false;

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                continue;

            if (!found)
            {
                bounds = renderer.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return found;
    }

    private void SetSmokeActive(bool active)
    {
        if (steamParticles == null) ResolveVisuals();
        if (steamParticles == null && active) EnsureSmokeEffect();
        if (steamParticles == null) return;

        steamParticles.SetActive(active);

        ParticleSystem[] systems = steamParticles.GetComponentsInChildren<ParticleSystem>(true);
        foreach (ParticleSystem system in systems)
        {
            if (system == null) continue;

            if (active)
                system.Play();
            else
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    /// <summary>
    /// Builds a small steam emitter when the pot has no authored VFX. The
    /// emitter is parented to the pot so it follows the pot onto the stove.
    /// </summary>
    private void EnsureSmokeEffect()
    {
        if (steamParticles != null) return;

        Vector3 offset = smokeLocalOffset == Vector3.zero
            ? CalculateSmokeAnchor()
            : smokeLocalOffset;

        if (smokePrefab != null)
        {
            steamParticles = CreatePrefabSmoke(offset);
            if (steamParticles != null) return;
        }

        steamParticles = CookingSmokeEffect.Create(
            transform, offset, smokeEmissionRate, smokePuffScale);
    }

    /// <summary>
    /// Instantiates the authored ground-smoke prefab above the pot. The prefab
    /// is scaled down and its emission rate matched to the pot so the same
    /// effect works for both the stove and a handheld pot.
    /// </summary>
    private GameObject CreatePrefabSmoke(Vector3 localPosition)
    {
        GameObject smoke = Instantiate(smokePrefab, transform);
        smoke.name = "CookingSmoke";
        smoke.SetActive(false);
        smoke.transform.localPosition = localPosition;
        smoke.transform.localRotation = Quaternion.identity;
        smoke.transform.localScale = Vector3.one *
            Mathf.Max(0.001f, smokePrefabScale) *
            Mathf.Max(0.01f, smokePuffScale);

        ParticleSystem[] systems =
            smoke.GetComponentsInChildren<ParticleSystem>(true);
        float requestedRate = Mathf.Max(1f, smokeEmissionRate);

        for (int i = 0; i < systems.Length; i++)
        {
            ParticleSystem system = systems[i];
            if (system == null) continue;

            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = false;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTimeMultiplier = requestedRate;

            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        return smoke;
    }

    /// <summary>Places the emitter just above the centre of the pot's mesh.</summary>
    private Vector3 CalculateSmokeAnchor()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        bool found = false;
        Bounds bounds = new Bounds(transform.position, Vector3.zero);

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null || !renderer.enabled) continue;
            if (renderer is ParticleSystemRenderer) continue;

            if (!found)
            {
                bounds = renderer.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        if (!found) return new Vector3(0f, 0.35f, 0f);

        // The pot model shares a combined mesh with other kitchen props, so
        // its bounds centre sits beside the pot. The floating progress canvas
        // is centred over the pot itself, which makes it a reliable x/z guide.
        Vector3 center = Vector3.zero;
        if (potUICanvas != null)
        {
            Vector3 canvasLocal = transform.InverseTransformPoint(
                potUICanvas.transform.position);
            center.x = canvasLocal.x;
            center.z = canvasLocal.z;
        }

        Vector3 localTop = transform.InverseTransformPoint(
            new Vector3(bounds.center.x, bounds.max.y, bounds.center.z));

        return new Vector3(center.x, localTop.y, center.z);
    }

    /// <summary>
    /// Checks every condition that would prevent cooking without changing any
    /// state. The cooking UI calls this before it consumes ingredients so a
    /// blocked pot can never eat the player's food.
    /// </summary>
    public bool CanStartCooking(Recipe dish, out string reason)
    {
        reason = null;

        if (dish == null)
        {
            reason = "Choose a dish first.";
            return false;
        }

        if (state != CookingState.Empty)
        {
            reason = state == CookingState.Cooked
                ? "The pot already holds a finished dish - collect it first."
                : "This pot is already cooking.";
            return false;
        }

        if (dish.finishedDishPrefab == null)
        {
            reason = "This recipe has no finished dish to serve.";
            return false;
        }

        // All four finished-dish points full: refuse to start another dish.
        DishSpawnManager manager = DishSpawnManager.GetOrCreate();
        if (manager != null && manager.SlotCount > 0 && !manager.HasFreeSlot)
        {
            reason = "All four dish slots are full - clear a slot before cooking.";
            return false;
        }

        // Four plates per wood load. Empty oven must be fed before cooking.
        OvenFuel fuel = OvenFuel.FindFor(this);
        if (fuel != null && !fuel.HasFuel)
        {
            reason = "The oven is out of fuel. Pick up wood and interact with the oven.";
            return false;
        }

        return true;
    }

    public void StartCooking(Recipe dish)
    {
        string reason;
        if (!CanStartCooking(dish, out reason))
        {
            if (dish == null) Debug.LogWarning("PortablePot: cannot cook a null recipe.");
            if (!string.IsNullOrEmpty(reason)) ToastUI.Show(reason);
            return;
        }

        currentDish = dish;
        state = CookingState.Cooking;
        
        if (foodMesh != null) foodMesh.enabled = true; 
        SetSmokeActive(true);
        if (potUICanvas != null) potUICanvas.SetActive(true);

        StartCookingAudio();

        // Start the loading bar coroutine
        StartCoroutine(CookRoutine());
    }

    /// <summary>Called by the stove socket when the pot is placed on it.</summary>
    public void PlayPlacedOnStoveSound()
    {
        if (placedSound == null) return;

        EnsureAudioSource();
        audioSource.PlayOneShot(placedSound, audioVolume);
    }

    private void StartCookingAudio()
    {
        AudioClip clip = cookingLoopSound != null
            ? cookingLoopSound
            : ProceduralAudio.CookingLoop;
        if (clip == null) return;

        EnsureAudioSource();
        activeCookingClip = clip;
        audioSource.clip = clip;
        audioSource.loop = true;
        audioSource.volume = audioVolume * 0.75f;
        audioSource.Play();
    }

    private void StopCookingAudio()
    {
        if (audioSource == null) return;

        if (activeCookingClip != null && audioSource.clip == activeCookingClip)
            audioSource.Stop();

        audioSource.loop = false;
        audioSource.clip = null;
        activeCookingClip = null;
    }

    private void PlayFoodReadySound()
    {
        AudioClip clip = foodReadySound != null
            ? foodReadySound
            : ProceduralAudio.ReadyChime;
        if (clip == null) return;

        EnsureAudioSource();
        audioSource.PlayOneShot(clip, audioVolume * 0.9f);
    }

    private void EnsureAudioSource()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f;
            audioSource.rolloffMode = AudioRolloffMode.Logarithmic;
            audioSource.minDistance = 1.2f;
            audioSource.maxDistance = 22f;
        }
    }

    private IEnumerator CookRoutine()
    {
        float timer = 0f;
        float cookTime = currentDish != null ? Mathf.Max(0.1f, currentDish.cookTime) : 0.1f;
        
        if (cookingProgressBar != null)
        {
            cookingProgressBar.maxValue = cookTime;
            cookingProgressBar.value = 0f;
        }

        while (timer < cookTime)
        {
            timer += Time.deltaTime;
            if (cookingProgressBar != null) cookingProgressBar.value = timer;
            yield return null; // Wait for the next frame
        }

        FinishCooking();
    }

    private void FinishCooking()
    {
        StopCookingAudio();
        PlayFoodReadySound();

        state = CookingState.Cooked;

        SetSmokeActive(false);
        if (potUICanvas != null) potUICanvas.SetActive(false);

        if (currentDish == null)
        {
            state = CookingState.Empty;
            if (foodMesh != null) foodMesh.enabled = false;
            return;
        }

        if (currentDish.finishedDishPrefab == null)
        {
            Debug.LogWarning("PortablePot: recipe '" + currentDish.recipeName +
                             "' has no finished dish prefab.");
            state = CookingState.Empty;
            currentDish = null;
            if (foodMesh != null) foodMesh.enabled = false;
            return;
        }

        // Try to fill the next free FinishedDishSpawnPoint. If every point is
        // occupied the pot stays cooked so the dish is not lost; tapping the
        // pot again retries the spawn.
        if (!TrySpawnCookedDish())
        {
            ToastUI.Show("All four dish slots are full - clear a slot to collect this dish.");
        }
    }

    private bool TrySpawnCookedDish()
    {
        if (currentDish == null || currentDish.finishedDishPrefab == null) return false;

        OvenFuel fuel = OvenFuel.FindFor(this);
        DishSpawnManager manager = DishSpawnManager.GetOrCreate();
        FoodDish spawned = null;

        if (manager != null && manager.SlotCount > 0)
        {
            spawned = manager.SpawnDish(currentDish.finishedDishPrefab, currentDish.recipeName);
        }
        else if (finishedDishSpawnPoint != null)
        {
            GameObject dish = Instantiate(currentDish.finishedDishPrefab,
                finishedDishSpawnPoint.position, finishedDishSpawnPoint.rotation);
            dish.name = currentDish.recipeName;
            spawned = FoodDish.Attach(dish, currentDish.recipeName);

            // Keep the plate glued to the marker instead of letting its
            // collider launch it off the table.
            if (spawned != null) spawned.PlaceAtSpawnPoint(finishedDishSpawnPoint);
        }
        else
        {
            Debug.LogWarning("PortablePot: no finished dish spawn points were found.");
        }

        if (spawned == null) return false;

        // One finished plate consumes one slot of the current wood load.
        if (fuel != null) fuel.ConsumePlate();

        state = CookingState.Empty;
        currentDish = null;
        if (foodMesh != null) foodMesh.enabled = false;
        return true;
    }

    public void Interact()
    {
        // Holding wood and tapping the pot feeds the oven behind it.
        OvenFuel fuel = OvenFuel.FindFor(this);
        if (fuel != null && fuel.TryInsertHeldWood()) return;

        // A cooked dish whose spawn was blocked can be collected on a later tap.
        if (state == CookingState.Cooked && currentDish != null)
        {
            string recipeName = currentDish.recipeName;
            if (TrySpawnCookedDish())
                ToastUI.Show("Finished " + recipeName + "!");
            else
                ToastUI.Show("All four dish slots are full - clear a slot first.");
            return;
        }

        // Pick up the empty pot if we aren't holding anything
        if (PlayerInventory.instance != null &&
            PlayerInventory.instance.IsHandEmpty &&
            state == CookingState.Empty)
        {
            // CapturePickupMetrics clears the stove reference before the pot
            // is reparented into the hand.
            PlayerInventory.instance.TryHoldPhysicalItem(gameObject);
        }
    }
}