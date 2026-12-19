using UnityEngine;

public class PlayerInteract : MonoBehaviour
{
    [Header("Settings")]
    public float interactRange = 3f;

    [Header("References")]
    public MobileInputManager inputManager;
    public Camera cam;

    private bool interactButtonVisible;
    private bool interactButtonInitialized;

    void Start()
    {
        if (cam == null)
            cam = GetComponentInChildren<Camera>();

        if (inputManager == null)
            inputManager = Object.FindFirstObjectByType<MobileInputManager>();
    }

    void Update()
    {
        // The power system owns the Interact button while a power is armed:
        // it is relabelled STRIKE and must stay visible regardless of what
        // the camera is pointing at.
        PowerController power = PowerController.instance;
        if (power != null && power.IsArmed)
        {
            interactButtonInitialized = false;
            interactButtonVisible = false;
            return;
        }

        UpdateInteractButtonVisibility();

        if (inputManager != null && inputManager.InteractPressed)
        {
            if (cam == null) return;

            Debug.Log("Interact button pressed!");

            Ray ray = new Ray(cam.transform.position, cam.transform.forward);

            if (Physics.Raycast(ray, out RaycastHit hit, interactRange))
            {
                Debug.Log("Raycast hit: " + hit.collider.name);

                // Feeding the oven takes priority over all other oven interactions.
                OvenFuel oven = hit.collider.GetComponentInParent<OvenFuel>();
                if (oven != null && oven.TryInsertHeldWood()) return;

                Door door = hit.collider.GetComponentInParent<Door>();
                if (door != null)
                {
                    Debug.Log("Interacting with door: " + door.name);
                    door.Interact();
                    return;
                }

                IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
                if (interactable != null)
                {
                    Debug.Log("Interacting with: " + interactable);
                    interactable.Interact();
                }
            }
            else
            {
                Debug.Log("Raycast found nothing.");
            }
        }
    }

    /// <summary>
    /// Keeps the mobile Interact button out of the way unless the camera is
    /// actually pointing at something the player can use. Serving has its own
    /// button, so the two controls never stack on the right side.
    /// </summary>
    private void UpdateInteractButtonVisibility()
    {
        PhoneUIManager ui = PhoneUIManager.instance;
        if (ui == null) return;

        bool visible = false;

        if (ServeUI.instance == null || !ServeUI.instance.IsShowing)
        {
            if (cam == null) cam = GetComponentInChildren<Camera>();

            if (cam != null)
            {
                Ray ray = new Ray(cam.transform.position, cam.transform.forward);

                if (Physics.Raycast(ray, out RaycastHit hit, interactRange))
                {
                    visible =
                        hit.collider.GetComponentInParent<OvenFuel>() != null ||
                        hit.collider.GetComponentInParent<Door>() != null ||
                        hit.collider.GetComponentInParent<IInteractable>() != null;
                }
            }
        }

        if (!interactButtonInitialized || interactButtonVisible != visible)
        {
            interactButtonInitialized = true;
            interactButtonVisible = visible;
            ui.ShowInteractButton(visible);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (cam == null) return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawRay(cam.transform.position, cam.transform.forward * interactRange);
    }
}
