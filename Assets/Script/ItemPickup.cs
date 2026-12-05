using UnityEngine;

public class ItemPickup : MonoBehaviour, IInteractable
{
    public GameObject itemPrefab;

    public void Interact()
    {
        // Finished dish prefabs also carry this legacy pickup component. A
        // real dish must be carried in the hand so it can be eaten or served,
        // never stored as a prefab in the backpack.
        FoodDish dish = GetComponentInParent<FoodDish>();
        if (dish != null)
        {
            dish.PickUp();
            return;
        }

        if (PlayerInventory.instance != null && itemPrefab != null)
        {
            PlayerInventory.instance.AddItemToBackpack(itemPrefab);
            Debug.Log("Stashed " + gameObject.name + " into the backpack.");
            Destroy(gameObject);
        }
    }
}
