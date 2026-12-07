using UnityEngine;

/// <summary>
/// Heavy iron press that recycles one Scrap Iron from the backpack into one
/// Iron Ingot. The only accepted input is Scrap Iron; plastic and bottles are
/// deliberately ignored so the machine cannot be used as a generic recycler.
/// </summary>
public class IronPress : MonoBehaviour, IInteractable
{
    public const string ScrapIronName = "Scrap Iron";
    public const string IronIngotName = "Iron Ingot";

    [Header("Press")]
    [Min(0.1f)]
    [Tooltip("How long one pressing cycle takes.")]
    public float processSeconds = 3f;

    [Tooltip("How long a refusal message stays on screen.")]
    public float messageSeconds = 2.5f;

    private bool processing;
    private float finishTime;
    private bool outputPending;
    private string message = string.Empty;
    private float messageUntil;
    private Transform pressHead;
    private Vector3 headUpPosition;
    private Vector3 headDownPosition;

    public bool IsProcessing => processing;
    public bool HasPendingOutput => outputPending;

    public float RemainingSeconds =>
        processing ? Mathf.Max(0f, finishTime - Time.time) : 0f;

    public float Progress => processing
        ? Mathf.Clamp01(1f - RemainingSeconds / Mathf.Max(0.1f, processSeconds))
        : 0f;

    public int ScrapCount => IngredientCatalog.CountInBackpack(ScrapIronName);
    public int IngotCount => IngredientCatalog.CountInBackpack(IronIngotName);

    public bool BackpackFull
    {
        get
        {
            PlayerInventory inventory = PlayerInventory.instance;
            return inventory != null &&
                   inventory.backpackItems.Count >=
                   Mathf.Max(1, inventory.maxBackpackItems);
        }
    }

    public string StatusMessage
    {
        get
        {
            if (processing)
                return "Pressing... " + RemainingSeconds.ToString("0.0") + "s";

            if (outputPending)
                return "Iron ingot ready - backpack is full.";

            if (messageUntil > Time.time && !string.IsNullOrEmpty(message))
                return message;

            if (ScrapCount <= 0)
                return "No scrap iron in the backpack.";

            if (BackpackFull)
                return "Backpack is full.";

            return "Ready to press.";
        }
    }

    void Awake()
    {
        pressHead = transform.Find("PressHead");
        if (pressHead == null) return;

        headUpPosition = pressHead.localPosition;
        headDownPosition = headUpPosition - Vector3.up * 0.35f;
    }

    public void Interact()
    {
        IronPressUI.Show(this);
    }

    /// <summary>
    /// Consumes one Scrap Iron and starts the timer. Returns false with a
    /// status message when the press cannot start.
    /// </summary>
    public bool TryStartProcess()
    {
        if (processing)
        {
            SetMessage("The press is already running.");
            return false;
        }

        if (outputPending)
        {
            SetMessage("Collect the finished ingot first.");
            return false;
        }

        if (ScrapCount <= 0)
        {
            SetMessage("No scrap iron in the backpack.");
            return false;
        }

        if (BackpackFull)
        {
            SetMessage("Backpack is full.");
            return false;
        }

        if (!IngredientCatalog.ConsumeOne(ScrapIronName))
        {
            SetMessage("Could not take the scrap iron.");
            return false;
        }

        processing = true;
        finishTime = Time.time + Mathf.Max(0.1f, processSeconds);
        message = string.Empty;
        messageUntil = 0f;
        return true;
    }

    void Update()
    {
        if (processing)
        {
            AnimateHead();

            if (Time.time < finishTime) return;

            processing = false;
            if (pressHead != null) pressHead.localPosition = headUpPosition;
            DeliverIngot();
            return;
        }

        if (outputPending) TryDeliverPending();
    }

    private void AnimateHead()
    {
        if (pressHead == null) return;

        float progress = Progress;
        // Keep the head raised briefly, then push down and hold until the end.
        float pressProgress = Mathf.Clamp01((progress - 0.15f) / 0.55f);
        pressHead.localPosition = Vector3.Lerp(
            headUpPosition, headDownPosition, pressProgress);
    }

    private void DeliverIngot()
    {
        if (!TryAddIngot())
        {
            outputPending = true;
            ToastUI.Show("Iron ingot ready, but the backpack is full.");
            return;
        }

        ToastUI.Show("Iron press: produced 1 Iron Ingot.");
    }

    private void TryDeliverPending()
    {
        if (BackpackFull) return;
        if (!TryAddIngot()) return;

        outputPending = false;
        ToastUI.Show("Iron press: produced 1 Iron Ingot.");
    }

    private bool TryAddIngot()
    {
        PlayerInventory inventory = PlayerInventory.instance;
        if (inventory == null) return false;

        if (inventory.backpackItems.Count >=
            Mathf.Max(1, inventory.maxBackpackItems))
            return false;

        GameObject prefab = IngredientCatalog.LoadPrefab(IronIngotName);
        if (prefab == null)
        {
            SetMessage("Missing iron ingot prefab.");
            return false;
        }

        return inventory.AddItemToBackpack(prefab);
    }

    private void SetMessage(string text)
    {
        message = text;
        messageUntil = Time.time + Mathf.Max(0.1f, messageSeconds);
    }
}
