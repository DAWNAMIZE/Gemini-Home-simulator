using UnityEngine;

/// <summary>
/// The armory trader. Interacting opens the weapons, ammo and trap catalogue.
/// </summary>
public class ArmoryMan : MonoBehaviour, IInteractable
{
    [Header("Armory")]
    public string shopName = "Armory";

    [Header("Audio")]
    [Tooltip("Sound played when the trader talks to the player.")]
    public AudioClip talkSound;
    [Tooltip("Optional AudioSource. One is added automatically when left empty.")]
    public AudioSource talkAudio;
    [Range(0f, 1f)] public float talkVolume = 1f;

    void Awake()
    {
        if (GetComponent<Collider>() == null)
        {
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            Renderer renderer = GetComponentInChildren<Renderer>();
            if (renderer != null)
            {
                Bounds bounds = renderer.bounds;
                Vector3 scale = transform.lossyScale;
                box.center = transform.InverseTransformPoint(bounds.center);
                box.size = new Vector3(
                    bounds.size.x / Mathf.Max(0.0001f, Mathf.Abs(scale.x)),
                    bounds.size.y / Mathf.Max(0.0001f, Mathf.Abs(scale.y)),
                    bounds.size.z / Mathf.Max(0.0001f, Mathf.Abs(scale.z)));
            }
            else
            {
                box.center = new Vector3(0f, 1f, 0f);
                box.size = new Vector3(1f, 2f, 0.6f);
            }
        }
    }

    public void Interact()
    {
        PlayTalkSound();
        ArmoryUI.Show(this);
    }

    private void PlayTalkSound()
    {
        if (talkSound == null) return;

        if (talkAudio == null)
        {
            talkAudio = GetComponent<AudioSource>();
            if (talkAudio == null) talkAudio = gameObject.AddComponent<AudioSource>();
        }

        talkAudio.playOnAwake = false;
        talkAudio.spatialBlend = 1f;
        talkAudio.minDistance = 2f;
        talkAudio.maxDistance = 25f;
        talkAudio.PlayOneShot(talkSound, talkVolume);
    }
}
