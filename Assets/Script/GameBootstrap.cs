using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Runtime wiring for the survival house. Attaches the cooking, weapon, save,
/// sleep and repair components without editing the scene or prefab YAML.
/// Runs on every scene load and skips scenes without a player.
/// </summary>
public class GameBootstrap : MonoBehaviour
{
    private static GameBootstrap runner;

    private static readonly string[] KnownWeaponNames =
    {
        "Pistol_I", "Pistol_H", "Pistol_G", "Pistol_F", "Pistol_J",
        "Ax_01", "Dagger_01", "Sword_01", "Hammer_01"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        if (runner != null) return;

        GameObject go = new GameObject("GameBootstrap");
        DontDestroyOnLoad(go);
        runner = go.AddComponent<GameBootstrap>();

        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;

        runner.StartCoroutine(runner.SetupScene());
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (runner == null) return;
        runner.StartCoroutine(runner.SetupScene());
    }

    private IEnumerator SetupScene()
    {
        // Let every scene object finish Awake/Start before we wire into them.
        yield return null;

        PlayerInventory inventory = PlayerInventory.instance;
        if (inventory == null) inventory = Object.FindFirstObjectByType<PlayerInventory>();
        if (inventory == null) yield break; // main menu / empty scene

        RuntimeUI.EnsureEventSystem();
        EnsureGroundLayer();
        EnsureWallLayer();

        CustomerTray.AttachToSceneTrays();
        DishSpawnManager spawnManager = DishSpawnManager.GetOrCreate();
        if (spawnManager != null) spawnManager.DiscoverSpawnPoints();

        MoneyManager.GetOrCreate();
        IngredientBagUI.GetOrCreate();
        GroceryUI.GetOrCreate();
        EnsureMarketMan();
        EnsureIronPress();
        EnsureNavMesh();
        EnsureNavMeshLinks();

        if (FindSceneTransform("Customer-Seat-01") != null ||
            FindSceneTransform("Customer-tray-1") != null)
        {
            CustomerManager.GetOrCreate();
            ServeUI.GetOrCreate();
        }

        ConfigureWeaponPickups();
        EnsureBedSavePoint(inventory);
        EnsureOvenFuel();
        EnsureWoodPickups(inventory);
        EnsureSurvivalFog();

        WeaponHUD.GetOrCreate();
        SlotActionUI.GetOrCreate();
        PauseMenuUI.GetOrCreate();

        if (inventory.GetComponent<AutoShooter>() == null)
            inventory.gameObject.AddComponent<AutoShooter>();

        if (SaveGameManager.pendingContinue)
        {
            SaveGameManager.pendingContinue = false;
            SaveGameManager.LoadAndApply();
        }

        if (BackpackUIManager.instance != null) BackpackUIManager.instance.RefreshUI();
    }

    // ------------------------------------------------------------------
    // MARKET / NAVMESH
    // ------------------------------------------------------------------

    private static void EnsureMarketMan()
    {
        // The scene instance is a Market_Shopkeeper prefab, so look for the
        // component first and keep the old name as a fallback.
        MarketMan existing = Object.FindFirstObjectByType<MarketMan>(
            FindObjectsInactive.Include);
        if (existing != null) return;

        Transform market = FindSceneTransform("Market_Shopkeeper");
        if (market == null) market = FindSceneTransform("Market_Man");
        if (market == null) return;

        if (market.GetComponent<MarketMan>() == null)
            market.gameObject.AddComponent<MarketMan>();
    }

    /// <summary>
    /// Builds the iron press near the market when the scene does not already
    /// contain one. The machine recycles Scrap Iron into Iron Ingots.
    /// </summary>
    private static void EnsureIronPress()
    {
        if (Object.FindFirstObjectByType<IronPress>(
                FindObjectsInactive.Include) != null)
            return;

        Vector3 position = new Vector3(88f, -1.72f, 58f);
        if (Physics.Raycast(position + Vector3.up * 3f, Vector3.down,
                out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore))
            position.y = hit.point.y;

        GameObject root = new GameObject("IronPress");
        root.transform.position = position;
        root.transform.rotation = Quaternion.identity;

        CreatePart(root.transform, "Base", new Vector3(0f, 0.15f, 0f),
            new Vector3(1.2f, 0.3f, 1.1f), new Color(0.30f, 0.31f, 0.33f));
        CreatePart(root.transform, "Anvil", new Vector3(0f, 0.44f, 0.18f),
            new Vector3(0.95f, 0.22f, 0.72f), new Color(0.43f, 0.44f, 0.47f));
        CreatePart(root.transform, "Column", new Vector3(0f, 1.05f, -0.32f),
            new Vector3(0.34f, 1.5f, 0.34f), new Color(0.35f, 0.36f, 0.39f));
        CreatePart(root.transform, "TopBeam", new Vector3(0f, 1.78f, -0.08f),
            new Vector3(0.95f, 0.28f, 0.68f), new Color(0.31f, 0.32f, 0.35f));
        CreatePart(root.transform, "PressHead", new Vector3(0f, 1.42f, 0.18f),
            new Vector3(0.62f, 0.34f, 0.55f), new Color(0.56f, 0.57f, 0.61f));
        CreatePart(root.transform, "Hopper", new Vector3(0f, 2.02f, -0.08f),
            new Vector3(0.72f, 0.34f, 0.62f), new Color(0.46f, 0.29f, 0.20f));

        GameObject wheel = CreatePart(root.transform, "Flywheel",
            new Vector3(0.62f, 1.15f, -0.12f),
            new Vector3(0.42f, 0.06f, 0.42f),
            new Color(0.46f, 0.31f, 0.22f), PrimitiveType.Cylinder);
        wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        CreatePart(root.transform, "Handle", new Vector3(0.78f, 1.15f, 0.10f),
            new Vector3(0.08f, 0.08f, 0.42f), new Color(0.56f, 0.57f, 0.60f));
        CreatePart(root.transform, "Stripe", new Vector3(0f, 0.32f, 0.56f),
            new Vector3(1.05f, 0.08f, 0.03f), new Color(0.90f, 0.48f, 0.14f));

        // A small work lamp keeps the machine readable at night and marks it
        // as an interactive station from across the market.
        GameObject lamp = CreatePart(root.transform, "WorkLight",
            new Vector3(0f, 2.34f, 0.06f),
            new Vector3(0.15f, 0.15f, 0.15f),
            new Color(1f, 0.86f, 0.55f), PrimitiveType.Sphere);
        Renderer lampRenderer = lamp.GetComponent<Renderer>();
        Shader lampShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (lampShader == null) lampShader = Shader.Find("Unlit/Color");
        if (lampRenderer != null && lampShader != null)
        {
            Material lampMaterial = new Material(lampShader);
            Color bulbColor = new Color(1f, 0.82f, 0.52f);
            if (lampMaterial.HasProperty("_BaseColor"))
                lampMaterial.SetColor("_BaseColor", bulbColor);
            lampMaterial.color = bulbColor;
            lampRenderer.material = lampMaterial;
        }
        Light lampLight = lamp.AddComponent<Light>();
        lampLight.type = LightType.Point;
        lampLight.color = new Color(1f, 0.82f, 0.56f);
        lampLight.range = 8f;
        lampLight.intensity = 4.2f;
        lampLight.shadows = LightShadows.None;

        // A soft fill from the customer side keeps the press readable without
        // relying only on the small bulb above the hopper.
        GameObject fill = new GameObject("FrontFillLight");
        fill.transform.SetParent(root.transform, false);
        fill.transform.localPosition = new Vector3(0.55f, 1.25f, 1.65f);
        Light fillLight = fill.AddComponent<Light>();
        fillLight.type = LightType.Point;
        fillLight.color = new Color(1f, 0.90f, 0.76f);
        fillLight.range = 5f;
        fillLight.intensity = 2.2f;
        fillLight.shadows = LightShadows.None;

        // The visual parts are only decoration; one root collider keeps the
        // machine solid and gives the interaction ray a single clean target.
        foreach (Collider child in root.GetComponentsInChildren<Collider>())
            Object.Destroy(child);

        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0.08f, 1.05f, 0f);
        box.size = new Vector3(1.5f, 2.15f, 1.25f);

        root.AddComponent<IronPress>();
        SpawnTestScrap(root.transform);
    }

    /// <summary>
    /// Drops a small pallet of loose Scrap Iron beside the press so the
    /// recycling loop can be tried immediately without a market run.
    /// </summary>
    private static void SpawnTestScrap(Transform press)
    {
        GameObject scrapPrefab = IngredientCatalog.LoadPrefab(IronPress.ScrapIronName);
        if (scrapPrefab == null) return;

        CreatePart(press, "ScrapPallet", new Vector3(1.25f, 0.20f, 0.85f),
            new Vector3(0.80f, 0.40f, 0.70f), new Color(0.35f, 0.23f, 0.15f));

        Vector3[] offsets =
        {
            new Vector3(1.06f, 0.42f, 0.68f),
            new Vector3(1.43f, 0.42f, 0.70f),
            new Vector3(1.10f, 0.42f, 1.02f),
            new Vector3(1.44f, 0.42f, 1.00f)
        };

        for (int i = 0; i < offsets.Length; i++)
        {
            GameObject scrap = Object.Instantiate(scrapPrefab,
                press.position + offsets[i],
                Quaternion.Euler(0f, i * 47f, 0f));
            scrap.name = "Test Scrap Iron " + (i + 1);
            scrap.transform.localScale = Vector3.one * 1.3f;
        }
    }

    /// <summary>
    /// Puts the scene's terrain, house floors and outdoor platforms on the
    /// dedicated Ground layer so customers (and other ground probes) can tell
    /// walkable surfaces apart from rocks, tables and walls.
    /// </summary>
    private static void EnsureGroundLayer()
    {
        int groundLayer = LayerMask.NameToLayer("Ground");
        if (groundLayer < 0) return;

        Transform[] all = Object.FindObjectsByType<Transform>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (Transform item in all)
        {
            if (item == null || !item.gameObject.scene.IsValid()) continue;
            if (!IsWalkableSurface(item.name)) continue;

            if (item.gameObject.layer != groundLayer)
                item.gameObject.layer = groundLayer;

            EnsureFloorCollider(item);
        }
    }

    private static bool IsWalkableSurface(string name)
    {
        // Existing floors keep their original naming conventions...
        if (name == "Ground" ||
            name.StartsWith("Ground (") ||
            name.StartsWith("Floor") ||
            name.StartsWith("Terrain"))
            return true;

        // ...and any platform, patio, deck or extra house floor counts too,
        // wherever it appears in the name.
        return ContainsToken(name, "House-Floor") ||
               ContainsToken(name, "platform") ||
               ContainsToken(name, "patio") ||
               ContainsToken(name, "deck");
    }

    private static bool ContainsToken(string name, string token)
    {
        return name.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>
    /// A decorative floor mesh with no collider is invisible to the ground
    /// probe. Give it a box that matches its rendered footprint so customers
    /// can stand on it instead of falling through to whatever is below.
    /// </summary>
    private static void EnsureFloorCollider(Transform floor)
    {
        if (floor.GetComponent<Collider>() != null) return;

        Renderer renderer = floor.GetComponent<Renderer>();
        if (renderer == null) return;

        // Only fit wide, flat surfaces; thin upright decoration is not a
        // walkable floor.
        Vector3 worldSize = renderer.bounds.size;
        if (worldSize.x < 0.01f || worldSize.z < 0.01f) return;

        Bounds local = renderer.localBounds;
        BoxCollider box = floor.gameObject.AddComponent<BoxCollider>();
        box.center = local.center;
        box.size = local.size;
    }

    /// <summary>
    /// Puts fences and wall panels on the dedicated Wall layer. Doors stay on
    /// their authored layer so the interact raycast keeps seeing them, while
    /// customers can ignore wall tops when probing for walkable ground.
    /// </summary>
    private static void EnsureWallLayer()
    {
        int wallLayer = LayerMask.NameToLayer("Wall");
        if (wallLayer < 0) return;

        int groundLayer = LayerMask.NameToLayer("Ground");
        HashSet<Transform> roots = new HashSet<Transform>();

        Transform[] all = Object.FindObjectsByType<Transform>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (Transform item in all)
        {
            if (item == null || !item.gameObject.scene.IsValid()) continue;

            string name = item.name;
            if (name.IndexOf("wall", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                name.IndexOf("fence", System.StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            roots.Add(item);
        }

        foreach (Transform root in roots)
        {
            if (root == null) continue;

            foreach (Transform part in root.GetComponentsInChildren<Transform>(true))
            {
                if (part == null) continue;

                // Doors are interactable props, not wall geometry.
                if (part.GetComponent<Door>() != null) continue;
                if (part.GetComponentInParent<Door>() != null) continue;

                // Never let a fence child that doubles as a floor lose its
                // Ground layer.
                if (groundLayer >= 0 && part.gameObject.layer == groundLayer) continue;

                if (part.gameObject.layer != wallLayer)
                    part.gameObject.layer = wallLayer;
            }
        }
    }

    /// <summary>
    /// Guarantees a baked NavMesh exists. The scene ships with one, but a
    /// runtime bake keeps customers working if the asset is ever lost or the
    /// scene is duplicated.
    /// </summary>
    private static void EnsureNavMesh()
    {
        Unity.AI.Navigation.NavMeshSurface surface =
            Object.FindFirstObjectByType<Unity.AI.Navigation.NavMeshSurface>(
                FindObjectsInactive.Include);

        if (surface != null)
        {
            if (surface.navMeshData == null) surface.BuildNavMesh();
            return;
        }

        GameObject go = new GameObject("RuntimeNavMesh");
        surface = go.AddComponent<Unity.AI.Navigation.NavMeshSurface>();
        // Cover the street, restaurant, House-Floor-1 and House-Floor-2.
        go.transform.position = new Vector3(82f, -6f, 50f);
        go.transform.rotation = Quaternion.identity;
        surface.collectObjects = Unity.AI.Navigation.CollectObjects.Volume;
        surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
        surface.center = new Vector3(0f, 2f, 0f);
        surface.size = new Vector3(58f, 18f, 100f);
        surface.BuildNavMesh();
    }

    /// <summary>
    /// The floors sit a few centimetres above the surrounding terrain, which
    /// can split the bake into separate NavMesh islands. These links bridge the
    /// seams so customers can walk onto House-Floor-1 and House-Floor-2.
    /// </summary>
    private static void EnsureNavMeshLinks()
    {
        EnsureFloorLink(
            "NavMeshLink_HouseFloor1",
            new Vector3(84.94f, -2.25f, 67.17f),
            new Vector3(84.98f, -1.67f, 64.18f),
            3f);

        EnsureFloorLink(
            "NavMeshLink_HouseFloor2",
            new Vector3(88.00f, -1.67f, 24.80f),
            new Vector3(88.00f, -1.81f, 23.60f),
            2.5f);
    }

    private static void EnsureFloorLink(string name, Vector3 start, Vector3 end, float width)
    {
        if (FindSceneTransform(name) != null) return;

        GameObject go = new GameObject(name);
        Unity.AI.Navigation.NavMeshLink link =
            go.AddComponent<Unity.AI.Navigation.NavMeshLink>();
        go.transform.position = Vector3.zero;
        link.startPoint = start;
        link.endPoint = end;
        link.width = width;
        link.bidirectional = true;
        link.autoUpdate = false;
    }

    // ------------------------------------------------------------------
    // WEAPONS
    // ------------------------------------------------------------------

    private static void ConfigureWeaponPickups()
    {
        HashSet<Transform> roots = new HashSet<Transform>();

        foreach (string weaponName in KnownWeaponNames)
        {
            GameObject found = GameObject.Find(weaponName);
            if (found != null) roots.Add(found.transform);
        }

        // Fallback: anything that looks like a weapon root in the scene.
        Transform[] all = Object.FindObjectsByType<Transform>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (Transform t in all)
        {
            if (t == null || !t.gameObject.scene.IsValid()) continue;
            if (!LooksLikeWeaponName(t.name)) continue;
            if (HasWeaponAncestor(t)) continue;
            roots.Add(t);
        }

        foreach (Transform weapon in roots)
        {
            if (weapon == null) continue;

            // Weapon pickups can be dropped later, so they must not be static.
            // Mark the whole hierarchy: a static flag on any renderer bakes it
            // into the scene's static batch and leaves a ghost on the table.
            foreach (Transform part in weapon.GetComponentsInChildren<Transform>(true))
            {
                if (part.gameObject.isStatic) part.gameObject.isStatic = false;
            }

            foreach (ItemPickup pickup in weapon.GetComponentsInChildren<ItemPickup>(true))
            {
                if (pickup != null) Destroy(pickup);
            }

            if (weapon.GetComponent<WeaponPickup>() == null)
                weapon.gameObject.AddComponent<WeaponPickup>();

            WeaponInstance.Attach(weapon.gameObject);
        }
    }

    private static bool LooksLikeWeaponName(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;

        string lower = name.ToLowerInvariant();
        return lower.StartsWith("pistol") ||
               lower.StartsWith("ax_") ||
               lower.StartsWith("dagger") ||
               lower.StartsWith("sword") ||
               lower.StartsWith("hammer");
    }

    private static bool HasWeaponAncestor(Transform transform)
    {
        Transform parent = transform.parent;
        while (parent != null)
        {
            if (LooksLikeWeaponName(parent.name)) return true;
            parent = parent.parent;
        }

        return false;
    }

    // ------------------------------------------------------------------
    // OVEN FUEL / WOOD
    // ------------------------------------------------------------------

    private static void EnsureOvenFuel()
    {
        if (OvenFuel.instance != null) return;

        Transform oven = FindSceneTransform("Oven");
        if (oven == null) return;

        if (oven.GetComponent<OvenFuel>() == null)
            oven.gameObject.AddComponent<OvenFuel>();
    }

    private static void EnsureWoodPickups(PlayerInventory inventory)
    {
        Transform kitchen = FindSceneTransform("Kitcen_Item");
        if (kitchen == null) kitchen = FindSceneTransform("Kitchen_Item");

        bool foundWood = false;

        if (kitchen != null)
        {
            foreach (Transform child in kitchen.GetComponentsInChildren<Transform>(true))
            {
                if (child == null) continue;
                if (child.name.IndexOf("wood", System.StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                foundWood = true;
                if (child.GetComponent<WoodPickup>() == null)
                    child.gameObject.AddComponent<WoodPickup>();
            }
        }

        if (foundWood) return;

        // Fallback for scenes without the kitchen wood props: spawn a small
        // pile of logs near the player so the fuel loop still works.
        Vector3 forward = HorizontalForward(inventory.transform);
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

        for (int i = 0; i < 3; i++)
        {
            Vector3 hint = inventory.transform.position + right * (1.2f + i * 0.35f) - forward * 1.4f;
            if (Physics.Raycast(hint + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 7f))
                hint = hit.point;

            GameObject log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            log.name = "Wood_" + (i + 1);
            log.transform.position = hint + Vector3.up * 0.12f;
            log.transform.rotation = Quaternion.Euler(0f, i * 30f, 90f);
            log.transform.localScale = new Vector3(0.16f, 0.5f, 0.16f);
            log.isStatic = false;
            log.AddComponent<WoodPickup>();
        }
    }

    // ------------------------------------------------------------------
    // SURVIVAL FOG
    // ------------------------------------------------------------------

    /// <summary>
    /// Places the dangerous outdoor fog and the lamp refuel fire at runtime so
    /// the scene asset itself stays unchanged. Both are skipped when the scene
    /// already contains a hand-placed copy, so a designer can move or replace
    /// them freely.
    /// </summary>
    private static void EnsureSurvivalFog()
    {
        if (FindSceneTransform("Customer-Seat-01") == null &&
            FindSceneTransform("Customer-tray-1") == null)
            return;

        if (Object.FindFirstObjectByType<FogDamageVolume>(
                FindObjectsInactive.Include) == null)
        {
            GameObject zonePrefab = Resources.Load<GameObject>("DarkFogZone");
            if (zonePrefab != null)
            {
                Vector3 position = GroundPoint(new Vector3(84f, 0f, 79f), 12f);
                GameObject zone = Object.Instantiate(zonePrefab, position,
                    Quaternion.identity);
                zone.name = "DarkFogZone";
                zone.transform.localScale = Vector3.one * 0.8f;
            }
        }

        if (Object.FindFirstObjectByType<BurnFire>(
                FindObjectsInactive.Include) == null)
        {
            GameObject firePrefab = Resources.Load<GameObject>("BurnFire");
            if (firePrefab != null)
            {
                Vector3 position = GroundPoint(new Vector3(87.4f, 0f, 67.8f), 8f);
                GameObject fire = Object.Instantiate(firePrefab, position,
                    Quaternion.Euler(0f, 35f, 0f));
                fire.name = "BurnFire";
            }
        }
    }

    /// <summary>Finds the walkable point under a horizontal position.</summary>
    private static Vector3 GroundPoint(Vector3 position, float distance)
    {
        Vector3 origin = position + Vector3.up * 4f;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit,
                distance + 4f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point;

        return position;
    }

    // ------------------------------------------------------------------
    // BED / SAVE POINT
    // ------------------------------------------------------------------

    private static void EnsureBedSavePoint(PlayerInventory inventory)
    {
        Transform existing = FindSceneTransform("Bed_Save");
        if (existing != null)
        {
            if (existing.GetComponent<BedSavePoint>() == null)
                existing.gameObject.AddComponent<BedSavePoint>();
            return;
        }

        Vector3 forward = HorizontalForward(inventory.transform);
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 hint = inventory.transform.position + right * 2.4f - forward * 0.4f;

        if (Physics.Raycast(hint + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 7f))
            hint = hit.point;

        GameObject bed = new GameObject("Bed_Save");
        bed.transform.position = hint;
        bed.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

        CreatePart(bed.transform, "Frame", new Vector3(0f, 0.20f, 0f),
            new Vector3(1.95f, 0.30f, 1.05f), new Color(0.32f, 0.20f, 0.11f));
        CreatePart(bed.transform, "Mattress", new Vector3(0f, 0.42f, 0f),
            new Vector3(1.80f, 0.18f, 0.95f), new Color(0.82f, 0.80f, 0.72f));
        CreatePart(bed.transform, "Pillow", new Vector3(0f, 0.55f, 0.32f),
            new Vector3(0.62f, 0.14f, 0.30f), new Color(0.94f, 0.94f, 0.90f));

        BedSavePoint point = bed.AddComponent<BedSavePoint>();
        point.bedName = "Bed";
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------

    private static Transform FindSceneTransform(string name)
    {
        Transform[] all = Object.FindObjectsByType<Transform>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (Transform t in all)
        {
            if (t == null || !t.gameObject.scene.IsValid()) continue;
            if (t.name == name) return t;
        }

        return null;
    }

    private static Vector3 HorizontalForward(Transform player)
    {
        Vector3 forward = player.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
        return forward.normalized;
    }

    private static GameObject CreatePart(Transform parent, string name, Vector3 localPosition,
        Vector3 localScale, Color color, PrimitiveType primitive = PrimitiveType.Cube)
    {
        GameObject part = GameObject.CreatePrimitive(primitive);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localRotation = Quaternion.identity;
        part.transform.localScale = localScale;

        Renderer renderer = part.GetComponent<Renderer>();
        if (renderer == null) return part;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return part;

        Material material = new Material(shader);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        material.color = color;
        if (color.a < 0.99f && material.HasProperty("_Surface"))
            material.SetFloat("_Surface", 1f);
        renderer.material = material;

        return part;
    }
}
