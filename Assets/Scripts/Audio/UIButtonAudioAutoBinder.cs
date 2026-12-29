using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Automatically attaches click and hover sounds to all Unity UI Buttons in every loaded scene
/// without needing to manually wire each prefab or scene button.
/// </summary>
public sealed class UIButtonAudioAutoBinder : MonoBehaviour
{
    private float nextScanTime;

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        BindAllButtonsInScene();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        BindAllButtonsInScene();
        nextScanTime = Time.unscaledTime + 0.5f;
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextScanTime)
        {
            nextScanTime = Time.unscaledTime + 1.5f;
            BindAllButtonsInScene();
        }
    }

    private static void BindAllButtonsInScene()
    {
        Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button btn = buttons[i];
            if (btn == null) continue;
            if (btn.GetComponent<MangoHeist.UI.UIButtonJuice>() != null) continue;
            if (btn.GetComponent<UIButtonSoundTrigger>() == null)
                btn.gameObject.AddComponent<UIButtonSoundTrigger>();
        }
    }
}

[DisallowMultipleComponent]
public sealed class UIButtonSoundTrigger : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    public GameSoundId clickSound = GameSoundId.UiClick;
    public GameSoundId hoverSound = GameSoundId.UiHover;

    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (button != null && !button.interactable) return;
        if (hoverSound != GameSoundId.None)
            GameAudioManager.Play2D(hoverSound);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (button != null && !button.interactable)
        {
            GameAudioManager.Play2D(GameSoundId.UiError);
            return;
        }
        if (clickSound != GameSoundId.None)
            GameAudioManager.Play2D(clickSound);
    }
}
