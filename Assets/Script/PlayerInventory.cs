using System.Collections.Generic;
using UnityEngine;

public class PlayerInventory : MonoBehaviour
{
    public static PlayerInventory instance;

    [Header("Recipes")]
    public List<Recipe> unlockedRecipes = new List<Recipe>();

    [Header("Weapon Slots")]
    [Tooltip("The four visible hotbar slots. Only weapons are stored here.")]
    public List<GameObject> weaponSlots = new List<GameObject>();

    [Header("Backpack Items")]
    [Tooltip("Food, ingredients and other supplies. These never appear in the weapon hotbar.")]
    public List<GameObject> backpackItems = new List<GameObject>();

    [Min(1)]
    [Tooltip("How many ingredient stacks the backpack can hold.")]
    public int maxBackpackItems = 12;

    [Header("Holding & Dropping")]
    public Transform playerHand;
    public Transform dropSpawnPoint;

    public int selectedSlotIndex = -1;
    public int selectedWeaponSlotIndex = -1;
    public GameObject currentlyHeldModel;

    public const int MaxWeaponSlots = 4;

    private bool heldModelIsTemporary;
    private bool handAnchored;

    // Readable first-person offset from the eye. The scene's HoldPosition
    // marker is authored near the player's feet, which hides carried props.
    private static readonly Vector3 CameraHandOffset = new Vector3(0.24f, -0.18f, 0.62f);

    public bool IsHandEmpty => currentlyHeldModel == null;
    public bool HasItemInHand => currentlyHeldModel != null;

    /// <summary>
    /// True when the item in the hand belongs to a backpack slot, so it can
    /// be put back with <see cref="StashHeldItem"/> instead of being dropped.
    /// </summary>
    public bool HasStashableHeldItem
    {
        get
        {
            if (currentlyHeldModel == null) return false;

            if (selectedWeaponSlotIndex >= 0 &&
                selectedWeaponSlotIndex < weaponSlots.Count &&
                (heldModelIsTemporary ||
                 weaponSlots[selectedWeaponSlotIndex] == currentlyHeldModel))
            {
                return true;
            }

            if (selectedSlotIndex >= 0 &&
                selectedSlotIndex < backpackItems.Count &&
                (heldModelIsTemporary ||
                 backpackItems[selectedSlotIndex] == currentlyHeldModel))
            {
                return true;
            }

            return FindSlotByItemName(currentlyHeldModel.name) >= 0;
        }
    }

    public int FreeWeaponSlots => Mathf.Max(0, MaxWeaponSlots - weaponSlots.Count);

    public int FreeBackpackSpace => Mathf.Max(0,
        Mathf.Max(1, maxBackpackItems) - backpackItems.Count);

    public FoodDish HeldFood =>
        currentlyHeldModel != null
            ? currentlyHeldModel.GetComponentInParent<FoodDish>()
            : null;

    void Awake()
    {
        if (instance == null) instance = this;
        else Destroy(gameObject);

        EnsureReferences();
    }

    void Start()
    {
        EnsureReferences();
        RefreshBackpackUI();
    }

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------

    private void EnsureReferences()
    {
        if (playerHand == null)
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "HoldPosition")
                {
                    playerHand = child;
                    break;
                }
            }
        }

        if (dropSpawnPoint == null)
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "DropPosition")
                {
                    dropSpawnPoint = child;
                    break;
                }
            }
        }

        if (playerHand == null && Camera.main != null)
            playerHand = Camera.main.transform;

        AnchorHandToCamera();
    }

    /// <summary>
    /// The scene's HoldPosition marker sits well below the eye line, so held
    /// props end up near the player's feet and out of view. Anchor it to the
    /// camera at a readable offset so pots, dishes and tools stay visible
    /// while they are carried.
    /// </summary>
    private void AnchorHandToCamera()
    {
        if (handAnchored || playerHand == null) return;

        Camera viewCamera = Camera.main;
        if (viewCamera == null) return;

        Transform cameraTransform = viewCamera.transform;
        if (playerHand == cameraTransform) return;

        playerHand.SetParent(cameraTransform, false);
        playerHand.localPosition = CameraHandOffset;
        playerHand.localRotation = Quaternion.identity;
        handAnchored = true;
    }

    public void LearnRecipe(Recipe newRecipe)
    {
        if (newRecipe == null) return;

        if (!unlockedRecipes.Contains(newRecipe))
        {
            unlockedRecipes.Add(newRecipe);
            Debug.Log("Learned new recipe: " + newRecipe.name);
        }
    }

    // ------------------------------------------------------------------
    // BACKPACK
    // ------------------------------------------------------------------

    public bool AddItemToBackpack(GameObject itemPrefabToAdd)
    {
        if (itemPrefabToAdd == null) return false;

        // Weapons live in the four hotbar slots, never in the grocery bag.
        if (IsWeaponItem(itemPrefabToAdd))
            return AddWeaponToSlot(itemPrefabToAdd, false);

        if (backpackItems.Count >= Mathf.Max(1, maxBackpackItems))
        {
            ToastUI.Show("Backpack is full!");
            Debug.Log("Backpack is full! Cannot pick up " + itemPrefabToAdd.name);
            return false;
        }

        backpackItems.Add(itemPrefabToAdd);
        Debug.Log("Successfully added " + itemPrefabToAdd.name + " to the backpack!");

        RefreshBackpackUI();
        return true;
    }

    /// <summary>
    /// Adds a weapon to one of the four reserved hotbar slots. Scene weapons
    /// are stored as the same instance; armory copies stay as prefab assets
    /// until they are equipped.
    /// </summary>
    public bool AddWeaponToSlot(GameObject weapon, bool equip)
    {
        if (weapon == null) return false;

        if (weaponSlots.Contains(weapon)) return false;

        if (weaponSlots.Count >= MaxWeaponSlots)
        {
            ToastUI.Show("All four weapon slots are full.");
            return false;
        }

        if (weapon.scene.IsValid())
        {
            WeaponInstance.Attach(weapon);
            weapon.transform.SetParent(transform, false);
            weapon.SetActive(false);
        }
        else
        {
            // Prefab assets (armory stock) are instantiated once so each
            // hotbar slot owns a concrete, droppable weapon instance.
            weapon = Instantiate(weapon, transform);
            weapon.name = weapon.name.Replace("(Clone)", string.Empty);
            WeaponInstance.Attach(weapon);
            weapon.SetActive(false);
        }

        weaponSlots.Add(weapon);

        if (equip)
            EquipWeaponSlot(weaponSlots.Count - 1);

        RefreshBackpackUI();
        return true;
    }

    /// <summary>
    /// Removes one item from the backpack by slot index and refreshes every
    /// backpack UI that may be listening.
    /// </summary>
    public bool RemoveBackpackItemAt(int index)
    {
        if (index < 0 || index >= backpackItems.Count) return false;

        backpackItems.RemoveAt(index);

        if (selectedSlotIndex == index) selectedSlotIndex = -1;
        else if (selectedSlotIndex > index) selectedSlotIndex--;

        RefreshBackpackUI();
        return true;
    }

    private static void RefreshBackpackUI()
    {
        if (BackpackUIManager.instance != null)
            BackpackUIManager.instance.RefreshUI();

        if (IngredientBagUI.instance != null)
            IngredientBagUI.instance.RefreshNow();
    }

    public bool PickUpWeapon(GameObject weapon)
    {
        if (weapon == null) return false;

        if (!IsHandEmpty)
        {
            ToastUI.Show("Your hands are full - drop what you are holding first.");
            return false;
        }

        if (weaponSlots.Contains(weapon)) return false;

        if (weaponSlots.Count >= MaxWeaponSlots)
        {
            ToastUI.Show("All four weapon slots are full.");
            return false;
        }

        WeaponInstance weaponInstance = weapon.scene.IsValid()
            ? WeaponInstance.Attach(weapon)
            : weapon.GetComponent<WeaponInstance>();

        if (!AddWeaponToSlot(weapon, true))
            return false;

        ToastUI.Show("Picked up " + (weaponInstance != null
            ? weaponInstance.weaponName
            : weapon.name));
        return true;
    }

    public bool RestoreWeaponByName(string weaponName)
    {
        if (string.IsNullOrEmpty(weaponName)) return false;
        if (FindWeaponSlotByItemName(weaponName) >= 0) return true;

        GameObject prefab = null;

        // Prefer the scene's own weapon instance so a saved pickup keeps its
        // exact mesh, materials and placement instead of being duplicated.
        WeaponPickup[] pickups = Object.FindObjectsByType<WeaponPickup>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (WeaponPickup pickup in pickups)
        {
            if (pickup == null) continue;

            WeaponInstance weapon = WeaponInstance.Attach(pickup.gameObject);
            string name = weapon != null ? weapon.weaponName : pickup.gameObject.name;

            if (string.Equals(name, weaponName, System.StringComparison.OrdinalIgnoreCase))
            {
                prefab = pickup.gameObject;
                break;
            }
        }

        // Armory weapons are prefab assets; match either the asset id or the
        // friendly label that the shop shows.
        if (prefab == null)
        {
            foreach (ArmoryCatalog.Entry entry in ArmoryCatalog.All)
            {
                if (entry == null || entry.Category != ArmoryCatalog.Category.Weapon) continue;

                if (string.Equals(entry.Id, weaponName, System.StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(entry.DisplayName, weaponName, System.StringComparison.OrdinalIgnoreCase))
                {
                    prefab = ArmoryCatalog.LoadPrefab(entry);
                    break;
                }
            }
        }

        if (prefab == null)
            prefab = Resources.Load<GameObject>(weaponName);

        if (prefab == null) return false;

        return AddWeaponToSlot(prefab, false);
    }

    public bool RestoreItemByName(string itemName)
    {
        if (string.IsNullOrEmpty(itemName)) return false;
        if (FindSlotByItemName(itemName) >= 0) return true;

        // Older saves stored weapons in the generic item list.
        if (LooksLikeWeapon(itemName))
            return RestoreWeaponByName(itemName);

        GameObject prefab = Resources.Load<GameObject>(itemName);

        if (prefab == null)
        {
            ItemPickup[] pickups = Object.FindObjectsByType<ItemPickup>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            foreach (ItemPickup pickup in pickups)
            {
                if (pickup == null || pickup.itemPrefab == null) continue;
                if (string.Equals(pickup.itemPrefab.name, itemName,
                        System.StringComparison.OrdinalIgnoreCase))
                {
                    prefab = pickup.itemPrefab;
                    break;
                }
            }
        }

        if (prefab == null) return false;

        AddItemToBackpack(prefab);
        return true;
    }

    // ------------------------------------------------------------------
    // SLOT SELECTION / EQUIP / DROP
    // ------------------------------------------------------------------

    /// <summary>
    /// Tapping a slot opens the Equip / Drop action panel.
    /// </summary>
    public void SelectSlot(int index)
    {
        if (index < 0 || index >= backpackItems.Count) return;

        selectedSlotIndex = index;
        selectedWeaponSlotIndex = -1;
        SlotActionUI.Show(index);
    }

    /// <summary>
    /// Tapping one of the four weapon hotbar slots opens the same action panel.
    /// </summary>
    public void SelectWeaponSlot(int index)
    {
        if (index < 0 || index >= weaponSlots.Count) return;

        selectedWeaponSlotIndex = index;
        selectedSlotIndex = -1;
        SlotActionUI.ShowWeapon(index);
    }

    public void EquipSlot(int index)
    {
        if (index < 0 || index >= backpackItems.Count) return;

        GameObject item = backpackItems[index];
        if (item == null) return;

        // Raw ingredients are cooking supplies. They stay in the backpack and
        // are consumed by the cooking UI; they should never become a held prop.
        ItemDetails details = item.GetComponent<ItemDetails>();
        if (details == null) details = item.GetComponentInChildren<ItemDetails>(true);
        if (details != null &&
            string.Equals(details.category, "Ingredient", System.StringComparison.OrdinalIgnoreCase))
        {
            ToastUI.Show("Ingredients stay in the backpack.");
            return;
        }

        if (currentlyHeldModel != null)
        {
            if (currentlyHeldModel == item && selectedSlotIndex == index)
            {
                ToastUI.Show("Already equipped.");
                return;
            }

            bool heldIsWeapon = selectedWeaponSlotIndex >= 0;
            bool heldIsBackpackItem =
                !heldModelIsTemporary &&
                selectedSlotIndex >= 0 &&
                selectedSlotIndex < backpackItems.Count &&
                backpackItems[selectedSlotIndex] == currentlyHeldModel;

            if (heldIsWeapon)
            {
                UnequipHeldWeapon();
            }
            else if (!heldIsBackpackItem)
            {
                ToastUI.Show("Your hands are full - drop what you are holding first.");
                return;
            }
        }

        if (item.scene.IsValid())
        {
            // Scene weapon instances are reused directly.
            item.SetActive(true);
            ApplyHeldTransform(item);

            currentlyHeldModel = item;
            selectedSlotIndex = index;
            selectedWeaponSlotIndex = -1;
            heldModelIsTemporary = false;

            WeaponInstance weapon = WeaponInstance.Attach(item);
            if (weapon != null)
            {
                ToastUI.Show("Equipped " + weapon.weaponName);
            }
            else
            {
                ToastUI.Show("Equipped " + item.name);
            }
        }
        else
        {
            // Prefab-only items are instantiated into the hand.
            if (playerHand == null)
            {
                ToastUI.Show("No hand position found.");
                return;
            }

            GameObject instance = Instantiate(item, playerHand.position, playerHand.rotation);
            instance.name = item.name;

            // Armory weapons are stored as prefab assets. Attach the runtime
            // wrapper before posing so pistols and melee weapons both work.
            if (LooksLikeWeapon(item.name) ||
                item.GetComponent<WeaponInstance>() != null ||
                item.GetComponent<MeleeWeapon>() != null)
                WeaponInstance.Attach(instance);

            ApplyHeldTransform(instance);

            currentlyHeldModel = instance;
            selectedSlotIndex = index;
            selectedWeaponSlotIndex = -1;
            heldModelIsTemporary = true;

            WeaponInstance weapon = instance.GetComponent<WeaponInstance>();
            ToastUI.Show(weapon != null
                ? "Equipped " + weapon.weaponName
                : "Equipped " + item.name);
        }

        SetDropButtonVisible(true);
        if (WeaponHUD.instance != null) WeaponHUD.instance.Refresh();
    }

    /// <summary>
    /// Equips a weapon from one of the four hotbar slots.
    /// </summary>
    public void EquipWeaponSlot(int index)
    {
        if (index < 0 || index >= weaponSlots.Count) return;

        GameObject item = weaponSlots[index];
        if (item == null) return;

        if (currentlyHeldModel != null)
        {
            if (selectedWeaponSlotIndex == index &&
                !heldModelIsTemporary &&
                currentlyHeldModel == item)
            {
                ToastUI.Show("Already equipped.");
                return;
            }

            if (selectedWeaponSlotIndex >= 0)
            {
                UnequipHeldWeapon();
            }
            else
            {
                ToastUI.Show("Your hands are full - drop what you are holding first.");
                return;
            }
        }

        if (item.scene.IsValid())
        {
            WeaponInstance weapon = WeaponInstance.Attach(item);
            item.SetActive(true);
            ApplyHeldTransform(item);

            currentlyHeldModel = item;
            selectedWeaponSlotIndex = index;
            selectedSlotIndex = -1;
            heldModelIsTemporary = false;

            ToastUI.Show("Equipped " + (weapon != null ? weapon.weaponName : item.name));
        }
        else
        {
            if (playerHand == null)
            {
                ToastUI.Show("No hand position found.");
                return;
            }

            GameObject instance = Instantiate(item, playerHand.position, playerHand.rotation);
            instance.name = item.name;

            WeaponInstance weapon = WeaponInstance.Attach(instance);
            ApplyHeldTransform(instance);

            currentlyHeldModel = instance;
            selectedWeaponSlotIndex = index;
            selectedSlotIndex = -1;
            heldModelIsTemporary = true;

            ToastUI.Show("Equipped " + (weapon != null ? weapon.weaponName : item.name));
        }

        SetDropButtonVisible(true);
        if (WeaponHUD.instance != null) WeaponHUD.instance.Refresh();
    }

    public void UnequipHeldWeapon()
    {
        if (currentlyHeldModel == null) return;

        GameObject held = currentlyHeldModel;

        if (!heldModelIsTemporary)
        {
            held.transform.SetParent(transform, false);
            SetPhysicsIdle(held);
            held.SetActive(false);
        }
        else
        {
            Destroy(held);
        }

        currentlyHeldModel = null;
        selectedSlotIndex = -1;
        selectedWeaponSlotIndex = -1;
        heldModelIsTemporary = false;

        SetDropButtonVisible(false);
        if (WeaponHUD.instance != null) WeaponHUD.instance.Refresh();
    }

    /// <summary>
    /// Puts the held item back into its backpack slot without dropping it into
    /// the world. Temporary hand copies are destroyed; the backpack keeps the
    /// prefab asset, so the item is still available from the hotbar.
    /// </summary>
    public bool StashHeldItem()
    {
        if (currentlyHeldModel == null) return false;

        int weaponSlot = -1;
        if (selectedWeaponSlotIndex >= 0 &&
            selectedWeaponSlotIndex < weaponSlots.Count &&
            (heldModelIsTemporary || weaponSlots[selectedWeaponSlotIndex] == currentlyHeldModel))
        {
            weaponSlot = selectedWeaponSlotIndex;
        }

        int slot = -1;
        if (weaponSlot < 0)
        {
            if (selectedSlotIndex >= 0 &&
                selectedSlotIndex < backpackItems.Count &&
                (heldModelIsTemporary || backpackItems[selectedSlotIndex] == currentlyHeldModel))
            {
                slot = selectedSlotIndex;
            }
            else
            {
                slot = FindSlotByItemName(currentlyHeldModel.name);
            }
        }

        if (weaponSlot < 0 && slot < 0)
        {
            ToastUI.Show("That item is not in your backpack.");
            return false;
        }

        GameObject held = currentlyHeldModel;
        string displayName = GetItemIdentifier(held);

        if (heldModelIsTemporary)
        {
            Destroy(held);
        }
        else
        {
            held.transform.SetParent(transform, false);
            SetPhysicsIdle(held);
            held.SetActive(false);
        }

        currentlyHeldModel = null;
        selectedSlotIndex = -1;
        selectedWeaponSlotIndex = -1;
        heldModelIsTemporary = false;

        SetDropButtonVisible(false);
        RefreshBackpackUI();
        if (WeaponHUD.instance != null) WeaponHUD.instance.Refresh();

        ToastUI.Show("Stashed " + displayName);
        return true;
    }

    /// <summary>
    /// Removes the item currently in the hand from the backpack and destroys
    /// its hand instance. Used by one-shot items such as trap kits.
    /// </summary>
    public bool ConsumeEquippedItem()
    {
        if (currentlyHeldModel == null) return false;

        // Weapons live in the hotbar slots and are never consumed here.
        if (selectedWeaponSlotIndex >= 0) return false;

        GameObject held = currentlyHeldModel;
        int slot = -1;

        if (!heldModelIsTemporary &&
            selectedSlotIndex >= 0 &&
            selectedSlotIndex < backpackItems.Count &&
            backpackItems[selectedSlotIndex] == held)
        {
            slot = selectedSlotIndex;
        }
        else
        {
            slot = FindSlotByItemName(held.name);
        }

        if (slot >= 0 && slot < backpackItems.Count)
            backpackItems.RemoveAt(slot);

        if (heldModelIsTemporary)
        {
            Destroy(held);
        }
        else
        {
            held.transform.SetParent(transform, false);
            held.SetActive(false);
        }

        currentlyHeldModel = null;
        selectedSlotIndex = -1;
        selectedWeaponSlotIndex = -1;
        heldModelIsTemporary = false;

        SetDropButtonVisible(false);
        RefreshBackpackUI();
        if (WeaponHUD.instance != null) WeaponHUD.instance.Refresh();
        return true;
    }

    public void DropSlot(int index)
    {
        if (index < 0 || index >= backpackItems.Count) return;

        GameObject item = backpackItems[index];
        if (item == null)
        {
            backpackItems.RemoveAt(index);
            RefreshBackpackUI();
            return;
        }

        bool wasHeld = item == currentlyHeldModel;
        GameObject droppedInstance = null;

        if (item.scene.IsValid())
        {
            droppedInstance = item;
        }
        else if (wasHeld && heldModelIsTemporary)
        {
            droppedInstance = currentlyHeldModel;
        }
        else
        {
            Vector3 position = GetDropPosition();
            Quaternion rotation = GetDropRotation();
            droppedInstance = Instantiate(item, position, rotation);
            droppedInstance.name = item.name;
        }

        backpackItems.RemoveAt(index);

        if (wasHeld)
        {
            currentlyHeldModel = null;
            heldModelIsTemporary = false;
        }

        if (selectedSlotIndex >= backpackItems.Count) selectedSlotIndex = -1;

        if (droppedInstance != null)
        {
            droppedInstance.SetActive(true);
            PlaceInWorld(droppedInstance);
            ToastUI.Show("Dropped " + GetItemIdentifier(droppedInstance));
        }

        SetDropButtonVisible(false);
        RefreshBackpackUI();
        if (WeaponHUD.instance != null) WeaponHUD.instance.Refresh();
        SlotActionUI.Hide();
    }

    /// <summary>
    /// Drops a weapon from one of the four hotbar slots back into the world.
    /// </summary>
    public void DropWeaponSlot(int index)
    {
        if (index < 0 || index >= weaponSlots.Count) return;

        GameObject item = weaponSlots[index];
        if (item == null)
        {
            weaponSlots.RemoveAt(index);
            RefreshBackpackUI();
            return;
        }

        bool wasHeld = item == currentlyHeldModel ||
                       (heldModelIsTemporary && selectedWeaponSlotIndex == index);
        GameObject droppedInstance = null;

        if (item.scene.IsValid())
        {
            droppedInstance = item;
        }
        else if (wasHeld && heldModelIsTemporary)
        {
            droppedInstance = currentlyHeldModel;
        }
        else
        {
            droppedInstance = Instantiate(item, GetDropPosition(), GetDropRotation());
            droppedInstance.name = item.name;
        }

        weaponSlots.RemoveAt(index);

        if (wasHeld)
        {
            currentlyHeldModel = null;
            heldModelIsTemporary = false;
        }

        if (selectedWeaponSlotIndex == index) selectedWeaponSlotIndex = -1;
        else if (selectedWeaponSlotIndex > index) selectedWeaponSlotIndex--;

        if (droppedInstance != null)
        {
            if (LooksLikeWeapon(droppedInstance.name))
            {
                WeaponInstance.Attach(droppedInstance);
                if (droppedInstance.GetComponent<WeaponPickup>() == null)
                    droppedInstance.AddComponent<WeaponPickup>();
            }

            droppedInstance.SetActive(true);
            PlaceInWorld(droppedInstance);
            ToastUI.Show("Dropped " + GetItemIdentifier(droppedInstance));
        }

        SetDropButtonVisible(false);
        RefreshBackpackUI();
        if (WeaponHUD.instance != null) WeaponHUD.instance.Refresh();
        SlotActionUI.Hide();
    }

    // ------------------------------------------------------------------
    // PHYSICAL ITEMS (POT / PLATE)
    // ------------------------------------------------------------------

    /// <summary>
    /// Puts a world object into the player's hand. Refuses if the hand is
    /// already occupied so a second pickup can never stack items.
    /// </summary>
    public bool TryHoldPhysicalItem(GameObject physicalObject)
    {
        if (physicalObject == null) return false;

        if (currentlyHeldModel != null)
        {
            ToastUI.Show("Your hands are full - drop what you are holding first.");
            return false;
        }

        if (!physicalObject.activeSelf) physicalObject.SetActive(true);

        currentlyHeldModel = physicalObject;
        selectedSlotIndex = -1;
        selectedWeaponSlotIndex = -1;
        heldModelIsTemporary = false;

        ApplyHeldTransform(physicalObject);
        SetDropButtonVisible(true);

        if (WeaponHUD.instance != null) WeaponHUD.instance.Refresh();
        return true;
    }

    /// <summary>Kept for existing callers; returns false when the hand is full.</summary>
    public void HoldPhysicalItem(GameObject physicalObject)
    {
        TryHoldPhysicalItem(physicalObject);
    }

    public void ClearHandIfHolding(GameObject physicalObject)
    {
        if (currentlyHeldModel == physicalObject) ClearHand();
    }

    public void ClearHand()
    {
        currentlyHeldModel = null;
        selectedSlotIndex = -1;
        selectedWeaponSlotIndex = -1;
        heldModelIsTemporary = false;

        SetDropButtonVisible(false);
        if (WeaponHUD.instance != null) WeaponHUD.instance.Refresh();
    }

    /// <summary>
    /// Phone drop button / legacy drop API. Food goes through FoodDish.Drop so
    /// tray and spawn-point bookkeeping stays correct.
    /// </summary>
    public void DropSelectedItem()
    {
        GameObject dropped = currentlyHeldModel;
        if (dropped == null) return;

        if (selectedWeaponSlotIndex >= 0 && selectedWeaponSlotIndex < weaponSlots.Count)
        {
            DropWeaponSlot(selectedWeaponSlotIndex);
            return;
        }

        FoodDish food = dropped.GetComponentInParent<FoodDish>();
        if (food != null)
        {
            food.Drop();
            return;
        }

        bool isInventoryItem = !heldModelIsTemporary &&
            selectedSlotIndex >= 0 &&
            selectedSlotIndex < backpackItems.Count &&
            backpackItems[selectedSlotIndex] == dropped;

        if (isInventoryItem)
        {
            DropSlot(selectedSlotIndex);
            return;
        }

        if (heldModelIsTemporary && selectedSlotIndex >= 0)
        {
            DropSlot(selectedSlotIndex);
            return;
        }

        PlaceInWorld(dropped);
        ClearHand();
        ToastUI.Show("Dropped " + dropped.name);
    }

    // ------------------------------------------------------------------
    // SHOOTING
    // ------------------------------------------------------------------

    public void FireEquippedWeapon()
    {
        if (currentlyHeldModel == null)
        {
            ToastUI.Show("Equip a weapon first.");
            return;
        }

        // Trap kits are placed on the ground instead of being swung or fired.
        TrapDeployer trap = currentlyHeldModel.GetComponent<TrapDeployer>();
        if (trap != null)
        {
            trap.TryDeploy();
            return;
        }

        // Melee weapons use a swing arc instead of firing a projectile.
        MeleeWeapon melee = currentlyHeldModel.GetComponent<MeleeWeapon>();
        if (melee != null)
        {
            melee.TryAttack();
            return;
        }

        WeaponInstance weapon = currentlyHeldModel.GetComponent<WeaponInstance>();
        if (weapon == null)
        {
            ToastUI.Show(currentlyHeldModel.name + " is not a weapon.");
            return;
        }

        weapon.TryFire();
    }

    // ------------------------------------------------------------------
    // DISPLAY HELPERS
    // ------------------------------------------------------------------

    public string GetSlotDisplayName(int index)
    {
        if (index < 0 || index >= backpackItems.Count) return "Empty";
        return GetItemIdentifier(backpackItems[index]);
    }

    public string GetWeaponSlotDisplayName(int index)
    {
        if (index < 0 || index >= weaponSlots.Count) return "Empty";
        return GetItemIdentifier(weaponSlots[index]);
    }

    public string GetItemIdentifier(GameObject item)
    {
        if (item == null) return string.Empty;

        WeaponInstance weapon = item.GetComponent<WeaponInstance>();
        if (weapon != null) return weapon.weaponName;

        ItemDetails details = item.GetComponent<ItemDetails>();
        if (details != null && details.itemRef != null) return details.itemRef.itemName;

        return item.name;
    }

    public int FindSlotByItemName(string itemName)
    {
        if (string.IsNullOrEmpty(itemName)) return -1;

        for (int i = 0; i < backpackItems.Count; i++)
        {
            if (backpackItems[i] == null) continue;

            string identifier = GetItemIdentifier(backpackItems[i]);
            if (string.Equals(identifier, itemName, System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(backpackItems[i].name, itemName, System.StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    public int FindWeaponSlotByItemName(string itemName)
    {
        if (string.IsNullOrEmpty(itemName)) return -1;

        for (int i = 0; i < weaponSlots.Count; i++)
        {
            if (weaponSlots[i] == null) continue;

            string identifier = GetItemIdentifier(weaponSlots[i]);
            if (string.Equals(identifier, itemName, System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(weaponSlots[i].name, itemName, System.StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    public bool IsWeaponItem(GameObject item)
    {
        if (item == null) return false;

        if (item.GetComponent<WeaponInstance>() != null) return true;
        if (item.GetComponent<MeleeWeapon>() != null) return true;

        return LooksLikeWeapon(item.name);
    }

    public bool LooksLikeWeapon(string objectName)
    {
        if (string.IsNullOrEmpty(objectName)) return false;

        string lower = objectName.ToLowerInvariant();
        return lower.StartsWith("pistol") ||
               lower.StartsWith("ax") ||
               lower.StartsWith("dagger") ||
               lower.StartsWith("sword") ||
               lower.StartsWith("hammer");
    }

    public bool ConsumeItemFromBackpack(GameObject prefabToFind)
    {
        if (prefabToFind == null) return false;

        ItemDetails targetDetails = prefabToFind.GetComponent<ItemDetails>();
        if (targetDetails == null || targetDetails.itemRef == null)
        {
            Debug.LogError("The target prefab is missing an ItemReference asset! Please assign one in the Inspector.");
            return false;
        }

        ItemReference targetRef = targetDetails.itemRef;

        for (int i = 0; i < backpackItems.Count; i++)
        {
            if (backpackItems[i] != null)
            {
                ItemDetails bagItemDetails = backpackItems[i].GetComponent<ItemDetails>();

                if (bagItemDetails != null && bagItemDetails.itemRef == targetRef)
                {
                    Debug.Log("MATCH FOUND! Consuming [" + targetRef.itemName + "]");
                    RemoveBackpackItemAt(i);
                    return true;
                }
            }
        }

        Debug.Log("FAILED -> Could not find the stable reference for [" + targetRef.itemName + "] in the bag.");
        return false;
    }

    // ------------------------------------------------------------------
    // INTERNAL
    // ------------------------------------------------------------------

    private void ApplyHeldTransform(GameObject held)
    {
        if (held == null) return;

        if (playerHand != null)
        {
            PortablePot pot = held.GetComponentInParent<PortablePot>();

            // Capture the pot's world bounds while it is still standing in the
            // scene; reparenting can leave Renderer.bounds stale for a frame.
            if (pot != null) pot.CapturePickupMetrics();

            held.transform.SetParent(playerHand, false);

            FoodDish food = held.GetComponentInParent<FoodDish>();
            WeaponInstance weapon = held.GetComponent<WeaponInstance>();
            HeldItemPose pose = held.GetComponent<HeldItemPose>();

            if (food != null)
            {
                food.ApplyHeldPose();
            }
            else if (weapon != null)
            {
                weapon.ApplyHeldPose();
            }
            else if (pot != null)
            {
                pot.ApplyHeldPose();
            }
            else if (pose != null)
            {
                pose.Apply(held.transform);
            }
            else
            {
                held.transform.localPosition = Vector3.zero;
                held.transform.localRotation = Quaternion.identity;
            }
        }

        Rigidbody rb = held.GetComponent<Rigidbody>();
        if (rb != null)
        {
#if UNITY_6000_0_OR_NEWER
            if (!rb.isKinematic) rb.linearVelocity = Vector3.zero;
#else
            if (!rb.isKinematic) rb.velocity = Vector3.zero;
#endif
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        Collider[] colliders = held.GetComponentsInChildren<Collider>(true);
        foreach (Collider collider in colliders)
            collider.enabled = false;

        held.layer = 2;
    }

    private static void RestoreOriginalPose(GameObject held)
    {
        if (held == null) return;

        FoodDish food = held.GetComponentInParent<FoodDish>();
        if (food != null)
        {
            food.RestoreHeldPose();
            return;
        }

        WeaponInstance weapon = held.GetComponent<WeaponInstance>();
        if (weapon != null)
        {
            weapon.RestoreOriginalPose();
            return;
        }

        PortablePot pot = held.GetComponentInParent<PortablePot>();
        if (pot != null)
        {
            pot.RestoreHeldPose();
            return;
        }

        HeldItemPose pose = held.GetComponent<HeldItemPose>();
        if (pose != null) pose.Restore(held.transform);
    }

    private void SetPhysicsIdle(GameObject held)
    {
        if (held == null) return;

        RestoreOriginalPose(held);

        Rigidbody rb = held.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        Collider[] colliders = held.GetComponentsInChildren<Collider>(true);
        foreach (Collider collider in colliders)
            collider.enabled = false;
    }

    private void PlaceInWorld(GameObject dropped)
    {
        if (dropped == null) return;

        RestoreOriginalPose(dropped);
        dropped.isStatic = false;

        dropped.transform.SetParent(null, true);
        dropped.transform.SetPositionAndRotation(GetDropPosition(), GetDropRotation());

        FoodDish food = dropped.GetComponentInParent<FoodDish>();
        if (food != null)
        {
            food.Drop();
            return;
        }

        Rigidbody rb = dropped.GetComponent<Rigidbody>();
        if (rb == null) rb = dropped.AddComponent<Rigidbody>();
        rb.isKinematic = false;
        rb.useGravity = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        Collider[] colliders = dropped.GetComponentsInChildren<Collider>(true);
        foreach (Collider collider in colliders)
            collider.enabled = true;

        dropped.layer = 0;
    }

    private Vector3 GetDropPosition()
    {
        if (dropSpawnPoint != null) return dropSpawnPoint.position;
        if (playerHand != null) return playerHand.position + playerHand.forward * 0.5f;
        return transform.position + transform.forward * 0.7f + Vector3.up;
    }

    private Quaternion GetDropRotation()
    {
        if (dropSpawnPoint != null) return dropSpawnPoint.rotation;
        return transform.rotation;
    }

    private static void SetDropButtonVisible(bool visible)
    {
        PhoneUIManager ui = PhoneUIManager.instance;
        if (ui == null)
            ui = Object.FindFirstObjectByType<PhoneUIManager>(FindObjectsInactive.Include);

        if (ui == null) return;

        if (ui.dropButton == null)
        {
            Transform hudRoot = RuntimeUI.FindMainHudRoot();
            Transform drop = hudRoot != null ? hudRoot.Find("DropButton") : null;
            if (drop != null) ui.dropButton = drop.gameObject;
        }

        if (ui.dropButton != null) ui.dropButton.SetActive(visible);
    }
}
