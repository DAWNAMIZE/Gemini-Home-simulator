using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Persistent scene watcher that rebuilds the power system whenever a gameplay
/// scene loads (including restarts from the pause menu), so no scene edits are
/// required.
/// </summary>
public class PowerBootstrapRunner : MonoBehaviour
{
    private GameObject systemObject;

    void Awake()
    {
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Build();
    }

    public void Build()
    {
        if (systemObject != null)
        {
            PowerController oldController = systemObject.GetComponent<PowerController>();
            PowerWheelUI oldWheel = systemObject.GetComponent<PowerWheelUI>();
            if (oldWheel != null) oldWheel.Shutdown();
            if (oldController != null) oldController.Shutdown();
            Destroy(systemObject);
            systemObject = null;
        }

        PhoneUIManager phone = PhoneUIManager.instance;
        if (phone == null) phone = Object.FindFirstObjectByType<PhoneUIManager>();
        if (phone == null || phone.mobileHUD == null) return;

        systemObject = new GameObject("PowerSystem");
        PowerController controller = systemObject.AddComponent<PowerController>();
        PowerWheelUI wheel = systemObject.AddComponent<PowerWheelUI>();
        controller.Initialize(wheel);
        wheel.Initialize(controller, phone);
    }
}

public static class PowerBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        PowerBootstrapRunner existing = Object.FindFirstObjectByType<PowerBootstrapRunner>();
        if (existing != null) return;

        GameObject go = new GameObject("PowerBootstrap");
        PowerBootstrapRunner runner = go.AddComponent<PowerBootstrapRunner>();
        runner.Build();
    }
}
